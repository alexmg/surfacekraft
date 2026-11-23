param(
    [string]$SubmodulePath = "CopilotKit",
    [switch]$SkipRemoteUpdate
)

$ErrorActionPreference = "Stop"

function Invoke-Git {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    & git @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Git command failed: git $($Arguments -join ' ')"
    }
}

# Run from repository root by default.
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Resolve-Path (Join-Path $scriptDir "..")
Set-Location $repoRoot

Write-Host "Repository root: $repoRoot"
Write-Host "Submodule path: $SubmodulePath"

# Keep only the A2UI Playground showcase from the CopilotKit monorepo.
$patterns = @(
    "/examples/showcases/a2ui-playground/**"
)

Write-Host "Ensuring submodule is initialized (shallow, blob-filtered)..."
Invoke-Git -Arguments @("submodule", "update", "--init", "--depth", "1", "--filter=blob:none", $SubmodulePath)

Write-Host "Applying sparse-checkout patterns..."
Invoke-Git -Arguments @("-C", $SubmodulePath, "sparse-checkout", "init", "--no-cone")
$sparseSetArgs = @("-C", $SubmodulePath, "sparse-checkout", "set", "--no-cone") + $patterns
Invoke-Git -Arguments $sparseSetArgs

if (-not $SkipRemoteUpdate) {
    Write-Host "Updating submodule to latest remote-tracked commit..."
    Invoke-Git -Arguments @("submodule", "update", "--remote", "--depth", "1", $SubmodulePath)
}
else {
    Write-Host "Skipping remote update as requested."
}

Write-Host "Reapplying sparse-checkout..."
Invoke-Git -Arguments @("-C", $SubmodulePath, "sparse-checkout", "reapply")

Write-Host "Done. If the submodule pointer changed, commit it from the parent repo:"
Write-Host "  git add $SubmodulePath"
Write-Host "  git commit -m `"Update $SubmodulePath submodule`""
