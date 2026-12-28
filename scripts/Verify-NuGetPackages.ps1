param(
    [string]$PackagesDirectory = "artifacts/packages",
    [string]$ExpectedVersion = "",
    [switch]$SkipSmokeTest
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$resolvedPackagesDir = if ([System.IO.Path]::IsPathRooted($PackagesDirectory)) {
    $PackagesDirectory
} else {
    Join-Path $repoRoot $PackagesDirectory
}

if (-not (Test-Path $resolvedPackagesDir)) {
    throw "Packages directory does not exist: $resolvedPackagesDir"
}

$expectedPackages = [ordered]@{
    "Surfacekraft.Abstractions"                 = @{ Kind = "Runtime" }
    "Surfacekraft.A2ui.AgentSdk"                = @{ Kind = "Runtime" }
    "Surfacekraft.A2ui.AgentSdk.A2a"            = @{ Kind = "Runtime" }
    "Surfacekraft.A2ui.AgentSdk.AgentFramework" = @{ Kind = "Runtime" }
    "Surfacekraft.A2ui.Extensions.AI"           = @{ Kind = "Runtime" }
    "Surfacekraft.A2ui.Hosting.AgUi"            = @{ Kind = "Runtime" }
    "Surfacekraft.A2ui.Hosting.CopilotKit"      = @{ Kind = "Runtime" }
    "Surfacekraft.A2ui.SourceGenerator"         = @{ Kind = "Analyzer" }
    "Surfacekraft.IntelligentUi"                = @{ Kind = "Runtime" }
    "Surfacekraft.IntelligentUi.Hosting.AgUi"   = @{ Kind = "Runtime" }
    "Surfacekraft.McpApps"                      = @{ Kind = "Runtime" }
    "Surfacekraft.McpApps.Hosting.AgUi"         = @{ Kind = "Runtime" }
}

$expectedTfms = @("net10.0")
$sourceLinkGuid = [Guid]"CC110556-A091-4D38-9FEC-25AB9A351A6A"

function Assert-DllDeterministicAndSourceLinked {
    param(
        [Parameter(Mandatory = $true)]
        [System.IO.Compression.ZipArchiveEntry]$Entry,
        [Parameter(Mandatory = $true)]
        [string]$Context
    )

    $ms = [System.IO.MemoryStream]::new()
    try {
        $entryStream = $Entry.Open()
        try {
            $entryStream.CopyTo($ms)
        } finally {
            $entryStream.Dispose()
        }
        $ms.Position = 0

        $peReader = [System.Reflection.PortableExecutable.PEReader]::new($ms)
        try {
            $debugEntries = $peReader.ReadDebugDirectory()
            $hasReproducible = $false
            $hasEmbeddedPdb = $false
            $hasSourceLink = $false

            foreach ($dbg in $debugEntries) {
                if ($dbg.Type -eq [System.Reflection.PortableExecutable.DebugDirectoryEntryType]::Reproducible) {
                    $hasReproducible = $true
                }
                if ($dbg.Type -eq [System.Reflection.PortableExecutable.DebugDirectoryEntryType]::EmbeddedPortablePdb) {
                    $hasEmbeddedPdb = $true
                    $pdbProvider = $peReader.ReadEmbeddedPortablePdbDebugDirectoryData($dbg)
                    try {
                        $pdbReader = $pdbProvider.GetMetadataReader()
                        foreach ($cdiHandle in $pdbReader.CustomDebugInformation) {
                            $cdi = $pdbReader.GetCustomDebugInformation($cdiHandle)
                            $kindGuid = $pdbReader.GetGuid($cdi.Kind)
                            if ($kindGuid -eq $sourceLinkGuid) {
                                $hasSourceLink = $true
                                break
                            }
                        }
                    } finally {
                        $pdbProvider.Dispose()
                    }
                }
            }

            if (-not $hasReproducible) {
                throw "[$Context] Missing Reproducible (deterministic) PE debug directory entry."
            }
            if (-not $hasEmbeddedPdb) {
                throw "[$Context] Missing EmbeddedPortablePdb PE debug directory entry."
            }
            if (-not $hasSourceLink) {
                throw "[$Context] Embedded portable PDB does not contain SourceLink custom debug information."
            }
        } finally {
            $peReader.Dispose()
        }
    } finally {
        $ms.Dispose()
    }
}

$nupkgFiles = @(Get-ChildItem -Path $resolvedPackagesDir -Filter "*.nupkg" -File | Where-Object { $_.Name -notlike "*.symbols.nupkg" })
if ($nupkgFiles.Count -eq 0) {
    throw "No .nupkg files found in $resolvedPackagesDir"
}

$discoveredById = @{}

foreach ($file in $nupkgFiles) {
    $zip = [System.IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $nuspecEntry = $zip.Entries | Where-Object { $_.FullName -match '^[^/\\]+\.nuspec$' } | Select-Object -First 1
        if ($null -eq $nuspecEntry) {
            throw "[$($file.Name)] Missing root .nuspec file."
        }

        $reader = [System.IO.StreamReader]::new($nuspecEntry.Open())
        try {
            [xml]$nuspec = $reader.ReadToEnd()
        } finally {
            $reader.Dispose()
        }

        $ns = [System.Xml.XmlNamespaceManager]::new($nuspec.NameTable)
        $nsUri = $nuspec.DocumentElement.NamespaceURI
        $ns.AddNamespace("nu", $nsUri)

        $id = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:id", $ns)?.InnerText
        $version = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:version", $ns)?.InnerText
        $copyright = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:copyright", $ns)?.InnerText
        $licenseNode = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:license", $ns)
        $readme = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:readme", $ns)?.InnerText
        $icon = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:icon", $ns)?.InnerText
        $description = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:description", $ns)?.InnerText
        $tags = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:tags", $ns)?.InnerText
        $projectUrl = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:projectUrl", $ns)?.InnerText
        $repoNode = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:repository", $ns)

        if ([string]::IsNullOrWhiteSpace($id)) {
            throw "[$($file.Name)] Missing package <id>."
        }
        if (-not $expectedPackages.Contains($id)) {
            throw "[$($file.Name)] Unexpected package '$id' found in output directory."
        }
        if ($discoveredById.ContainsKey($id)) {
            throw "Duplicate .nupkg found for package '$id'."
        }
        $discoveredById[$id] = @{ File = $file; Version = $version }

        if (-not [string]::IsNullOrWhiteSpace($ExpectedVersion) -and $version -ne $ExpectedVersion) {
            throw "[$id] Expected version '$ExpectedVersion', got '$version'."
        }
        if ($copyright -ne "Copyright (c) 2026 Alex Meyer-Gleaves") {
            throw "[$id] Expected <copyright>Copyright (c) 2026 Alex Meyer-Gleaves</copyright>, got '$copyright'."
        }
        if ($null -eq $licenseNode -or $licenseNode.GetAttribute("type") -ne "expression" -or $licenseNode.InnerText -ne "Apache-2.0") {
            throw "[$id] Expected SPDX license expression 'Apache-2.0'."
        }
        if ($readme -ne "README.md") {
            throw "[$id] Expected <readme>README.md</readme>, got '$readme'."
        }
        if ($icon -ne "icon.png") {
            throw "[$id] Expected <icon>icon.png</icon>, got '$icon'."
        }
        if ([string]::IsNullOrWhiteSpace($description)) {
            throw "[$id] Missing package <description>."
        }
        if ([string]::IsNullOrWhiteSpace($tags)) {
            throw "[$id] Missing package <tags>."
        }
        if ($projectUrl -notmatch '^https://surfacekraft\.dev/?$') {
            throw "[$id] Expected <projectUrl>https://surfacekraft.dev/</projectUrl>, got '$projectUrl'."
        }
        if ($null -eq $repoNode) {
            throw "[$id] Missing <repository> metadata."
        }
        $repoType = $repoNode.GetAttribute("type")
        $repoUrl = $repoNode.GetAttribute("url")
        $repoCommit = $repoNode.GetAttribute("commit")
        if ($repoType -ne "git" -or $repoUrl -notmatch '^https://github\.com/alexmg/surfacekraft(\.git)?$') {
            throw "[$id] Unexpected repository metadata: type='$repoType', url='$repoUrl'."
        }
        if ($repoCommit -notmatch '^[0-9a-fA-F]{40}$') {
            throw "[$id] Missing or invalid 40-char SourceLink repository commit SHA: '$repoCommit'."
        }

        $readmeEntry = $zip.GetEntry("README.md")
        if ($null -eq $readmeEntry -or $readmeEntry.Length -le 0) {
            throw "[$id] Packed README.md is missing or empty."
        }

        $noticeEntry = $zip.GetEntry("NOTICE")
        if ($null -eq $noticeEntry -or $noticeEntry.Length -le 0) {
            throw "[$id] Packed NOTICE is missing or empty."
        }

        $iconEntry = $zip.GetEntry("icon.png")
        if ($null -eq $iconEntry -or $iconEntry.Length -lt 8) {
            throw "[$id] Packed icon.png is missing or invalid."
        }
        $iconStream = $iconEntry.Open()
        try {
            $header = New-Object byte[] 8
            [void]$iconStream.Read($header, 0, 8)
            if ($header[0] -ne 0x89 -or $header[1] -ne 0x50 -or $header[2] -ne 0x4E -or $header[3] -ne 0x47) {
                throw "[$id] icon.png does not have a valid PNG header."
            }
        } finally {
            $iconStream.Dispose()
        }

        $kind = $expectedPackages[$id].Kind
        if ($kind -eq "Runtime") {
            foreach ($tfm in $expectedTfms) {
                $dllPath = "lib/$tfm/$id.dll"
                $xmlPath = "lib/$tfm/$id.xml"
                $dllEntry = $zip.GetEntry($dllPath)
                $xmlEntry = $zip.GetEntry($xmlPath)
                if ($null -eq $dllEntry) {
                    throw "[$id] Missing expected assembly '$dllPath'."
                }
                if ($null -eq $xmlEntry -or $xmlEntry.Length -le 0) {
                    throw "[$id] Missing or empty XML documentation '$xmlPath'."
                }
                Assert-DllDeterministicAndSourceLinked -Entry $dllEntry -Context "$id ($dllPath)"
            }
        } elseif ($kind -eq "Analyzer") {
            $devDep = $nuspec.SelectSingleNode("/nu:package/nu:metadata/nu:developmentDependency", $ns)?.InnerText
            if ($devDep -ne "true") {
                throw "[$id] Expected <developmentDependency>true</developmentDependency>."
            }
            $analyzerDll = $zip.GetEntry("analyzers/dotnet/cs/$id.dll")
            if ($null -eq $analyzerDll) {
                throw "[$id] Missing analyzer assembly 'analyzers/dotnet/cs/$id.dll'."
            }
            $propsEntry = $zip.GetEntry("buildTransitive/$id.props")
            if ($null -eq $propsEntry) {
                throw "[$id] Missing MSBuild props 'buildTransitive/$id.props'."
            }
            Assert-DllDeterministicAndSourceLinked -Entry $analyzerDll -Context "$id (analyzers/dotnet/cs/$id.dll)"
        }

        Write-Host "Verified $id $version ($($file.Name))"
    } finally {
        $zip.Dispose()
    }
}

foreach ($expectedId in $expectedPackages.Keys) {
    if (-not $discoveredById.ContainsKey($expectedId)) {
        throw "Expected package '$expectedId' was not produced in $resolvedPackagesDir"
    }
}

if (-not $SkipSmokeTest) {
    $pkgVersion = $discoveredById["Surfacekraft.A2ui.AgentSdk"].Version
    $smokeDir = Join-Path ([System.IO.Path]::GetTempPath()) ("surfacekraft-nupkg-smoke-" + [Guid]::NewGuid().ToString("N"))
    $smokeCacheDir = Join-Path $smokeDir "packages-cache"
    New-Item -ItemType Directory -Force -Path $smokeDir, $smokeCacheDir | Out-Null

    try {
        Write-Host "Running net10.0 NuGet consumer smoke test in $smokeDir (version $pkgVersion)..."

        $nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-artifacts" value="$resolvedPackagesDir" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@
        Set-Content -Path (Join-Path $smokeDir "nuget.config") -Value $nugetConfig -Encoding utf8

        $smokeCatalog = @'
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "catalogId": "https://example.com/smoke/v1/catalog.json",
  "components": {
    "SmokeBanner": {
      "type": "object",
      "properties": {
        "component": { "const": "SmokeBanner" },
        "title": { "type": "string" }
      },
      "required": ["component", "title"]
    }
  }
}
'@
        Set-Content -Path (Join-Path $smokeDir "smoke-catalog.json") -Value $smokeCatalog -Encoding utf8

        $smokeCsproj = @"
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Surfacekraft.Abstractions" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.A2ui.AgentSdk" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.A2ui.AgentSdk.A2a" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.A2ui.AgentSdk.AgentFramework" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.A2ui.Extensions.AI" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.A2ui.Hosting.AgUi" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.A2ui.Hosting.CopilotKit" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.A2ui.SourceGenerator" Version="$pkgVersion" PrivateAssets="all" />
    <PackageReference Include="Surfacekraft.IntelligentUi" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.IntelligentUi.Hosting.AgUi" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.McpApps" Version="$pkgVersion" />
    <PackageReference Include="Surfacekraft.McpApps.Hosting.AgUi" Version="$pkgVersion" />
  </ItemGroup>
  <ItemGroup>
    <AdditionalFiles Include="smoke-catalog.json"
                     A2uiCatalog="true"
                     A2uiNamespace="SmokeConsumer"
                     A2uiClassName="SmokeCatalog"
                     A2uiProtocolVersion="1.0" />
  </ItemGroup>
</Project>
"@
        Set-Content -Path (Join-Path $smokeDir "SmokeConsumer.csproj") -Value $smokeCsproj -Encoding utf8

        $smokeProgram = @'
using System.Text.Json.Nodes;
using Surfacekraft.Abstractions;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.AgentFramework;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Hosting.CopilotKit;
using Surfacekraft.IntelligentUi;
using Surfacekraft.IntelligentUi.Hosting.AgUi;
using Surfacekraft.McpApps;
using Surfacekraft.McpApps.Hosting.AgUi;
using SmokeConsumer;

var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
var catalog = catalogConfig.Catalog;
var generator = new A2uiGenerator([catalogConfig]);
var part = A2uiA2a.CreateA2uiPart(new JsonObject { ["version"] = "1.0" }, A2uiVersion.V10);
if (!A2uiA2a.IsA2uiPart(part))
{
    throw new InvalidOperationException("A2A part check failed.");
}

var prompt = new A2uiAgentBuilder()
    .WithA2uiVersion(A2uiVersion.V10)
    .WithCatalog(catalogConfig)
    .WithRoleDescription("Smoke test assistant")
    .BuildSystemPrompt();
if (string.IsNullOrWhiteSpace(prompt))
{
    throw new InvalidOperationException("Prompt generation failed.");
}

var chatOptions = new A2uiChatClientOptions { Generator = generator };
var hostingOptions = new A2uiAguiAgentOptions { Catalog = catalog, ChatClientOptions = chatOptions }.UseCopilotKit();
var iuiTool = new IntelligentUiToolDeclaration();
var iuiOptions = new IntelligentUiWidgetAguiAgentOptions();
var mcpAppOptions = new McpAppHostOptions();
var mcpAppCsp = McpAppCspBuilder.Build(McpAppResourceMetadata.Empty);
var banner = new SmokeBanner("Hello", id: "banner-1");
var bannerJson = banner.ToJsonObject();
if (SmokeCatalog.CatalogId != "https://example.com/smoke/v1/catalog.json"
    || SmokeCatalog.TryGetComponentType("SmokeBanner") != typeof(SmokeBanner)
    || bannerJson["title"]?.GetValue<string>() != "Hello"
    || chatOptions.Generator is null
    || hostingOptions.Catalog is null
    || iuiTool.Name != IntelligentUiConstants.ToolName
    || iuiOptions.Name != "default"
    || mcpAppOptions.RoutePrefix != "/api/mcp-apps"
    || mcpAppCsp.HasErrors)
{
    throw new InvalidOperationException("Consumer smoke wiring failed.");
}

Console.WriteLine("NuGet smoke test passed.");
'@
        Set-Content -Path (Join-Path $smokeDir "Program.cs") -Value $smokeProgram -Encoding utf8

        & dotnet build (Join-Path $smokeDir "SmokeConsumer.csproj") -c Release --packages $smokeCacheDir --configfile (Join-Path $smokeDir "nuget.config") --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "SmokeConsumer build failed."
        }

        & dotnet run --project (Join-Path $smokeDir "SmokeConsumer.csproj") -c Release --no-build
        if ($LASTEXITCODE -ne 0) {
            throw "SmokeConsumer execution failed."
        }
    } finally {
        Remove-Item -Recurse -Force $smokeDir -ErrorAction SilentlyContinue
    }
}

Write-Host "All $($expectedPackages.Count) NuGet packages verified successfully."
