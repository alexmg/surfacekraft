using System.Text.Json.Nodes;
using A2UI.AgentSdk.A2A;
using A2UI.AgentSdk.AgentFramework;

namespace A2UI.AgentSdk.AgentFramework.Tests;

public sealed class A2uiSubagentMapTests
{
    [Fact]
    public void GetKey_PrefixesSurfaceId()
    {
        Assert.Equal("a2ui_surface_id_my_surface", A2uiSubagentMap.GetKey("my_surface"));
    }

    [Fact]
    public void GetSubagentName_Dictionary_ReturnsOwnerWhenPresent()
    {
        var state = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["a2ui_surface_id_surface1"] = "agent_alpha",
        };

        Assert.Equal("agent_alpha", A2uiSubagentMap.GetSubagentName("surface1", state));
    }

    [Fact]
    public void GetSubagentName_Dictionary_ReturnsNullWhenMissingOrNonString()
    {
        var state = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["a2ui_surface_id_numeric"] = 42,
        };

        Assert.Null(A2uiSubagentMap.GetSubagentName("missing", state));
        Assert.Null(A2uiSubagentMap.GetSubagentName("numeric", state));
    }

    [Fact]
    public void GetSubagentName_JsonObject_ReturnsOwnerWhenPresent()
    {
        var state = new JsonObject
        {
            ["a2ui_surface_id_surface1"] = "agent_alpha",
        };

        Assert.Equal("agent_alpha", A2uiSubagentMap.GetSubagentName("surface1", state));
    }

    [Fact]
    public void GetSubagentName_JsonObject_ReturnsNullWhenMissingOrNonString()
    {
        var state = new JsonObject
        {
            ["a2ui_surface_id_numeric"] = 42,
        };

        Assert.Null(A2uiSubagentMap.GetSubagentName("missing", state));
        Assert.Null(A2uiSubagentMap.GetSubagentName("numeric", state));
    }

    [Fact]
    public void GetSubagentNameForClientEvent_Action_ReturnsOwningSubagent()
    {
        var part = A2uiA2a.CreateA2uiPart(new JsonObject
        {
            ["action"] = new JsonObject { ["surfaceId"] = "surface1" },
        });
        var state = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["a2ui_surface_id_surface1"] = "agent_beta",
        };

        Assert.Equal("agent_beta", A2uiSubagentMap.GetSubagentNameForClientEvent(part, state));
    }

    [Fact]
    public void GetSubagentNameForClientEvent_Error_ReturnsOwningSubagent()
    {
        var part = A2uiA2a.CreateA2uiPart(new JsonObject
        {
            ["error"] = new JsonObject { ["surfaceId"] = "surface1" },
        });
        var state = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["a2ui_surface_id_surface1"] = "agent_beta",
        };

        Assert.Equal("agent_beta", A2uiSubagentMap.GetSubagentNameForClientEvent(part, state));
    }

    [Fact]
    public void GetSubagentNameForClientEvent_NullOrNonA2uiPart_ReturnsNull()
    {
        var nonA2uiPart = new A2uiDataPart(
            new JsonObject
            {
                ["action"] = new JsonObject { ["surfaceId"] = "surface1" },
            },
            new Dictionary<string, object>(StringComparer.Ordinal));
        var missingSurfaceIdPart = A2uiA2a.CreateA2uiPart(new JsonObject
        {
            ["action"] = new JsonObject(),
        });
        var state = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["a2ui_surface_id_surface1"] = "agent_beta",
        };

        Assert.Null(A2uiSubagentMap.GetSubagentNameForClientEvent(null, state));
        Assert.Null(A2uiSubagentMap.GetSubagentNameForClientEvent(nonA2uiPart, state));
        Assert.Null(A2uiSubagentMap.GetSubagentNameForClientEvent(missingSurfaceIdPart, state));
    }

    [Fact]
    public void UpdateFromServerEvent_TracksAndDeletesSurfaceOwnership()
    {
        var state = new Dictionary<string, object?>(StringComparer.Ordinal);
        var createMsg = new JsonObject
        {
            ["createSurface"] = new JsonObject { ["surfaceId"] = "s1" },
        };

        var createdDelta = A2uiSubagentMap.UpdateFromServerEvent(createMsg, "agent_alpha", state);
        Assert.Equal("agent_alpha", createdDelta["a2ui_surface_id_s1"]);
        Assert.Equal("agent_alpha", A2uiSubagentMap.GetSubagentName("s1", state));

        var duplicateEx = Assert.Throws<SurfaceIdAlreadyExistsError>(() =>
            A2uiSubagentMap.UpdateFromServerEvent(createMsg, "agent_beta", state));
        Assert.Equal("s1", duplicateEx.SurfaceId);

        var deleteMsg = new JsonObject
        {
            ["deleteSurface"] = new JsonObject { ["surfaceId"] = "s1" },
        };
        var deletedDelta = A2uiSubagentMap.UpdateFromServerEvent(deleteMsg, "agent_alpha", state);
        Assert.True(deletedDelta.ContainsKey("a2ui_surface_id_s1"));
        Assert.Null(deletedDelta["a2ui_surface_id_s1"]);
        Assert.Null(A2uiSubagentMap.GetSubagentName("s1", state));
    }

    [Fact]
    public void StripUnownedSurfacesFromDataModel_RetainsOnlyOwnedSurfaces()
    {
        var state = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["a2ui_surface_id_s1"] = "agent_alpha",
            ["a2ui_surface_id_s2"] = "agent_beta",
        };
        var clientDataModel = new JsonObject
        {
            ["surfaces"] = new JsonObject
            {
                ["s1"] = new JsonObject { ["count"] = 1 },
                ["s2"] = new JsonObject { ["count"] = 2 },
            },
        };

        A2uiSubagentMap.StripUnownedSurfacesFromDataModel("agent_alpha", clientDataModel, state);

        var surfaces = Assert.IsType<JsonObject>(clientDataModel["surfaces"]);
        Assert.True(surfaces.ContainsKey("s1"));
        Assert.False(surfaces.ContainsKey("s2"));
    }
}
