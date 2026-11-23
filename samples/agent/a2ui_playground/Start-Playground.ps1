param(
    [int]$BackendPort = 5100,
    [int]$FrontendPort = 3100,
    [switch]$SkipInstall
)

$ErrorActionPreference = "Stop"

$sampleDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $sampleDir "..\..\..")).Path
$frontendDir = Join-Path $repoRoot "CopilotKit\examples\showcases\a2ui-playground"

if (-not (Test-Path (Join-Path $frontendDir "package.json"))) {
    throw @"
CopilotKit A2UI Playground submodule files were not found at:
  $frontendDir

Initialize the sparse-checked-out submodule from the repository root first:
  .\scripts\Update-CopilotKitSubmodule.ps1 -SkipRemoteUpdate
"@
}

$isWin = $env:OS -eq "Windows_NT"
if ($isWin) {
    $pnpmCommand = Get-Command pnpm.exe, pnpm.cmd, pnpm.bat -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
}
else {
    $pnpmCommand = Get-Command pnpm -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
}

if (-not $pnpmCommand) {
    throw "pnpm was not found on PATH. Install Node.js >= 22 and pnpm (e.g. 'corepack enable' or 'npm install -g pnpm')."
}
$pnpmExe = $pnpmCommand.Source

$missingEnv = @("OPENAI_ENDPOINT", "OPENAI_MODEL", "OPENAI_API_KEY") |
    Where-Object { [string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($_)) }

if ($missingEnv.Count -gt 0) {
    Write-Warning ("Missing OpenAI configuration env var(s): {0}. The Playground will start, " +
        "but /api/models will show GPT unavailable until all three are set.") -f ($missingEnv -join ", ")
}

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

$frontendUrl = "http://localhost:$FrontendPort"
$backendUrl = "http://localhost:$BackendPort"

Write-Host "Starting unmodified CopilotKit Playground frontend on $frontendUrl ..."
# Disable interactive TTY prompts (e.g. Next.js 16's security upgrade menu) for the background
# Next.js child process without modifying the CopilotKit submodule's next.config.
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
        Write-Warning "Frontend did not respond on port $FrontendPort within 30s; starting .NET host anyway (YARP will proxy once Next.js finishes booting)."
    }

    Write-Host ""
    Write-Host "Open CopilotKit A2UI Playground (.NET backend) at: $backendUrl"
    Write-Host "Press Ctrl+C to stop both the .NET backend and Next.js frontend."
    Write-Host ""

    $env:PLAYGROUND_FRONTEND_URL = $frontendUrl
    if ([string]::IsNullOrWhiteSpace($env:ASPNETCORE_ENVIRONMENT)) {
        $env:ASPNETCORE_ENVIRONMENT = "Development"
    }
    & dotnet run --project (Join-Path $sampleDir "A2uiPlayground.Sample.csproj") --urls $backendUrl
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
