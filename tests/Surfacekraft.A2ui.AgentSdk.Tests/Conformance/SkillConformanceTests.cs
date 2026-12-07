using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Prompt;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Skill;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using SkillModel = Surfacekraft.A2ui.AgentSdk.Skill.Skill;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed partial class SkillConformanceTests
{
    private const string Suite = "agent/skill.yaml";

    private static readonly Lazy<IReadOnlyList<JsonObject>> Cases = new(() =>
        ConformanceTestHelper.LoadSuite(Suite).OfType<JsonObject>().ToList());

    public static TheoryData<int, string> CaseData
    {
        get
        {
            var data = new TheoryData<int, string>();
            var cases = Cases.Value;
            for (var i = 0; i < cases.Count; i++)
            {
                var name = ConformanceTestHelper.AsString(cases[i]["name"]) ?? $"case_{i}";
                data.Add(i, name);
            }

            return data;
        }
    }

    [Fact]
    public void Suite_Is_Not_Empty()
    {
        Assert.NotEmpty(Cases.Value);
    }

    [Fact]
    public void PromptGenerator_BaseRules_And_CatalogInstructions_Match_Goldens()
    {
        var catPath = ConformanceTestHelper.ResolveConformancePath("catalogs/basic/v1/catalog.json");
        var catalog = CatalogConfig.FromPath("catalog", catPath).TransformedCatalog;
        var expressFmt = new ExpressFormat([catalog]);
        var promptGen = expressFmt.PromptGenerator;

        var baseRulesGolden = NormalizeLf(File.ReadAllText(
            ConformanceTestHelper.ResolveConformancePath("test_data/skills/express_base_rules.txt")));
        Assert.Equal(baseRulesGolden, NormalizeLf(promptGen.GenerateBaseRules()));

        var catInstructionsGolden = NormalizeLf(File.ReadAllText(
            ConformanceTestHelper.ResolveConformancePath("test_data/skills/express_catalog_instructions.txt")));
        Assert.Equal(catInstructionsGolden, NormalizeLf(promptGen.GenerateCatalogInstructions(catalog: catalog)));
    }

    [Theory]
    [MemberData(nameof(CaseData))]
    public void Skill_Conformance(int index, string caseName)
    {
        var testCase = Cases.Value[index];
        var action = ConformanceTestHelper.AsString(testCase["action"])!;

        if (action == "export_to_directory")
        {
            RunExportToDirectory(testCase, caseName);
            return;
        }

        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        var catPaths = new List<string>();
        if (args["catalogs"] is JsonArray catArr)
        {
            catPaths.AddRange(catArr.Select(c => ConformanceTestHelper.AsString(c)!));
        }
        else if (args["catalog"] is JsonValue catVal && catVal.TryGetValue<string>(out var singlePath))
        {
            catPaths.Add(singlePath);
        }

        var catalogsByPath = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
        var catalogs = new List<A2uiCatalog>();
        foreach (var relPath in catPaths)
        {
            var cat = CatalogConfig.FromPath("catalog", ConformanceTestHelper.ResolveConformancePath(relPath)).TransformedCatalog;
            catalogsByPath[relPath] = cat;
            catalogs.Add(cat);
        }

        List<List<JsonObject>>? examples = null;
        if (args["examples"] is JsonArray examplesArr && examplesArr.Count > 0)
        {
            examples = examplesArr
                .Select(n => LoadExampleTurn(ConformanceTestHelper.AsString(n)!))
                .ToList();
        }

        var fmtName = ConformanceTestHelper.AsString(args["format"]) ?? "express";
        InferenceFormat format = fmtName switch
        {
            "express" => new ExpressFormat(catalogs, examples: examples),
            "direct_json" => new DirectJsonFormat(catalogs, examples: examples),
            _ => throw new InvalidOperationException($"Unsupported format '{fmtName}' in '{caseName}'."),
        };

        var generator = new SkillGenerator(format);
        var promptGen = format.PromptGenerator;

        var hasName = args.ContainsKey("name");
        var givenName = ConformanceTestHelper.AsString(args["name"]);
        var hasDesc = args.ContainsKey("description");
        var givenDesc = ConformanceTestHelper.AsString(args["description"]);

        IReadOnlyList<A2uiCatalog>? skillCatalogs = null;
        if (args["skill_catalogs"] is JsonArray skillCatsArr)
        {
            skillCatalogs = skillCatsArr
                .Select(n => catalogsByPath[ConformanceTestHelper.AsString(n)!])
                .ToList();
        }

        switch (action)
        {
            case "from_format":
            {
                var snippet = promptGen.Generate();
                var skill = (hasName, hasDesc, skillCatalogs is not null) switch
                {
                    (false, false, false) => generator.GenerateSkill(),
                    (false, false, true) => generator.GenerateSkill(catalogs: skillCatalogs),
                    (true, false, false) => generator.GenerateSkill(name: givenName!),
                    (false, true, false) => generator.GenerateSkill(description: givenDesc),
                    (true, true, false) => generator.GenerateSkill(name: givenName!, description: givenDesc),
                    _ => generator.GenerateSkill(name: givenName ?? "a2ui", description: givenDesc, catalogs: skillCatalogs),
                };

                var expectedBody = skillCatalogs is null
                    ? snippet
                    : BuildCatalogsBody(promptGen, skillCatalogs);
                ExpectSkill(testCase, caseName, skill, expectedBody);
                Assert.Equal(snippet, promptGen.Generate());
                break;
            }
            case "core_syntax":
            {
                var skill = (hasName, hasDesc) switch
                {
                    (false, false) => generator.GenerateCoreSkill(),
                    (true, false) => generator.GenerateCoreSkill(name: givenName!),
                    (false, true) => generator.GenerateCoreSkill(description: givenDesc),
                    (true, true) => generator.GenerateCoreSkill(name: givenName!, description: givenDesc),
                };
                ExpectSkill(testCase, caseName, skill, promptGen.GenerateBaseRules());
                break;
            }
            case "from_catalog":
            {
                var hasSkillCat = args.ContainsKey("skill_catalog");
                var targetCat = hasSkillCat
                    ? catalogsByPath[ConformanceTestHelper.AsString(args["skill_catalog"])!]
                    : null;
                var hasIncExamples = args["include_examples"] is JsonValue bVal && bVal.TryGetValue<bool>(out var incBool)
                    ? (bool?)incBool
                    : null;

                SkillModel skill;
                if (!hasSkillCat && !hasName && !hasDesc && hasIncExamples is null)
                {
                    skill = generator.GenerateCatalogSkill();
                }
                else if (hasSkillCat && !hasName && !hasDesc && hasIncExamples is null)
                {
                    skill = generator.GenerateCatalogSkill(catalog: targetCat);
                }
                else
                {
                    skill = generator.GenerateCatalogSkill(
                        catalog: targetCat,
                        name: givenName,
                        description: givenDesc,
                        includeExamples: hasIncExamples ?? true);
                }

                var effectiveCat = targetCat ?? catalogs[0];
                var body = promptGen.GenerateCatalogInstructions(catalog: effectiveCat);
                var examplesText = (hasIncExamples ?? true)
                    ? promptGen.GenerateExamples(catalog: effectiveCat)
                    : "";
                if (!string.IsNullOrEmpty(examplesText))
                {
                    body += $"\n\n{A2uiConstants.ExamplesHeading}{examplesText}";
                }

                ExpectSkill(testCase, caseName, skill, body);
                break;
            }
            case "skill_set":
            {
                var hasCoreName = args.ContainsKey("core_name");
                var coreName = ConformanceTestHelper.AsString(args["core_name"]);

                var skillSet = (skillCatalogs is not null, hasCoreName) switch
                {
                    (false, false) => generator.GenerateSkillSet(),
                    (true, false) => generator.GenerateSkillSet(catalogs: skillCatalogs),
                    (false, true) => generator.GenerateSkillSet(coreName: coreName!),
                    (true, true) => generator.GenerateSkillSet(catalogs: skillCatalogs, coreName: coreName!),
                };

                var dict = skillSet.ToDictionary();
                if (testCase["expected_skills"] is JsonArray expectedSkills)
                {
                    var expectedKeys = expectedSkills.Select(k => ConformanceTestHelper.AsString(k)!).ToList();
                    Assert.Equal(expectedKeys, dict.Keys.ToList());
                }

                var expectedCore = hasCoreName
                    ? generator.GenerateCoreSkill(name: coreName!)
                    : generator.GenerateCoreSkill();
                var expectedSkillModels = new List<SkillModel> { expectedCore };
                expectedSkillModels.AddRange((skillCatalogs ?? catalogs).Select(c => generator.GenerateCatalogSkill(c)));
                Assert.Equal(
                    expectedSkillModels.Select(s => NormalizeLf(s.ToMarkdown())).ToList(),
                    dict.Values.Select(NormalizeLf).ToList());

                if (testCase["expected_lookups"] is JsonObject lookups)
                {
                    foreach (var kv in lookups)
                    {
                        var expectedFilename = ConformanceTestHelper.AsString(kv.Value);
                        var found = skillSet.Get(kv.Key);
                        Assert.Equal(expectedFilename, found?.Filename);
                    }
                }

                break;
            }
            case "monolithic_skill_equals_prompt_snippet":
            {
                var skill = generator.GenerateSkill();
                var snippet = format.PromptGenerator.Generate();
                Assert.Equal($"{NormalizeLf(snippet)}\n", NormalizeLf(skill.Content));

                var markdown = NormalizeLf(skill.ToMarkdown());
                const string closing = "\n---\n\n";
                var idx = markdown.IndexOf(closing, StringComparison.Ordinal);
                Assert.True(idx >= 0, $"{caseName}: missing frontmatter closing delimiter.");
                var body = markdown[(idx + closing.Length)..];
                Assert.Equal($"{NormalizeLf(snippet).Trim()}\n", body);
                break;
            }
            default:
                throw new InvalidOperationException($"Unhandled skill conformance action '{action}' in '{caseName}'.");
        }
    }

    private static string BuildCatalogsBody(PromptGenerator promptGen, IReadOnlyList<A2uiCatalog> catalogs)
    {
        var examples = new List<string>();
        foreach (var cat in catalogs)
        {
            var text = promptGen.GenerateExamples(catalog: cat);
            if (!string.IsNullOrEmpty(text) && !examples.Contains(text, StringComparer.Ordinal))
            {
                examples.Add(text);
            }
        }

        var sections = new List<string> { promptGen.GenerateBaseRules() };
        sections.AddRange(catalogs.Select(cat => promptGen.GenerateCatalogInstructions(catalog: cat)));
        if (examples.Count > 0)
        {
            sections.Add(A2uiConstants.ExamplesHeading + string.Join("\n\n", examples));
        }

        return string.Join("\n\n", sections.Where(s => !string.IsNullOrEmpty(s)));
    }

    private static List<JsonObject> LoadExampleTurn(string relPath)
    {
        var fullPath = ConformanceTestHelper.ResolveConformancePath(relPath);
        var parsed = JsonNode.Parse(File.ReadAllText(fullPath));
        if (parsed is JsonObject single)
        {
            return [single];
        }

        if (parsed is JsonArray arr)
        {
            return arr.OfType<JsonObject>().ToList();
        }

        throw new InvalidOperationException($"Unsupported example JSON structure in '{relPath}'.");
    }

    [GeneratedRegex(@"^\d{4}-\d{1,2}-\d{1,2}$")]
    private static partial Regex PlainIsoDateRegex();

    private static void ExpectSkill(JsonObject testCase, string caseName, SkillModel skill, string expectedBody)
    {
        var markdown = NormalizeLf(skill.ToMarkdown());
        Assert.StartsWith("---\n", markdown, StringComparison.Ordinal);
        const string closing = "\n---\n\n";
        var rest = markdown["---\n".Length..];
        var closeIdx = rest.IndexOf(closing, StringComparison.Ordinal);
        Assert.True(closeIdx >= 0, $"{caseName}: missing frontmatter closing delimiter.");

        var header = rest[..closeIdx];
        var actualBody = rest[(closeIdx + closing.Length)..];

        var actualFrontmatter = ParseFrontmatterYaml(header, caseName);
        var expectedFrontmatter = ConformanceTestHelper.AsObject(testCase["expected_frontmatter"])!;
        Assert.True(
            JsonNode.DeepEquals(expectedFrontmatter, actualFrontmatter),
            $"{caseName}: frontmatter mismatch.\nExpected: {expectedFrontmatter.ToJsonString()}\nActual:   {actualFrontmatter.ToJsonString()}");

        Assert.Equal($"{NormalizeLf(expectedBody).Trim()}\n", actualBody);

        if (testCase["expected_filename"] is { } expectedFnNode)
        {
            Assert.Equal(ConformanceTestHelper.AsString(expectedFnNode), skill.Filename);
        }

        if (testCase["expect_contains"] is JsonArray containsArr)
        {
            foreach (var item in containsArr)
            {
                var sub = ConformanceTestHelper.AsString(item)!;
                Assert.Contains(sub, NormalizeLf(skill.Content), StringComparison.Ordinal);
            }
        }

        if (testCase["expect_absent"] is JsonArray absentArr)
        {
            foreach (var item in absentArr)
            {
                var sub = ConformanceTestHelper.AsString(item)!;
                Assert.DoesNotContain(sub, NormalizeLf(skill.Content), StringComparison.Ordinal);
            }
        }
    }

    private static JsonObject ParseFrontmatterYaml(string header, string caseName)
    {
        var stream = new YamlStream();
        using var reader = new StringReader(header);
        stream.Load(reader);
        Assert.Single(stream.Documents);
        var root = Assert.IsType<YamlMappingNode>(stream.Documents[0].RootNode);

        var obj = new JsonObject();
        foreach (var kv in root.Children)
        {
            var key = Assert.IsType<YamlScalarNode>(kv.Key).Value!;
            if (kv.Value is YamlScalarNode scalar)
            {
                if (scalar.Style == ScalarStyle.Plain && PlainIsoDateRegex().IsMatch(scalar.Value ?? ""))
                {
                    Assert.Fail($"{caseName}: frontmatter key '{key}' has unquoted ISO date '{scalar.Value}', which YAML 1.1 parses as a date instead of a string.");
                }

                obj[key] = scalar.Value;
            }
            else if (kv.Value is YamlMappingNode mapNode)
            {
                var sub = new JsonObject();
                foreach (var subKv in mapNode.Children)
                {
                    var subKey = Assert.IsType<YamlScalarNode>(subKv.Key).Value!;
                    sub[subKey] = Assert.IsType<YamlScalarNode>(subKv.Value).Value;
                }

                obj[key] = sub;
            }
        }

        return obj;
    }

    private static void RunExportToDirectory(JsonObject testCase, string caseName)
    {
        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        var tempDir = Path.Combine(Path.GetTempPath(), $"a2ui-skill-export-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            if (args["pre_existing_files"] is JsonArray preExisting)
            {
                foreach (var relNode in preExisting)
                {
                    var rel = ConformanceTestHelper.AsString(relNode)!;
                    var abs = Path.GetFullPath(Path.Combine(tempDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                    Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
                    File.WriteAllText(abs, "pre-existing");
                }
            }

            void Run()
            {
                var skillSet = new SkillSet();
                if (args["skills"] is JsonArray skillsArr)
                {
                    foreach (var sObj in skillsArr.OfType<JsonObject>())
                    {
                        skillSet.Add(new SkillModel(
                            name: ConformanceTestHelper.AsString(sObj["name"])!,
                            description: ConformanceTestHelper.AsString(sObj["description"])!,
                            content: ConformanceTestHelper.AsString(sObj["content"])!,
                            filename: ConformanceTestHelper.AsString(sObj["filename"])));
                    }
                }

                var written = skillSet.ExportToDirectory(tempDir);
                var expectedDict = skillSet.ToDictionary();
                Assert.Equal(expectedDict.Count, written.Count);
                foreach (var (rel, markdown) in written)
                {
                    Assert.Equal(expectedDict[rel], markdown);
                    var abs = Path.GetFullPath(Path.Combine(tempDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                    Assert.Equal(markdown, File.ReadAllText(abs));
                }
            }

            if (testCase.TryGetPropertyValue("expect_error", out var expectError) && expectError is not null)
            {
                var ex = Assert.ThrowsAny<A2uiValidationError>(Run);
                ConformanceLoweringHelper.AssertExceptionMatches(expectError, ex, caseName);
            }
            else
            {
                Run();
            }

            if (testCase["expected_files"] is JsonArray expectedFiles)
            {
                foreach (var relNode in expectedFiles)
                {
                    var rel = ConformanceTestHelper.AsString(relNode)!;
                    var abs = Path.GetFullPath(Path.Combine(tempDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                    Assert.True(File.Exists(abs), $"{caseName}: expected '{rel}' to exist.");
                }
            }

            if (testCase["expected_absent_files"] is JsonArray expectedAbsent)
            {
                foreach (var relNode in expectedAbsent)
                {
                    var rel = ConformanceTestHelper.AsString(relNode)!;
                    var abs = Path.GetFullPath(Path.Combine(tempDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                    Assert.False(File.Exists(abs), $"{caseName}: expected '{rel}' to be absent.");
                }
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static string NormalizeLf(string text) => text.Replace("\r\n", "\n");
}
