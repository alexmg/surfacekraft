namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

/// <summary>
/// Accounts for all 71 upstream conformance YAML suites under <c>A2UI/conformance/</c>,
/// asserting a strict disjoint partition between suites executed by <c>Surfacekraft.A2ui.AgentSdk.Tests</c>
/// and suites outside <c>Surfacekraft.A2ui.AgentSdk</c>'s agent-SDK scope.
/// </summary>
public sealed class ConformanceInventoryTests
{
    public static readonly IReadOnlyDictionary<string, string> ExecutedSuites =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["agent/agent_functions.yaml"] = "AgentFunctionsConformanceTests",
            ["agent/builder/builder.yaml"] = "BuilderConformanceTests",
            ["agent/catalog_provider.yaml"] = "CatalogAndCapabilitiesConformanceTests",
            ["agent/catalog_resolution.yaml"] = "CatalogAndCapabilitiesConformanceTests",
            ["agent/catalog_transformer.yaml"] = "CatalogAndCapabilitiesConformanceTests",
            ["agent/direct_json/compiler.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/direct_json/decompiler.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/direct_json/prompt_generator.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/direct_json/response_parser.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/direct_json/response_streaming.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/direct_json/scaling.yaml"] = "ScalingConformanceTests",
            ["agent/express/compiler.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/express/decompiler.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/express/prompt_generator.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/express/response_parser.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/express/response_streaming.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/express/scaling.yaml"] = "ScalingConformanceTests",
            ["agent/legacy/inference_format.yaml"] = "SchemaManagerConformanceTests",
            ["agent/legacy/parser.yaml"] = "ParserConformanceTests",
            ["agent/legacy/streaming_parser.yaml"] = "StreamingParserConformanceTests",
            ["agent/macros/macros.yaml"] = "MacrosConformanceTests",
            ["agent/multi_catalog_formats.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/renderer_capabilities.yaml"] = "CatalogAndCapabilitiesConformanceTests",
            ["agent/renderer_function_calls.yaml"] = "RendererFunctionCallsConformanceTests",
            ["agent/renderer_state.yaml"] = "RendererStateConformanceTests",
            ["agent/request_processor.yaml"] = "FormatAndProcessorConformanceTests",
            ["agent/skill.yaml"] = "SkillConformanceTests",
            ["agent/streamed_answer.yaml"] = "StreamedAnswerConformanceTests",
            ["core/catalog.yaml"] = "CatalogAndCapabilitiesConformanceTests",
            ["core/composition_constraints.yaml"] = "CoreAgentConformanceTests",
            ["core/data_deletion.yaml"] = "CoreAgentConformanceTests",
            ["core/data_model_pointers.yaml"] = "CoreAgentConformanceTests",
            ["core/error_responses.yaml"] = "CoreAgentConformanceTests",
            ["core/reserved_keys.yaml"] = "CoreAgentConformanceTests",
            ["core/validator_v0_8.yaml"] = "ValidatorConformanceTests",
            ["core/validator_v0_9.yaml"] = "ValidatorConformanceTests",
            ["core/validator_v1_0.yaml"] = "ValidatorConformanceTests",
            ["e2e/login_form_action.yaml"] = "E2eScenariosConformanceTests",
            ["e2e/missing_surface_error.yaml"] = "E2eScenariosConformanceTests",
            ["e2e/newsletter_signup.yaml"] = "E2eScenariosConformanceTests",
            ["e2e/restaurant_list_booking.yaml"] = "E2eScenariosConformanceTests",
            ["e2e/v0_9_1/login_form_action.yaml"] = "E2eScenariosConformanceTests",
            ["e2e/v0_9_1/missing_surface_error.yaml"] = "E2eScenariosConformanceTests",
            ["e2e/v0_9_1/newsletter_signup.yaml"] = "E2eScenariosConformanceTests",
            ["e2e/v0_9_1/restaurant_list_booking.yaml"] = "E2eScenariosConformanceTests",
            ["extensions/a2a/a2a_integration.yaml"] = "A2aIntegrationConformanceTests",
            ["extensions/adk/adk_extensions.yaml"] = "AdkExtensionsConformanceTests",
        };

    public static readonly IReadOnlyDictionary<string, string> ExplicitlyOutOfScopeSuites =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["adapter/adapter_conformance_v0_9.yaml"] = "Client UI framework adapter runtime suite (requires mounted UI framework view tree).",
            ["adapter/markdown_subset.yaml"] = "Client UI framework rich-text markdown rendering suite.",
            ["agent/atom/compiler.yaml"] = "Experimental Atom S-expression inference format not implemented in Surfacekraft.A2ui.AgentSdk.",
            ["agent/elemental/compiler.yaml"] = "Experimental Elemental HTML-like inference format not implemented in Surfacekraft.A2ui.AgentSdk.",
            ["core/accessibility.yaml"] = "UI framework accessibility tree & axe-core runtime suite (action inventory verified in AccessibilityConformanceTests).",
            ["core/actions.yaml"] = "Client renderer action dispatch & event context resolution runtime.",
            ["core/adapter_conformance.yaml"] = "Client UI framework adapter view-tree conformance suite.",
            ["core/add_catalog.yaml"] = "Client renderer MessageProcessor runtime dynamic addCatalog registration.",
            ["core/agent_function_routing.yaml"] = "Client renderer MessageProcessor outbound callAgentFunction routing.",
            ["core/agent_to_renderer.yaml"] = "Codegen schema-export verification for schema-first core model packages.",
            ["core/common_types.yaml"] = "Codegen common_types schema export and schema-first common type model validation.",
            ["core/data_context.yaml"] = "Client renderer scoped DataContext binding evaluation.",
            ["core/data_model.yaml"] = "Client reactive DataModel.subscribe/dispose observer cascade (pointer semantics covered in core/data_deletion.yaml and core/data_model_pointers.yaml).",
            ["core/expressions.yaml"] = "Client renderer template expression parser and evaluation engine (${...}).",
            ["core/functions.yaml"] = "Client renderer standard catalog function evaluator (formatString, pluralize, email, etc.).",
            ["core/index_function.yaml"] = "Client renderer collection template expansion and @index() evaluation.",
            ["core/message_processor_scaling.yaml"] = "Client renderer MessageProcessor O(N) component update scaling benchmark.",
            ["core/message_processor_v0_8.yaml"] = "Client renderer v0.8 MessageProcessor runtime surface/node propagation.",
            ["core/message_processor_v0_9.yaml"] = "Client renderer v0.9 MessageProcessor runtime surface/node propagation.",
            ["core/message_processor_v1_0.yaml"] = "Client renderer v1.0 MessageProcessor runtime surface/node propagation.",
            ["core/multi_catalog.yaml"] = "Client renderer abstract select_catalog resolution and function evaluation.",
            ["core/node_resolution.yaml"] = "Client renderer ComponentContext / GenericBinder node tree resolution.",
            ["core/rpc_functions.yaml"] = "Client renderer RPC function registration and local/agent execution routing.",
            ["core/validation_result.yaml"] = "Client renderer reactive @checks evaluation and ValidationResult aggregation.",
        };

    [Fact]
    public void All_71_Upstream_Conformance_Suites_Are_Explicitly_Accounted_For()
    {
        var conformanceRoot = ConformanceTestHelper.ConformanceDir;
        var testDataPrefix = Path.Combine(conformanceRoot, "test_data") + Path.DirectorySeparatorChar;

        var discovered = Directory.GetFiles(conformanceRoot, "*.yaml", SearchOption.AllDirectories)
            .Where(path => !path.StartsWith(testDataPrefix, StringComparison.OrdinalIgnoreCase))
            .Where(path => !string.Equals(Path.GetFileName(path), "features.yaml", StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(conformanceRoot, path).Replace('\\', '/'))
            .OrderBy(rel => rel, StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(71, discovered.Count);

        var executed = ExecutedSuites.Keys.ToHashSet(StringComparer.Ordinal);
        var outOfScope = ExplicitlyOutOfScopeSuites.Keys.ToHashSet(StringComparer.Ordinal);

        Assert.Equal(47, executed.Count);
        Assert.Equal(24, outOfScope.Count);

        var overlap = executed.Intersect(outOfScope, StringComparer.Ordinal).ToList();
        Assert.Empty(overlap);

        var missingFromInventory = discovered.Except(executed.Union(outOfScope), StringComparer.Ordinal).ToList();
        Assert.Empty(missingFromInventory);

        var staleInInventory = executed.Union(outOfScope).Except(discovered, StringComparer.Ordinal).ToList();
        Assert.Empty(staleInInventory);
    }
}
