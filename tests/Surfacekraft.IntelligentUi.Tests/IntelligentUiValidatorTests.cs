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
        issues.Select(i => i.Code).Should().Contain(["OGUI001", "OGUI002", "OGUI003", "OGUI004", "OGUI005", "OGUI006"]);
        issues.Where(i => i.Code is "OGUI001" or "OGUI002" or "OGUI003" or "OGUI004")
            .Should().OnlyContain(i => i.Severity == IntelligentUiValidationSeverity.Error);
        issues.Where(i => i.Code is "OGUI005" or "OGUI006")
            .Should().OnlyContain(i => i.Severity == IntelligentUiValidationSeverity.Warning);
    }
}
