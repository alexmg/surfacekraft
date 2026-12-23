using AwesomeAssertions;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class IntelligentUiValidatorTests
{
    [Fact]
    public void Validate_CleanPayloadWithAsyncHelper_ReturnsNoIssues()
    {
        var payload = new IntelligentUiPayload
        {
            InitialHeight = 480,
            Css = ".box { padding: 12px; }",
            Html = "<div class='box'><button id='go'>Run</button></div>",
            JsFunctions = """
                async function loadChart() {
                  const mod = await import('chart.js/auto');
                  return mod;
                }
                // await inside comment is fine
                const label = "await inside string is fine";
                """,
            JsExpressions = ["loadChart()"],
        };

        IntelligentUiValidator.Validate(payload).Should().BeEmpty();
    }

    [Fact]
    public void Validate_DetectsMissingHtmlForbiddenApisTopLevelAwaitAndWarnings()
    {
        var payload = new IntelligentUiPayload
        {
            InitialHeight = 10,
            Html = "   ",
            JsFunctions = """
                const mod = await import('d3');
                localStorage.setItem('k', 'v');
                fetch('/api/secret');
                document.addEventListener('DOMContentLoaded', () => {});
                """,
        };

        var issues = IntelligentUiValidator.Validate(payload);
        issues.Select(i => i.Code).Should().Contain(["IUI001", "IUI002", "IUI003", "IUI004", "IUI005", "IUI006"]);
        issues.Where(i => i.Code is "IUI001" or "IUI002" or "IUI003" or "IUI004")
            .Should().OnlyContain(i => i.Severity == IntelligentUiValidationSeverity.Error);
        issues.Where(i => i.Code is "IUI005" or "IUI006")
            .Should().OnlyContain(i => i.Severity == IntelligentUiValidationSeverity.Warning);
    }
}
