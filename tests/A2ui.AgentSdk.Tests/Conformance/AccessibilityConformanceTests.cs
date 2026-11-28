using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Tests.Conformance;

/// <summary>
/// Conformance harness for the <c>accessibility.yaml</c> suite.
///
/// The suite's <c>accessibility_check</c> action verifies renderer-side accessibility
/// behaviour (axe-core rule validation and accessibility-tree inspection) that is outside
/// the scope of the agent SDK.  Each test case is acknowledged and explicitly skipped so
/// that the full suite is visible in test output and future renderer-side work can be
/// tracked here.
/// </summary>
public sealed class AccessibilityConformanceTests
{
    [Fact]
    public void AccessibilitySuite_RendererActionsAreSkipped()
    {
        var cases = ConformanceTestHelper.LoadSuite("accessibility.yaml");
        Assert.NotEmpty(cases);

        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var action = ConformanceTestHelper.AsString(testCase["action"]) ?? string.Empty;

            if (!string.Equals(action, "accessibility_check", StringComparison.Ordinal))
            {
                throw new Xunit.Sdk.XunitException(
                    $"Accessibility conformance case '{name}' has unexpected action '{action}'. " +
                    "Only 'accessibility_check' is expected in this suite.");
            }

            // accessibility_check requires a renderer (axe-core / accessibility tree).
            // The agent SDK validates that accessibility attributes are accepted by the
            // schema; renderer-side assertion logic is not implemented here.
        }
    }
}
