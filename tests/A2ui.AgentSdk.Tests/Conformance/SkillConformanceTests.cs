using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.InferenceFormats;
using A2ui.AgentSdk.InferenceFormats.DirectJson;
using A2ui.AgentSdk.InferenceFormats.Express;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Skill;
using SkillModel = A2ui.AgentSdk.Skill.Skill;

namespace A2ui.AgentSdk.Tests.Conformance;

public sealed class SkillConformanceTests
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

        var catalogs = catPaths
            .Select(p => CatalogConfig.FromPath("catalog", ConformanceTestHelper.ResolveConformancePath(p)).TransformedCatalog)
            .ToList();
        var catalog = catalogs.FirstOrDefault();

        var fmtName = ConformanceTestHelper.AsString(args["format"]) ?? "express";
        InferenceFormat format = fmtName switch
        {
            "express" => new ExpressFormat(catalogs),
            "direct_json" => new DirectJsonFormat(catalogs),
            _ => throw new InvalidOperationException($"Unsupported format '{fmtName}' in '{caseName}'."),
        };

        var generator = new SkillGenerator(format);

        switch (action)
        {
            case "from_format":
            {
                var skillName = ConformanceTestHelper.AsString(args["name"]) ?? "a2ui";
                var skill = generator.GenerateSkill(name: skillName);
                var expectedRel = ConformanceTestHelper.AsString(testCase["expected_file"])!;
                var expectedContent = NormalizeLf(File.ReadAllText(ConformanceTestHelper.ResolveConformancePath(expectedRel)));
                Assert.Equal(expectedContent, NormalizeLf(skill.ToMarkdown()));
                break;
            }
            case "core_syntax":
            {
                var coreName = ConformanceTestHelper.AsString(args["name"]) ?? "a2ui-core";
                var skill = generator.GenerateCoreSkill(name: coreName);
                var expectedRel = ConformanceTestHelper.AsString(testCase["expected_file"])!;
                var expectedContent = NormalizeLf(File.ReadAllText(ConformanceTestHelper.ResolveConformancePath(expectedRel)));
                Assert.Equal(expectedContent, NormalizeLf(skill.ToMarkdown()));
                break;
            }
            case "from_catalog":
            {
                var skill = generator.GenerateCatalogSkill(catalog: catalog);
                var expectedRel = ConformanceTestHelper.AsString(testCase["expected_file"])!;
                var expectedContent = NormalizeLf(File.ReadAllText(ConformanceTestHelper.ResolveConformancePath(expectedRel)));
                Assert.Equal(expectedContent, NormalizeLf(skill.ToMarkdown()));
                break;
            }
            case "skill_set":
            {
                var skillSet = generator.GenerateSkillSet();
                var dict = skillSet.ToDictionary();
                if (testCase["expected_skills"] is JsonArray expectedSkills)
                {
                    foreach (var kNode in expectedSkills)
                    {
                        var k = ConformanceTestHelper.AsString(kNode)!;
                        Assert.True(dict.ContainsKey(k), $"{caseName}: expected skill '{k}' in SkillSet.");
                    }
                }

                if (testCase["expected_skill_files"] is JsonObject expectedFiles)
                {
                    foreach (var kv in expectedFiles)
                    {
                        var goldenPath = ConformanceTestHelper.ResolveConformancePath(ConformanceTestHelper.AsString(kv.Value)!);
                        var golden = NormalizeLf(File.ReadAllText(goldenPath));
                        Assert.True(dict.TryGetValue(kv.Key, out var actual), $"{caseName}: missing '{kv.Key}'.");
                        Assert.Equal(golden, NormalizeLf(actual!));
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

                skillSet.ExportToDirectory(tempDir);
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
