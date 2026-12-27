using AwesomeAssertions;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppBridgePolicyTests
{
    [Fact]
    public void Policy_AutoAllowsSameServerReadOnly_GatesWrites_AndDeniesCrossServerOrModelOnly()
    {
        var policy = new McpAppBridgePolicy();

        // 1. Same-server read-only tool -> Allow automatically
        var readOnly = policy.EvaluateToolCall(new McpAppToolCallRequestContext(
            OwningServerId: "srv-a",
            TargetServerId: "srv-a",
            ToolName: "list_items",
            ReadOnlyHint: true,
            DestructiveHint: false));
        readOnly.Kind.Should().Be(McpAppBridgeDecisionKind.Allow);

        // 2. Unannotated or write tool -> RequireConfirmation until confirmed
        var unconfirmedWrite = policy.EvaluateToolCall(new McpAppToolCallRequestContext(
            OwningServerId: "srv-a",
            TargetServerId: "srv-a",
            ToolName: "create_ticket",
            ReadOnlyHint: false));
        unconfirmedWrite.Kind.Should().Be(McpAppBridgeDecisionKind.RequireConfirmation);

        var confirmedWrite = policy.EvaluateToolCall(new McpAppToolCallRequestContext(
            OwningServerId: "srv-a",
            TargetServerId: "srv-a",
            ToolName: "create_ticket",
            ReadOnlyHint: false,
            UserConfirmed: true));
        confirmedWrite.Kind.Should().Be(McpAppBridgeDecisionKind.Allow);

        // 3. Cross-server call -> Deny by default
        var crossServer = policy.EvaluateToolCall(new McpAppToolCallRequestContext(
            OwningServerId: "srv-a",
            TargetServerId: "srv-b",
            ToolName: "list_items",
            ReadOnlyHint: true));
        crossServer.Kind.Should().Be(McpAppBridgeDecisionKind.Deny);

        // 4. Model-only visibility -> Deny
        var modelOnly = policy.EvaluateToolCall(new McpAppToolCallRequestContext(
            OwningServerId: "srv-a",
            TargetServerId: "srv-a",
            ToolName: "secret_model_tool",
            ReadOnlyHint: true,
            IsVisibleToApp: false));
        modelOnly.Kind.Should().Be(McpAppBridgeDecisionKind.Deny);

        // 5. Explicit deny overrides readOnlyHint
        policy.ExplicitlyDeniedTools.Add("srv-a:list_items");
        policy.EvaluateToolCall(new McpAppToolCallRequestContext(
            OwningServerId: "srv-a",
            TargetServerId: "srv-a",
            ToolName: "list_items",
            ReadOnlyHint: true)).Kind.Should().Be(McpAppBridgeDecisionKind.Deny);

        // 6. Resource reads are server-scoped
        policy.EvaluateResourceRead("srv-a", "srv-a", "ui://srv-a/view.html").Kind
            .Should().Be(McpAppBridgeDecisionKind.Allow);
        policy.EvaluateResourceRead("srv-a", "srv-b", "ui://srv-b/view.html").Kind
            .Should().Be(McpAppBridgeDecisionKind.Deny);
    }
}
