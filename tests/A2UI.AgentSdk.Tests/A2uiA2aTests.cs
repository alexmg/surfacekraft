using System.Text.Json.Nodes;
using A2UI.AgentSdk.A2A;
using A2UI.AgentSdk.Core;

namespace A2UI.AgentSdk.Tests;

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
}
