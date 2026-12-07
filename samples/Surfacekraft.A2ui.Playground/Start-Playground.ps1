param(
    [int]$BackendPort = 5100,
    [int]$FrontendPort = 3100,
    [switch]$SkipInstall,
    [switch]$Static
)

$ErrorActionPreference = "Stop"

$sampleDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $sampleDir "..\..")).Path
$frontendDir = Join-Path $sampleDir "ClientApp"
$backendUrl = "http://localhost:$BackendPort"

$missingEnv = @("OPENAI_ENDPOINT", "OPENAI_MODEL", "OPENAI_API_KEY") |
    Where-Object { [string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($_)) }

if ($missingEnv.Count -gt 0) {
    Write-Warning ("Missing OpenAI configuration env var(s): {0}. The Playground will start, " +
        "but /api/models will show the model unavailable until all three are set.") -f ($missingEnv -join ", ")
}

function Find-PnpmExecutable {
    $isWin = $env:OS -eq "Windows_NT"
    if ($isWin) {
        $cmd = Get-Command pnpm.exe, pnpm.cmd, pnpm.bat -CommandType Application -ErrorAction SilentlyContinue |
            Select-Object -First 1
    }
    else {
        $cmd = Get-Command pnpm -CommandType Application -ErrorAction SilentlyContinue |
            Select-Object -First 1
    }

    if (-not $cmd) {
        throw "pnpm was not found on PATH. Install Node.js >= 22 and pnpm (e.g. 'corepack enable' or 'npm install -g pnpm')."
    }

    return $cmd.Source
}

function Ensure-FrontendDeps([string]$pnpmExe) {
    if (-not $SkipInstall -and -not (Test-Path (Join-Path $frontendDir "node_modules"))) {
        Write-Host "Installing Playground frontend dependencies with pnpm..."
        Push-Location $frontendDir
        try {
            & $pnpmExe install --frozen-lockfile
            if ($LASTEXITCODE -ne 0) {
                throw "pnpm install failed with exit code $LASTEXITCODE"
            }
        }
        finally {
            Pop-Location
        }
    }
}

if ($Static) {
    $outIndex = Join-Path $frontendDir "out\index.html"
    $wwwrootIndex = Join-Path $sampleDir "wwwroot\index.html"

    if (-not (Test-Path $outIndex) -and -not (Test-Path $wwwrootIndex)) {
        if (-not (Test-Path (Join-Path $frontendDir "package.json"))) {
            throw "Static export not found at '$outIndex' or '$wwwrootIndex'."
        }

        $pnpmExe = Find-PnpmExecutable
        Ensure-FrontendDeps $pnpmExe
        Write-Host "Building static Next.js export into samples/Surfacekraft.A2ui.Playground/ClientApp/out ..."
        Push-Location $frontendDir
        try {
            & $pnpmExe run build:static
            if ($LASTEXITCODE -ne 0) {
                throw "pnpm run build:static failed with exit code $LASTEXITCODE"
            }
        }
        finally {
            Pop-Location
        }
    }

    Write-Host ""
    Write-Host "Open Surfacekraft Playground (static frontend) at: $backendUrl"
    Write-Host "Press Ctrl+C to stop the .NET host."
    Write-Host ""

    $env:PLAYGROUND_FRONTEND_MODE = "static"
    if ([string]::IsNullOrWhiteSpace($env:ASPNETCORE_ENVIRONMENT)) {
        $env:ASPNETCORE_ENVIRONMENT = "Production"
    }
    & dotnet run --no-launch-profile --project (Join-Path $sampleDir "Surfacekraft.A2ui.Playground.csproj") --urls $backendUrl
    return
}

if (-not (Test-Path (Join-Path $frontendDir "package.json"))) {
    throw @"
A2UI Playground frontend files were not found at:
  $frontendDir
"@
}

$pnpmExe = Find-PnpmExecutable
Ensure-FrontendDeps $pnpmExe

$frontendUrl = "http://localhost:$FrontendPort"

Write-Host "Starting Surfacekraft Playground frontend on $frontendUrl ..."
# Disable interactive TTY prompts (e.g. Next.js 16's security upgrade menu) for the background Next.js child process.
$frontendPsi = [System.Diagnostics.ProcessStartInfo]::new($pnpmExe)
$frontendPsi.WorkingDirectory = $frontendDir
$frontendPsi.UseShellExecute = $false
$frontendPsi.RedirectStandardInput = $true
$frontendPsi.Environment["TERM"] = "dumb"
foreach ($arg in @("exec", "next", "dev", "--port", "$FrontendPort")) {
    $frontendPsi.ArgumentList.Add($arg)
}

$frontendProcess = [System.Diagnostics.Process]::Start($frontendPsi)
$frontendProcess.StandardInput.Close()

try {
    # Wait briefly for Next.js to bind its listening port.
    $deadline = (Get-Date).AddSeconds(30)
    $frontendReady = $false
    while ((Get-Date) -lt $deadline -and -not $frontendProcess.HasExited) {
        try {
            $tcp = [System.Net.Sockets.TcpClient]::new()
            $tcp.Connect("127.0.0.1", $FrontendPort)
            $tcp.Close()
            $frontendReady = $true
            break
        }
        catch {
            Start-Sleep -Milliseconds 300
        }
    }

    if ($frontendProcess.HasExited) {
        throw "Playground frontend exited early with code $($frontendProcess.ExitCode)."
    }

    if (-not $frontendReady) {
        Write-Warning "Frontend did not respond on port $FrontendPort within 30s; starting .NET host anyway (the development proxy will forward requests once Next.js finishes booting)."
    }

    Write-Host ""
    Write-Host "Open Surfacekraft Playground at: $backendUrl"
    Write-Host "Press Ctrl+C to stop both the .NET backend and Next.js frontend."
    Write-Host ""

    $env:PLAYGROUND_FRONTEND_URL = $frontendUrl
    if ([string]::IsNullOrWhiteSpace($env:ASPNETCORE_ENVIRONMENT)) {
        $env:ASPNETCORE_ENVIRONMENT = "Development"
    }
    & dotnet run --project (Join-Path $sampleDir "Surfacekraft.A2ui.Playground.csproj") --urls $backendUrl
}
finally {
    if ($frontendProcess -and -not $frontendProcess.HasExited) {
        Write-Host "Stopping Playground frontend (PID $($frontendProcess.Id))..."
        try {
            & taskkill /PID $frontendProcess.Id /T /F 2>$null | Out-Null
        }
        catch {
            Stop-Process -Id $frontendProcess.Id -Force -ErrorAction SilentlyContinue
        }
    }
}
