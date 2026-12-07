// Copyright (c) Surfacekraft
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//      https://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.Prompt;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Skill;

/// <summary>
/// Compiles <see cref="InferenceFormat"/> rules and <see cref="A2uiCatalog"/> instances into <see cref="Skill"/> and <see cref="SkillSet"/> packages.
/// </summary>
public sealed class SkillGenerator
{
    /// <summary>
    /// Initializes a new <see cref="SkillGenerator"/> for <paramref name="format"/>.
    /// </summary>
    public SkillGenerator(InferenceFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        Format = format;
    }

    /// <summary>Gets the inference format used to render prompt rules and catalog instructions.</summary>
    public InferenceFormat Format { get; }

    /// <summary>
    /// Compiles an <see cref="InferenceFormat"/> into a single unified (monolithic) <see cref="Skill"/>.
    /// </summary>
    public Skill GenerateSkill(
        string name = "a2ui",
        string? description = null,
        IReadOnlyList<A2uiCatalog>? catalogs = null)
    {
        var contentStr = PromptGenerator.AssembleInstructions(Format.PromptGenerator, catalogs) + "\n";
        var desc = description ?? "Generates interactive user interface components for user requests.";
        return new Skill(
            name: name,
            description: desc,
            content: contentStr,
            filename: $"{name}/SKILL.md");
    }

    /// <summary>
    /// Compiles a single catalog into a dedicated catalog <see cref="Skill"/>.
    /// </summary>
    public Skill GenerateCatalogSkill(
        A2uiCatalog? catalog = null,
        string? name = null,
        string? description = null,
        bool includeExamples = true)
    {
        var targetCatalog = catalog;
        if (targetCatalog is null)
        {
            var formatCatalogs = Skill.ResolveCatalogsList(null, Format);
            if (formatCatalogs.Count > 0)
            {
                targetCatalog = formatCatalogs[0];
            }
            else
            {
                throw new ArgumentException(
                    "No catalog provided or configured on the inference format to compile catalog skill.");
            }
        }

        var examples = includeExamples
            ? Format.PromptGenerator.GenerateExamples(catalog: targetCatalog)
            : "";
        return BuildCatalogSkill(targetCatalog, examples, name, description);
    }

    /// <summary>
    /// Compiles core syntax rules for an inference format into a base core skill.
    /// </summary>
    public Skill GenerateCoreSkill(
        string name = "a2ui-core",
        string? description = null)
    {
        var baseRules = Format.PromptGenerator.GenerateBaseRules() ?? "";
        var desc = description ?? "Core A2UI protocol instructions and syntax rules for UI generation.";
        return new Skill(
            name: name,
            description: desc,
            content: baseRules.Trim() + "\n",
            filename: $"{name}/SKILL.md");
    }

    /// <summary>
    /// Generates standard modular skills (<c>a2ui-core</c> + 1 skill per catalog) for an inference format.
    /// </summary>
    public SkillSet GenerateSkillSet(
        IEnumerable<A2uiCatalog>? catalogs = null,
        string coreName = "a2ui-core")
    {
        var skillSet = new SkillSet();
        skillSet.Add(GenerateCoreSkill(name: coreName));

        var resolvedCatalogs = Skill.ResolveCatalogsList(catalogs, Format);
        var promptGen = Format.PromptGenerator;
        var seenExamples = new HashSet<string>(StringComparer.Ordinal);

        foreach (var cat in resolvedCatalogs)
        {
            var examples = promptGen.GenerateExamples(catalog: cat);
            skillSet.Add(
                BuildCatalogSkill(
                    cat,
                    seenExamples.Contains(examples) ? "" : examples));
            seenExamples.Add(examples);
        }

        return skillSet;
    }

    private Skill BuildCatalogSkill(
        A2uiCatalog catalog,
        string examples,
        string? name = null,
        string? description = null)
    {
        var cleanName = Skill.CleanCatalogName(catalog);
        var skillName = name ?? $"a2ui-{cleanName}";

        var catBody = Format.PromptGenerator.GenerateCatalogInstructions(catalog: catalog) ?? "";
        if (!string.IsNullOrEmpty(examples))
        {
            catBody += $"\n\n{A2uiConstants.ExamplesHeading}{examples}";
        }

        var desc = description ??
            $"UI component catalog signatures for {cleanName}. Use when building {cleanName} user interface components.";

        return new Skill(
            name: skillName,
            description: desc,
            content: catBody.Trim() + "\n",
            filename: $"{skillName}/SKILL.md");
    }
}
