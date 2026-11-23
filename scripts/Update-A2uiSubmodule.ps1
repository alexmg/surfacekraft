param(
    [string]$SubmodulePath = "A2UI",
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

# Keep only the files the .NET project consumes:
# - specifications (JSON Schema, Markdown docs, Express grammar)
# - catalogs (basic, minimal, vegachart, mcp catalogs and examples)
# - conformance tests (JSON/YAML/TXT/MD fixtures)
# - blueprints and reference implementations (Python and TypeScript Agent SDKs)
$patterns = @(
    "/conformance/**",
    "/specification/**",
    "/catalogs/**",
    "/blueprints/**",
    "/python/**",
    "/typescript/agents/**"
)

Write-Host "Ensuring submodule is initialized..."
Invoke-Git -Arguments @("submodule", "update", "--init", $SubmodulePath)

Write-Host "Applying sparse-checkout patterns..."
Invoke-Git -Arguments @("-C", $SubmodulePath, "sparse-checkout", "init", "--no-cone")
$sparseSetArgs = @("-C", $SubmodulePath, "sparse-checkout", "set", "--no-cone") + $patterns
Invoke-Git -Arguments $sparseSetArgs

if (-not $SkipRemoteUpdate) {
    Write-Host "Updating submodule to latest remote-tracked commit..."
    Invoke-Git -Arguments @("submodule", "update", "--remote", $SubmodulePath)
}
else {
    Write-Host "Skipping remote update as requested."
}

Write-Host "Reapplying sparse-checkout..."
Invoke-Git -Arguments @("-C", $SubmodulePath, "sparse-checkout", "reapply")

Write-Host "Done. If the submodule pointer changed, commit it from the parent repo:"
Write-Host "  git add $SubmodulePath"
Write-Host "  git commit -m \"Update $SubmodulePath submodule\""
