using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.A2a.Tests;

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

    [Theory]
    [InlineData(A2uiVersion.V09, "v0.9")]
    [InlineData(A2uiVersion.V091, "v0.9.1")]
    [InlineData(A2uiVersion.V10, "1.0")]
    public void CreateA2uiPart_AddsMissingWireVersionForV09AndLaterWithoutMutatingInput(
        A2uiVersion version,
        string expectedWireVersion)
    {
        var message = new JsonObject
        {
            ["deleteSurface"] = new JsonObject { ["surfaceId"] = "s" },
        };

        var part = A2uiA2a.CreateA2uiPart(message, version);

        var partObj = Assert.IsType<JsonObject>(part.Data);
        Assert.Equal(expectedWireVersion, partObj["version"]?.GetValue<string>());
        Assert.Equal("s", partObj["deleteSurface"]?["surfaceId"]?.GetValue<string>());
        Assert.False(message.ContainsKey("version"));
    }

    [Fact]
    public void CreateA2uiPart_KeepsMessageOwnVersionAndInfersMimeTypeWhenVersionOmitted()
    {
        var message = new JsonObject
        {
            ["version"] = "v0.9.1",
            ["deleteSurface"] = new JsonObject { ["surfaceId"] = "s" },
        };

        var inferredPart = A2uiA2a.CreateA2uiPart(message);
        var overriddenPart = A2uiA2a.CreateA2uiPart(message, A2uiVersion.V10);

        Assert.Equal(A2uiA2a.A2uiMimeType, inferredPart.Metadata[A2uiA2a.MimeTypeKey]);
        Assert.Equal("v0.9.1", Assert.IsType<JsonObject>(overriddenPart.Data)["version"]?.GetValue<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0.8")]
    [InlineData("7.3")]
    public void CreateA2uiPart_AddsNoVersionWhenNoneApplies(string? version)
    {
        var message = new JsonObject
        {
            ["deleteSurface"] = new JsonObject { ["surfaceId"] = "s" },
        };

        var part = A2uiA2a.CreateA2uiPart(message, version);

        Assert.False(Assert.IsType<JsonObject>(part.Data).ContainsKey("version"));
    }
}
