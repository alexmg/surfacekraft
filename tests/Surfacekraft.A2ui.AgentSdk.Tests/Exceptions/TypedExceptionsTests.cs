using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class TypedExceptionsTests
{
    [Fact]
    public void A2uiValidationError_IsSubclassOfA2uiError()
    {
        var ex = new A2uiValidationError("test");
        Assert.IsAssignableFrom<A2uiError>(ex);
        Assert.IsAssignableFrom<InvalidOperationException>(ex);
    }

    [Fact]
    public void A2uiParseError_SupportsLineAndColumn()
    {
        var ex = new A2uiParseError("parse failed", line: 10, column: 5);
        Assert.Equal(10, ex.Line);
        Assert.Equal(5, ex.Column);
    }

    [Fact]
    public void A2uiCatalogError_SupportsCatalogId()
    {
        var ex = new A2uiCatalogError("catalog error", "my:catalog");
        Assert.Equal("my:catalog", ex.CatalogId);
    }

    [Fact]
    public void A2uiErrorDetail_CarriesStructuredInfo()
    {
        var detail = new A2uiErrorDetail("detail message", category: "validation", line: 42, column: 7);
        Assert.Equal("detail message", detail.Message);
        Assert.Equal("validation", detail.Category);
        Assert.Equal(42, detail.Line);
        Assert.Equal(7, detail.Column);
    }
}
