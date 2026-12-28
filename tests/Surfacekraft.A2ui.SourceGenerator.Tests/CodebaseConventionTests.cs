using System.Xml.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Surfacekraft.A2ui.SourceGenerator.Tests;

/// <summary>
/// Enforces repository-wide C# file organization conventions across <c>src/</c>, <c>samples/</c>, and <c>tests/</c>:
/// one top-level type declaration per file, matching file/type names, and folder-aligned or explicitly consumer-flattened namespaces.
/// </summary>
public sealed class CodebaseConventionTests
{
    private static readonly Dictionary<string, string> ConsumerFlattenedFolderNamespaces = new(StringComparer.Ordinal)
    {
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/Attributes"] = "Surfacekraft.A2ui.AgentSdk.Builder",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/OpenEnums"] = "Surfacekraft.A2ui.AgentSdk.Builder",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/Serialization"] = "Surfacekraft.A2ui.AgentSdk.Builder",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/Tree"] = "Surfacekraft.A2ui.AgentSdk.Builder",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V09/Components"] = "Surfacekraft.A2ui.AgentSdk.Builder.V09",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V09/Enums"] = "Surfacekraft.A2ui.AgentSdk.Builder.V09",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V09/Functions"] = "Surfacekraft.A2ui.AgentSdk.Builder.V09",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V09/Messages"] = "Surfacekraft.A2ui.AgentSdk.Builder.V09",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V09/Models"] = "Surfacekraft.A2ui.AgentSdk.Builder.V09",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V10/Components"] = "Surfacekraft.A2ui.AgentSdk.Builder.V10",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V10/Enums"] = "Surfacekraft.A2ui.AgentSdk.Builder.V10",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V10/Functions"] = "Surfacekraft.A2ui.AgentSdk.Builder.V10",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V10/Messages"] = "Surfacekraft.A2ui.AgentSdk.Builder.V10",
        ["src/Surfacekraft.A2ui.AgentSdk/Builder/V10/Models"] = "Surfacekraft.A2ui.AgentSdk.Builder.V10",
        ["src/Surfacekraft.A2ui.AgentSdk/InferenceFormats/Express/Ast"] = "Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express",
        ["src/Surfacekraft.A2ui.AgentSdk/InferenceFormats/Express/Errors"] = "Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express",
        ["src/Surfacekraft.A2ui.AgentSdk/InferenceFormats/Express/Streaming"] = "Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express",
        ["src/Surfacekraft.A2ui.AgentSdk/Parser/Lexing"] = "Surfacekraft.A2ui.AgentSdk.Parser",
        ["src/Surfacekraft.A2ui.AgentSdk/Parser/Parts"] = "Surfacekraft.A2ui.AgentSdk.Parser",
        ["src/Surfacekraft.A2ui.AgentSdk/Parser/Streaming"] = "Surfacekraft.A2ui.AgentSdk.Parser",
        ["src/Surfacekraft.A2ui.AgentSdk/Schema/Providers"] = "Surfacekraft.A2ui.AgentSdk.Schema",
        ["src/Surfacekraft.A2ui.AgentSdk/Schema/Validation"] = "Surfacekraft.A2ui.AgentSdk.Schema",
        ["src/Surfacekraft.A2ui.AgentSdk/Transformers/Macros/Nodes"] = "Surfacekraft.A2ui.AgentSdk.Transformers.Macros",
        ["src/Surfacekraft.A2ui.AgentSdk/Transformers/Macros/Parameters"] = "Surfacekraft.A2ui.AgentSdk.Transformers.Macros",
        ["src/Surfacekraft.A2ui.AgentSdk/Transformers/Macros/Protocol"] = "Surfacekraft.A2ui.AgentSdk.Transformers.Macros",
        ["src/Surfacekraft.A2ui.AgentSdk/Utils/State"] = "Surfacekraft.A2ui.AgentSdk.Utils",
        ["src/Surfacekraft.A2ui.AgentSdk.AgentFramework/Converters"] = "Surfacekraft.A2ui.AgentSdk.AgentFramework",
        ["src/Surfacekraft.A2ui.AgentSdk.AgentFramework/Subagents"] = "Surfacekraft.A2ui.AgentSdk.AgentFramework",
        ["src/Surfacekraft.A2ui.Extensions.AI/Content"] = "Surfacekraft.A2ui.Extensions.AI",
        ["src/Surfacekraft.A2ui.Extensions.AI/Diagnostics"] = "Surfacekraft.A2ui.Extensions.AI",
        ["src/Surfacekraft.A2ui.Extensions.AI/Options"] = "Surfacekraft.A2ui.Extensions.AI",
        ["src/Surfacekraft.A2ui.Hosting.AgUi/Express"] = "Surfacekraft.A2ui.Hosting.AgUi",
        ["src/Surfacekraft.A2ui.Hosting.AgUi/Runs"] = "Surfacekraft.A2ui.Hosting.AgUi",
        ["src/Surfacekraft.A2ui.Hosting.AgUi/Surfaces"] = "Surfacekraft.A2ui.Hosting.AgUi",
        ["src/Surfacekraft.IntelligentUi/Diagnostics"] = "Surfacekraft.IntelligentUi",
        ["src/Surfacekraft.IntelligentUi/Middleware"] = "Surfacekraft.IntelligentUi",
        ["src/Surfacekraft.IntelligentUi/Protocol"] = "Surfacekraft.IntelligentUi",
        ["src/Surfacekraft.IntelligentUi/Routing"] = "Surfacekraft.IntelligentUi",
        ["src/Surfacekraft.IntelligentUi/Streaming"] = "Surfacekraft.IntelligentUi",
        ["src/Surfacekraft.IntelligentUi/Tools"] = "Surfacekraft.IntelligentUi",
        ["src/Surfacekraft.McpApps/Diagnostics"] = "Surfacekraft.McpApps",
        ["src/Surfacekraft.McpApps/Hosting"] = "Surfacekraft.McpApps",
        ["src/Surfacekraft.McpApps/Middleware"] = "Surfacekraft.McpApps",
        ["src/Surfacekraft.McpApps/Protocol"] = "Surfacekraft.McpApps",
        ["src/Surfacekraft.A2ui.SourceGenerator/Polyfills"] = "System.Runtime.CompilerServices",
        ["tests/Surfacekraft.A2ui.AgentSdk.Tests/Builder"] = "Surfacekraft.A2ui.AgentSdk.Tests",
        ["tests/Surfacekraft.A2ui.AgentSdk.Tests/Diagnostics"] = "Surfacekraft.A2ui.AgentSdk.Tests",
        ["tests/Surfacekraft.A2ui.AgentSdk.Tests/Exceptions"] = "Surfacekraft.A2ui.AgentSdk.Tests",
        ["tests/Surfacekraft.A2ui.AgentSdk.Tests/Parser"] = "Surfacekraft.A2ui.AgentSdk.Tests",
        ["tests/Surfacekraft.A2ui.AgentSdk.Tests/Schema"] = "Surfacekraft.A2ui.AgentSdk.Tests",
    };

    [Fact]
    public void AllSolutionCSharpFiles_EnforceSingleTopLevelTypeAndMatchingFileName()
    {
        var repoRoot = FindRepoRoot();
        var csFiles = EnumerateSolutionCSharpFiles(repoRoot);
        csFiles.Should().NotBeEmpty();

        var multiTypeViolations = new List<string>();
        var fileNameViolations = new List<string>();

        foreach (var fullPath in csFiles)
        {
            var relPath = Path.GetRelativePath(repoRoot, fullPath).Replace('\\', '/');
            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(fullPath));
            var root = (CompilationUnitSyntax)tree.GetRoot();

            var topLevelTypes = new List<MemberDeclarationSyntax>();
            foreach (var member in root.Members)
            {
                if (member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
                {
                    topLevelTypes.Add(member);
                }
                else if (member is BaseNamespaceDeclarationSyntax ns)
                {
                    topLevelTypes.AddRange(
                        ns.Members.Where(m => m is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax));
                }
            }

            if (topLevelTypes.Count > 1)
            {
                var names = string.Join(", ", topLevelTypes.Select(GetIdentifier));
                multiTypeViolations.Add($"{relPath} ({topLevelTypes.Count} types: {names})");
                continue;
            }

            if (topLevelTypes.Count == 1)
            {
                var expectedFileName = GetIdentifier(topLevelTypes[0]);
                var actualFileName = Path.GetFileNameWithoutExtension(fullPath);
                if (!string.Equals(actualFileName, expectedFileName, StringComparison.Ordinal))
                {
                    fileNameViolations.Add($"{relPath} declares '{expectedFileName}'");
                }
            }
        }

        multiTypeViolations.Should().BeEmpty("every C# source file in the solution must declare at most one top-level type");
        fileNameViolations.Should().BeEmpty("every C# source file must be named after its single top-level type");
    }

    [Fact]
    public void AllSolutionCSharpFiles_AlignNamespacesWithFoldersOrConsumerExemptions()
    {
        var repoRoot = FindRepoRoot();
        var projectRootNamespaces = LoadProjectRootNamespaces(repoRoot);
        var csFiles = EnumerateSolutionCSharpFiles(repoRoot);

        var namespaceViolations = new List<string>();

        foreach (var fullPath in csFiles)
        {
            var relPath = Path.GetRelativePath(repoRoot, fullPath).Replace('\\', '/');
            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(fullPath));
            var root = (CompilationUnitSyntax)tree.GetRoot();

            var namespaces = root.Members.OfType<BaseNamespaceDeclarationSyntax>().ToList();
            if (namespaces.Count == 0)
            {
                // Top-level Program.cs entry points have no namespace declaration.
                Path.GetFileName(fullPath).Should().Be("Program.cs", $"non-entry-point file '{relPath}' must declare a namespace");
                continue;
            }

            namespaces.Should().HaveCount(1, $"'{relPath}' should contain a single file-scoped namespace");
            var declaredNs = namespaces[0].Name.ToString();
            var relDir = Path.GetDirectoryName(relPath)!.Replace('\\', '/');

            if (ConsumerFlattenedFolderNamespaces.TryGetValue(relDir, out var expectedConsumerNs))
            {
                if (!string.Equals(declaredNs, expectedConsumerNs, StringComparison.Ordinal))
                {
                    namespaceViolations.Add($"{relPath}: declared '{declaredNs}', expected consumer namespace '{expectedConsumerNs}'");
                }

                continue;
            }

            var (projDir, rootNs) = FindOwningProject(relDir, projectRootNamespaces);
            var subFolder = relDir == projDir ? string.Empty : relDir[(projDir.Length + 1)..];
            var expectedFolderNs = string.IsNullOrEmpty(subFolder)
                ? rootNs
                : $"{rootNs}.{subFolder.Replace('/', '.')}";

            if (!string.Equals(declaredNs, expectedFolderNs, StringComparison.Ordinal))
            {
                namespaceViolations.Add($"{relPath}: declared '{declaredNs}', expected '{expectedFolderNs}'");
            }
        }

        namespaceViolations.Should().BeEmpty("all namespaces must match folder structure unless exempted for consumer simplicity");
    }

    private static string GetIdentifier(MemberDeclarationSyntax member) => member switch
    {
        BaseTypeDeclarationSyntax typeDecl => typeDecl.Identifier.Text,
        DelegateDeclarationSyntax delDecl => delDecl.Identifier.Text,
        _ => throw new InvalidOperationException($"Unexpected member kind: {member.Kind()}"),
    };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Surfacekraft.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate repository root containing Surfacekraft.slnx.");
    }

    private static List<string> EnumerateSolutionCSharpFiles(string repoRoot)
    {
        var results = new List<string>();
        foreach (var topDir in new[] { "src", "samples", "tests" })
        {
            var root = Path.Combine(repoRoot, topDir);
            foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
                if (rel.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                    || rel.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                    || rel.Contains("/ClientApp/", StringComparison.OrdinalIgnoreCase)
                    || rel.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
                    || rel.EndsWith(".AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                results.Add(file);
            }
        }

        results.Sort(StringComparer.Ordinal);
        return results;
    }

    private static List<(string ProjDir, string RootNamespace)> LoadProjectRootNamespaces(string repoRoot)
    {
        var list = new List<(string ProjDir, string RootNamespace)>();
        foreach (var topDir in new[] { "src", "samples", "tests" })
        {
            var root = Path.Combine(repoRoot, topDir);
            foreach (var csproj in Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories))
            {
                var relCsproj = Path.GetRelativePath(repoRoot, csproj).Replace('\\', '/');
                if (relCsproj.Contains("/ClientApp/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var projDir = Path.GetDirectoryName(relCsproj)!.Replace('\\', '/');
                var doc = XDocument.Load(csproj);
                var explicitRootNs = doc.Descendants()
                    .FirstOrDefault(e => e.Name.LocalName == "RootNamespace")?
                    .Value
                    .Trim();
                var rootNs = !string.IsNullOrEmpty(explicitRootNs)
                    ? explicitRootNs
                    : Path.GetFileNameWithoutExtension(csproj);
                list.Add((projDir, rootNs));
            }
        }

        // Longest directory prefix first so nested project paths resolve unambiguously.
        list.Sort((a, b) => b.ProjDir.Length.CompareTo(a.ProjDir.Length));
        return list;
    }

    private static (string ProjDir, string RootNamespace) FindOwningProject(
        string relDir,
        List<(string ProjDir, string RootNamespace)> projects)
    {
        foreach (var entry in projects)
        {
            if (string.Equals(relDir, entry.ProjDir, StringComparison.Ordinal)
                || relDir.StartsWith(entry.ProjDir + "/", StringComparison.Ordinal))
            {
                return entry;
            }
        }

        throw new InvalidOperationException($"No owning .csproj found for '{relDir}'.");
    }
}
