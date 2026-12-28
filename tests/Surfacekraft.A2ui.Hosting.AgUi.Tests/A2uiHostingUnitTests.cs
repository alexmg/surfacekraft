using System.Text;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;
using AGUI.Abstractions;
using AwesomeAssertions;

namespace Surfacekraft.A2ui.Hosting.AgUi.Tests;

public sealed class A2uiHostingUnitTests
{
    private static A2uiCatalog LoadV10BasicCatalog() =>
        new BundledCatalogProvider(A2uiVersion.V10).Load();

    private static object? Unwrap(Microsoft.Agents.AI.AgentResponseUpdate update) =>
        (update.RawRepresentation as Microsoft.Extensions.AI.ChatResponseUpdate)?.RawRepresentation;

    [Fact]
    public void PendingChildFrameBuilder_DiscoversPendingChildrenAndSynthesizesPlaceholders()
    {
        var catalog = LoadV10BasicCatalog();
        var partialComponents = new List<JsonObject>
        {
            new()
            {
                ["id"] = "root",
                ["component"] = "Column",
                ["children"] = new JsonArray("hdr", "card_1", "hdr"),
            },
            new()
            {
                ["id"] = "hdr",
                ["component"] = "Text",
                ["text"] = "Title",
            },
        };

        var pending = A2uiPendingChildFrameBuilder.GetPendingChildren(catalog, partialComponents);
        pending.Should().Equal(["card_1"]);

        var frame = A2uiPendingChildFrameBuilder.BuildFrame(
            catalog,
            partialComponents,
            id => new JsonObject
            {
                ["id"] = id,
                ["component"] = "Skeleton",
                ["for"] = id,
            });

        frame.Should().HaveCount(3);
        var placeholder = frame.Single(c => c["id"]?.GetValue<string>() == "card_1");
        placeholder["component"]!.GetValue<string>().Should().Be("Skeleton");
        placeholder["for"]!.GetValue<string>().Should().Be("card_1");
    }

    [Fact]
    public void ProgressiveSurfaceSession_DefaultEnvelope_EmitsA2uiSurfaceWithoutPlaceholdersOrCustomEvents()
    {
        var catalog = LoadV10BasicCatalog();
        var session = new A2uiProgressiveSurfaceSession("surf-1", catalog, isUpdate: false);

        var step1Ops = new List<JsonObject>
        {
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "surf-1",
                    ["catalogId"] = catalog.CatalogId,
                    ["components"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "Column",
                            ["children"] = new JsonArray("child_a"),
                        },
                    },
                },
            },
        };

        var step1 = session.BuildProgressiveUpdates(step1Ops);
        step1.FirstPaint.Should().BeTrue();
        step1.ComponentCount.Should().Be(1);
        step1.Updates.Should().HaveCount(2);

        var snapshot = Unwrap(step1.Updates[0]).Should().BeOfType<ActivitySnapshotEvent>().Subject;
        snapshot.ActivityType.Should().Be(A2uiSurfaceEnvelopeOptions.DefaultActivityType);
        snapshot.MessageId.Should().Be("a2ui:surf-1");
        var snapContent = JsonNode.Parse(snapshot.Content.GetRawText())!.AsObject();
        snapContent["target"].Should().BeNull();
        snapContent["rejected"].Should().BeNull();

        var delta1 = Unwrap(step1.Updates[1]).Should().BeOfType<ActivityDeltaEvent>().Subject;
        var patch1 = JsonNode.Parse(delta1.Patch.GetRawText())!.AsArray();
        var step1Comps = patch1[0]!["value"]!["updateComponents"]!["components"]!.AsArray().OfType<JsonObject>().ToList();
        step1Comps.Should().ContainSingle();
        step1Comps[0]["id"]!.GetValue<string>().Should().Be("root");
    }

    [Fact]
    public void ProgressiveSurfaceSession_WithPlaceholderFactory_ReplacesPlaceholdersAndCloses()
    {
        var catalog = LoadV10BasicCatalog();
        var session = new A2uiProgressiveSurfaceSession(
            "surf-prog",
            catalog,
            isUpdate: false,
            placeholderFactory: id => new JsonObject
            {
                ["id"] = id,
                ["component"] = "Skeleton",
                ["state"] = "loading",
            });

        var step1Ops = new List<JsonObject>
        {
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "surf-prog",
                    ["catalogId"] = catalog.CatalogId,
                    ["components"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "Column",
                            ["children"] = new JsonArray("child_a"),
                        },
                    },
                },
            },
        };

        var step1 = session.BuildProgressiveUpdates(step1Ops);
        step1.FirstPaint.Should().BeTrue();
        step1.Updates.Should().HaveCount(2);
        Unwrap(step1.Updates[0]).Should().BeOfType<ActivitySnapshotEvent>();
        var delta1 = Unwrap(step1.Updates[1]).Should().BeOfType<ActivityDeltaEvent>().Subject;
        var patch1 = JsonNode.Parse(delta1.Patch.GetRawText())!.AsArray();
        var step1Comps = patch1[0]!["value"]!["updateComponents"]!["components"]!.AsArray().OfType<JsonObject>().ToList();
        step1Comps.Select(c => (c["id"]!.GetValue<string>(), c["component"]!.GetValue<string>()))
            .Should().Equal(("root", "Column"), ("child_a", "Skeleton"));

        // Step 2: child_a arrives -> only child_a should be sent (root unchanged)
        var step2Ops = new List<JsonObject>(step1Ops)
        {
            new()
            {
                ["version"] = "1.0",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = "surf-prog",
                    ["components"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "child_a",
                            ["component"] = "Text",
                            ["text"] = "Loaded!",
                        },
                    },
                },
            },
        };

        var step2 = session.BuildProgressiveUpdates(step2Ops);
        step2.FirstPaint.Should().BeFalse();
        step2.Updates.Should().ContainSingle();
        var delta2 = Unwrap(step2.Updates[0]).Should().BeOfType<ActivityDeltaEvent>().Subject;
        var patch2 = JsonNode.Parse(delta2.Patch.GetRawText())!.AsArray();
        var step2Comps = patch2[0]!["value"]!["updateComponents"]!["components"]!.AsArray().OfType<JsonObject>().ToList();
        step2Comps.Should().ContainSingle();
        step2Comps[0]["id"]!.GetValue<string>().Should().Be("child_a");
        step2Comps[0]["component"]!.GetValue<string>().Should().Be("Text");

        // Finalize: components already match sent snapshots, so only CloseSurface is emitted
        var finalState = A2uiSurfaceStateExtractor.ExtractSurfaceState(step2Ops);
        var finalStep = session.BuildFinalUpdates(finalState.Components, finalState.DataModel);
        finalStep.FirstPaint.Should().BeFalse();
        finalStep.Updates.Should().ContainSingle();
        var closeDelta = Unwrap(finalStep.Updates[0]).Should().BeOfType<ActivityDeltaEvent>().Subject;
        var closePatch = JsonNode.Parse(closeDelta.Patch.GetRawText())!.AsArray();
        closePatch[0]!["path"]!.GetValue<string>().Should().Be("/status");
        closePatch[0]!["value"]!.GetValue<string>().Should().Be("ready");
    }

    [Fact]
    public void SurfaceStateExtractor_AppliesDataModelJsonPointersAndDeleteReset()
    {
        var ops = new List<JsonObject>
        {
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "s1",
                    ["catalogId"] = "cat",
                    ["components"] = new JsonArray
                    {
                        new JsonObject { ["id"] = "old", ["component"] = "Text", ["text"] = "old" },
                    },
                },
            },
            new()
            {
                ["version"] = "1.0",
                ["deleteSurface"] = new JsonObject { ["surfaceId"] = "s1" },
            },
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "s1",
                    ["catalogId"] = "cat",
                    ["components"] = new JsonArray
                    {
                        new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "v1" },
                    },
                },
            },
            new()
            {
                ["version"] = "1.0",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = "s1",
                    ["components"] = new JsonArray
                    {
                        new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "v2" },
                    },
                },
            },
            new()
            {
                ["version"] = "1.0",
                ["updateDataModel"] = new JsonObject
                {
                    ["surfaceId"] = "s1",
                    ["path"] = "/form/a~1b/c~0d",
                    ["value"] = 42,
                },
            },
        };

        var state = A2uiSurfaceStateExtractor.ExtractSurfaceState(ops);
        state.Components.Should().ContainSingle();
        state.Components[0]["id"]!.GetValue<string>().Should().Be("root");
        state.Components[0]["text"]!.GetValue<string>().Should().Be("v2");
        state.DataModel["form"]!["a/b"]!["c~d"]!.GetValue<int>().Should().Be(42);
    }

    [Fact]
    public void ExpressIdentifierNormalizer_RenamesInvalidIdsResolvesCollisionsAndDecompiles()
    {
        var catalog = LoadV10BasicCatalog();
        var renames = ExpressIdentifierNormalizer.ComputeRenames(["foo_bar", "foo-bar", "foo.bar", "1st-item"]);
        renames["foo-bar"].Should().Be("foo_bar_2");
        renames["foo.bar"].Should().Be("foo_bar_3");
        renames["1st-item"].Should().Be("_1st_item");

        var ops = new List<JsonObject>
        {
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "norm-1",
                    ["catalogId"] = catalog.CatalogId,
                    ["components"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "Column",
                            ["children"] = new JsonArray("hdr-1", "1st-text"),
                        },
                        new JsonObject { ["id"] = "hdr-1", ["component"] = "Text", ["text"] = "Hello" },
                        new JsonObject { ["id"] = "1st-text", ["component"] = "Text", ["text"] = "World" },
                    },
                },
            },
        };

        var decompilerService = new A2uiExpressDecompilerService(catalog);
        var result = decompilerService.Decompile(ops);
        result.Renamed.Should().Be(2);
        result.Express.Should().Contain("hdr_1 = Text(\"Hello\")");
        result.Express.Should().Contain("_1st_text = Text(\"World\")");
        result.Express.Should().Contain("root = Column([hdr_1, _1st_text])");
    }

    [Fact]
    public void AguiActivityMessageMiddleware_StashesActivityMessagesAndPreservesIndices()
    {
        var payload = new JsonObject
        {
            ["threadId"] = "t1",
            ["runId"] = "r1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "hi" },
                new JsonObject
                {
                    ["id"] = "a2ui:s1",
                    ["role"] = "activity",
                    ["activityType"] = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
                    ["content"] = new JsonObject { ["surfaceId"] = "s1" },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "update it" },
            },
        };

        var rewrittenBytes = AguiActivityMessageMiddleware.RewriteIfContainsActivityMessages(
            Encoding.UTF8.GetBytes(payload.ToJsonString()));
        var rewritten = JsonNode.Parse(rewrittenBytes)!.AsObject();

        rewritten["messages"]!.AsArray().Should().HaveCount(2);
        var stashed = rewritten["forwardedProps"]![AguiActivityMessageMiddleware.StashedActivitiesKey]!.AsArray();
        stashed.Should().ContainSingle();
        stashed[0]!["messageIndex"]!.GetValue<int>().Should().Be(1);
        rewritten["forwardedProps"]![AguiActivityMessageMiddleware.OriginalMessageCountKey]!.GetValue<int>().Should().Be(3);
    }

    [Fact]
    public void ActiveRunRegistry_CancelsMatchingRunAndSupersedesPreviousThreadRun()
    {
        var registry = new ActiveRunRegistry();
        using var reg1 = registry.Register("thread-1", "run-1", CancellationToken.None);
        using var reg2 = registry.Register("thread-1", "run-2", CancellationToken.None);

        // Registering run-2 on same thread immediately cancels run-1
        reg1.Token.IsCancellationRequested.Should().BeTrue();
        reg2.Token.IsCancellationRequested.Should().BeFalse();

        // Mismatched runId does not stop run-2
        registry.TryStop("thread-1", "run-other").Should().BeFalse();
        reg2.Token.IsCancellationRequested.Should().BeFalse();

        // Matching runId stops run-2
        registry.TryStop("thread-1", "run-2").Should().BeTrue();
        reg2.Token.IsCancellationRequested.Should().BeTrue();
        registry.TryStop("thread-1", "run-2").Should().BeFalse();
    }

    [Fact]
    public void AgentOptions_Validate_RequiresCatalogOrCatalogResolver()
    {
        var catalog = LoadV10BasicCatalog();

        var missingBoth = new A2uiAguiAgentOptions();
        var act = () => missingBoth.Validate();
        act.Should().Throw<InvalidOperationException>();

        var withResolverOnly = new A2uiAguiAgentOptions
        {
            CatalogResolver = _ => catalog,
        };
        withResolverOnly.Validate();

        var blankOperationsProp = new A2uiAguiAgentOptions
        {
            Catalog = catalog,
            Envelope = new A2uiSurfaceEnvelopeOptions { OperationsPropertyName = "   " },
        };
        var actBlankOps = () => blankOperationsProp.Validate();
        actBlankOps.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void SurfaceEnvelopeOptions_OperationsPropertyName_ConfiguresEmissionAndCloning()
    {
        var envelope = new A2uiSurfaceEnvelopeOptions
        {
            OperationsPropertyName = "a2ui_operations",
        };
        var cloned = envelope.Clone();
        cloned.OperationsPropertyName.Should().Be("a2ui_operations");
        cloned.FormatOperationsAppendPath().Should().Be("/a2ui_operations/-");

        var escaped = new A2uiSurfaceEnvelopeOptions { OperationsPropertyName = "a/b~c" };
        escaped.FormatOperationsAppendPath().Should().Be("/a~1b~0c/-");

        var create = Unwrap(A2uiSurfaceEmitter.CreateSurface("surf-custom", "cat-1", envelope: cloned))
            .Should().BeOfType<ActivitySnapshotEvent>().Subject;
        var createContent = JsonNode.Parse(create.Content.GetRawText())!.AsObject();
        createContent["operations"].Should().BeNull();
        createContent["a2ui_operations"]!.AsArray().Should().ContainSingle();

        var upsert = Unwrap(A2uiSurfaceEmitter.UpsertComponents(
                "surf-custom",
                [new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "Hi" }],
                cloned))
            .Should().BeOfType<ActivityDeltaEvent>().Subject;
        JsonNode.Parse(upsert.Patch.GetRawText())!.AsArray()[0]!["path"]!.GetValue<string>()
            .Should().Be("/a2ui_operations/-");

        var dataDelta = Unwrap(A2uiSurfaceEmitter.UpdateDataModel(
                "surf-custom",
                new JsonObject { ["count"] = 1 },
                envelope: cloned))
            .Should().BeOfType<ActivityDeltaEvent>().Subject;
        JsonNode.Parse(dataDelta.Patch.GetRawText())!.AsArray()[0]!["path"]!.GetValue<string>()
            .Should().Be("/a2ui_operations/-");
    }

    [Fact]
    public void ConversationInspector_ExtractSurfacesFromHistory_HonorsOperationsPropertyName()
    {
        var inputJson = new JsonObject
        {
            ["threadId"] = "t-custom-ops",
            ["runId"] = "r-custom-ops",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Show summary" },
                new JsonObject
                {
                    ["id"] = "a2ui:surf-custom-1",
                    ["role"] = "activity",
                    ["activityType"] = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
                    ["content"] = new JsonObject
                    {
                        ["surfaceId"] = "surf-custom-1",
                        ["a2ui_operations"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["version"] = "1.0",
                                ["createSurface"] = new JsonObject
                                {
                                    ["surfaceId"] = "surf-custom-1",
                                    ["catalogId"] = "cat-1",
                                    ["components"] = new JsonArray
                                    {
                                        new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "Initial" },
                                    },
                                },
                            },
                        },
                    },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Update it" },
            },
        };

        var rewrittenBytes = AguiActivityMessageMiddleware.RewriteIfContainsActivityMessages(
            Encoding.UTF8.GetBytes(inputJson.ToJsonString()));
        var runInput = System.Text.Json.JsonSerializer.Deserialize<RunAgentInput>(rewrittenBytes)!;

        AguiConversationInspector.FindTargetPriorSurface(
                runInput,
                A2uiSurfaceEnvelopeOptions.DefaultActivityType,
                explicitTargetSurfaceId: null,
                "Update it")
            .Should().BeNull();

        var found = AguiConversationInspector.FindTargetPriorSurface(
            runInput,
            A2uiSurfaceEnvelopeOptions.DefaultActivityType,
            explicitTargetSurfaceId: null,
            "Update it",
            operationsPropertyName: "a2ui_operations");
        found.Should().NotBeNull();
        found!.SurfaceId.Should().Be("surf-custom-1");
        found.Components.Should().ContainSingle();
    }

    [Fact]
    public void AguiActivityMessageMiddleware_StashesReasoningMessagesAndPreservesIndices()
    {
        var payload = new JsonObject
        {
            ["threadId"] = "t-reason",
            ["runId"] = "r-reason",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "hi" },
                new JsonObject
                {
                    ["id"] = "reason-abc",
                    ["role"] = "reasoning",
                    ["content"] = "Thinking step 1",
                    ["encryptedValue"] = "enc-payload",
                },
                new JsonObject
                {
                    ["id"] = "a2ui:s1",
                    ["role"] = "activity",
                    ["activityType"] = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
                    ["content"] = new JsonObject { ["surfaceId"] = "s1" },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "update it" },
            },
        };

        var rewrittenBytes = AguiActivityMessageMiddleware.RewriteIfContainsActivityMessages(
            Encoding.UTF8.GetBytes(payload.ToJsonString()));
        var rewritten = JsonNode.Parse(rewrittenBytes)!.AsObject();

        rewritten["messages"]!.AsArray().Should().HaveCount(2);
        var stashedReasoning = rewritten["forwardedProps"]![AguiActivityMessageMiddleware.StashedReasoningKey]!.AsArray();
        stashedReasoning.Should().ContainSingle();
        stashedReasoning[0]!["messageIndex"]!.GetValue<int>().Should().Be(1);
        stashedReasoning[0]!["message"]!["content"]!.GetValue<string>().Should().Be("Thinking step 1");

        var stashedActivities = rewritten["forwardedProps"]![AguiActivityMessageMiddleware.StashedActivitiesKey]!.AsArray();
        stashedActivities.Should().ContainSingle();
        stashedActivities[0]!["messageIndex"]!.GetValue<int>().Should().Be(2);
        rewritten["forwardedProps"]![AguiActivityMessageMiddleware.OriginalMessageCountKey]!.GetValue<int>().Should().Be(4);
    }

    [Fact]
    public void A2uiSurfaceEmitter_BuildsReasoningEvents()
    {
        var start = Unwrap(A2uiSurfaceEmitter.ReasoningStart("reason-1")).Should().BeOfType<ReasoningStartEvent>().Subject;
        start.MessageId.Should().Be("reason-1");

        var msgStart = Unwrap(A2uiSurfaceEmitter.ReasoningMessageStart("reason-1")).Should().BeOfType<ReasoningMessageStartEvent>().Subject;
        msgStart.MessageId.Should().Be("reason-1");
        msgStart.Role.Should().Be("reasoning");

        var content = Unwrap(A2uiSurfaceEmitter.ReasoningMessageContent("reason-1", "delta")).Should().BeOfType<ReasoningMessageContentEvent>().Subject;
        content.MessageId.Should().Be("reason-1");
        content.Delta.Should().Be("delta");

        var encrypted = Unwrap(A2uiSurfaceEmitter.ReasoningEncryptedValue("reason-1", "cipher-1")).Should().BeOfType<ReasoningEncryptedValueEvent>().Subject;
        encrypted.Subtype.Should().Be("message");
        encrypted.EntityId.Should().Be("reason-1");
        encrypted.EncryptedValue.Should().Be("cipher-1");

        var msgEnd = Unwrap(A2uiSurfaceEmitter.ReasoningMessageEnd("reason-1")).Should().BeOfType<ReasoningMessageEndEvent>().Subject;
        msgEnd.MessageId.Should().Be("reason-1");

        var end = Unwrap(A2uiSurfaceEmitter.ReasoningEnd("reason-1")).Should().BeOfType<ReasoningEndEvent>().Subject;
        end.MessageId.Should().Be("reason-1");
    }

    [Fact]
    public void ConversationInspector_ExtractsContextAndSummarizesIntelligentUiWithoutPollutingA2uiSurfaces()
    {
        var inputJson = new JsonObject
        {
            ["threadId"] = "t-iui",
            ["runId"] = "r-iui",
            ["context"] = new JsonArray
            {
                new JsonObject { ["description"] = "Design guidelines", ["value"] = "Minimal borders" },
                new JsonObject { ["description"] = "   ", ["value"] = "" },
            },
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Build chart" },
                new JsonObject
                {
                    ["id"] = "call1-activity",
                    ["role"] = "activity",
                    ["activityType"] = AguiConversationInspector.IntelligentUiActivityType,
                    ["content"] = new JsonObject
                    {
                        ["initialHeight"] = 400,
                        ["html"] = new JsonArray("<div>RAW_HTML_BODY</div>"),
                    },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Update it" },
            },
        };

        var rewrittenBytes = AguiActivityMessageMiddleware.RewriteIfContainsActivityMessages(
            Encoding.UTF8.GetBytes(inputJson.ToJsonString()));
        var runInput = System.Text.Json.JsonSerializer.Deserialize<RunAgentInput>(rewrittenBytes)!;

        var ctx = AguiConversationInspector.ExtractContextEntries(runInput);
        ctx.Should().ContainSingle();
        ctx[0].Description.Should().Be("Design guidelines");
        ctx[0].Value.Should().Be("Minimal borders");

        AguiConversationInspector.ExtractSurfacesFromHistory(runInput).Should().BeEmpty();

        var summary = AguiConversationInspector.BuildConversationSummary(runInput, []);
        summary.Should().Contain("assistant: [Rendered interactive widget]");
        summary.Should().NotContain("RAW_HTML_BODY");
    }

    [Fact]
    public void ConversationInspector_SummarizesMcpAppActivitiesWithoutPollutingA2uiSurfaces()
    {
        var inputJson = new JsonObject
        {
            ["threadId"] = "t-mcp-app",
            ["runId"] = "r-mcp-app",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Open weather app" },
                new JsonObject
                {
                    ["id"] = "mcp-app:app-1",
                    ["role"] = "activity",
                    ["activityType"] = AguiConversationInspector.McpAppActivityType,
                    ["content"] = new JsonObject
                    {
                        ["appId"] = "app-1",
                        ["toolName"] = "get_forecast",
                        ["html"] = "<div>SECRET_MCP_HTML</div>",
                    },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Check Sydney next" },
            },
        };

        var rewrittenBytes = AguiActivityMessageMiddleware.RewriteIfContainsActivityMessages(
            Encoding.UTF8.GetBytes(inputJson.ToJsonString()));
        var runInput = System.Text.Json.JsonSerializer.Deserialize<RunAgentInput>(rewrittenBytes)!;

        AguiConversationInspector.ExtractSurfacesFromHistory(runInput).Should().BeEmpty();

        var summary = AguiConversationInspector.BuildConversationSummary(runInput, []);
        summary.Should().Contain("assistant: [Rendered MCP App \"get_forecast\"]");
        summary.Should().NotContain("SECRET_MCP_HTML");
    }

    [Fact]
    public void ConversationInspector_PreservesChronologicalOrderOfStashedActivitiesAndReasoning()
    {
        var inputJson = new JsonObject
        {
            ["threadId"] = "t-chrono",
            ["runId"] = "r-chrono",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "First ask" },
                new JsonObject { ["id"] = "rs1", ["role"] = "reasoning", ["content"] = "Thinking..." },
                new JsonObject
                {
                    ["id"] = "a2ui:surf-1",
                    ["role"] = "activity",
                    ["activityType"] = A2uiSurfaceEnvelopeOptions.DefaultActivityType,
                    ["content"] = new JsonObject { ["surfaceId"] = "surf-1" },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Second ask" },
                new JsonObject
                {
                    ["id"] = "call2-activity",
                    ["role"] = "activity",
                    ["activityType"] = AguiConversationInspector.IntelligentUiActivityType,
                    ["content"] = new JsonObject { ["initialHeight"] = 300 },
                },
                new JsonObject { ["id"] = "u3", ["role"] = "user", ["content"] = "Third ask" },
                new JsonObject
                {
                    ["id"] = "mcp-app:app-9",
                    ["role"] = "activity",
                    ["activityType"] = AguiConversationInspector.McpAppActivityType,
                    ["content"] = new JsonObject { ["appId"] = "app-9", ["toolName"] = "list_flags" },
                },
                new JsonObject { ["id"] = "u4", ["role"] = "user", ["content"] = "Final ask" },
            },
        };

        var rewrittenBytes = AguiActivityMessageMiddleware.RewriteIfContainsActivityMessages(
            Encoding.UTF8.GetBytes(inputJson.ToJsonString()));
        var runInput = System.Text.Json.JsonSerializer.Deserialize<RunAgentInput>(rewrittenBytes)!;

        var lines = AguiConversationInspector.BuildConversationSummary(runInput, []).Split('\n');
        lines.Should().Equal(
            "user: First ask",
            "assistant: [Rendered surface \"surf-1\"]",
            "user: Second ask",
            "assistant: [Rendered interactive widget]",
            "user: Third ask",
            "assistant: [Rendered MCP App \"list_flags\"]",
            "user: Final ask");
    }
}
