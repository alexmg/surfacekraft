using System.Text.Json.Nodes;
using A2UI.AgentSdk.A2A;
using A2UI.AgentSdk.Core;

namespace A2UI.AgentSdk.A2A.Tests;

public sealed class A2uiA2aTests
{
    [Fact]
    public void CreateA2uiPart_UsesLegacyMimeTypeForLegacyVersionsAndDefault()
    {
        var payload = new JsonObject { ["id"] = "x" };

        var defaultVersionPart = A2uiA2a.CreateA2uiPart(payload);
        var v08Part = A2uiA2a.CreateA2uiPart(payload, A2uiVersion.V08);
        var v09Part = A2uiA2a.CreateA2uiPart(payload, A2uiVersion.V09);

        Assert.Equal(A2uiA2a.LegacyA2uiMimeType, defaultVersionPart.Metadata[A2uiA2a.MimeTypeKey]);
        Assert.Equal(A2uiA2a.LegacyA2uiMimeType, v08Part.Metadata[A2uiA2a.MimeTypeKey]);
        Assert.Equal(A2uiA2a.LegacyA2uiMimeType, v09Part.Metadata[A2uiA2a.MimeTypeKey]);
    }

    [Fact]
    public void CreateA2uiPart_UsesModernMimeTypeForV091()
    {
        var payload = new JsonObject { ["id"] = "x" };

        var part = A2uiA2a.CreateA2uiPart(payload, A2uiVersion.V091);

        Assert.Equal(A2uiA2a.A2uiMimeType, part.Metadata[A2uiA2a.MimeTypeKey]);
    }

    [Fact]
    public void TryActivateVersion_ActivatesNewestEvenForNewerUnknownVersion()
    {
        var requested = new[]
        {
            "https://a2ui.org/a2a-extension/a2ui/v0.9",
            "https://a2ui.org/a2a-extension/a2ui/v1.0",
        };
        var advertised = new[]
        {
            "https://a2ui.org/a2a-extension/a2ui/v1.0",
        };

        var result = A2uiA2a.TryActivateVersion(requested, advertised);

        Assert.Equal("https://a2ui.org/a2a-extension/a2ui/v1.0", result.Activated);
        Assert.Equal("1.0", result.Version);
    }

    [Fact]
    public void TryActivate_PreservesActivationForUnknownVersionAndReturnsNullEnumVersion()
    {
        var requested = new[] { "https://a2ui.org/a2a-extension/a2ui/v9.9" };
        var advertised = new[] { "https://a2ui.org/a2a-extension/a2ui/v9.9" };

        var result = A2uiA2a.TryActivate(requested, advertised);

        Assert.Equal("https://a2ui.org/a2a-extension/a2ui/v9.9", result.Activated);
        Assert.Null(result.Version);
    }

    [Fact]
    public void TryActivate_MapsV10ToA2uiVersionV10()
    {
        var requested = new[] { "https://a2ui.org/a2a-extension/a2ui/v1.0" };
        var advertised = new[] { "https://a2ui.org/a2a-extension/a2ui/v1.0" };

        var result = A2uiA2a.TryActivate(requested, advertised);

        Assert.Equal("https://a2ui.org/a2a-extension/a2ui/v1.0", result.Activated);
        Assert.Equal(A2uiVersion.V10, result.Version);
    }
}
