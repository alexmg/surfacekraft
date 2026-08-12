namespace A2UI.AgentSdk.Core;

public enum A2uiVersion
{
    V08,
    V09,
    V091,
    V10,
}

public static class A2uiVersionExtensions
{
    public static string Value(this A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V08 => A2uiConstants.Version08,
            A2uiVersion.V09 => A2uiConstants.Version09,
            A2uiVersion.V091 => A2uiConstants.Version091,
            A2uiVersion.V10 => A2uiConstants.Version10,
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, null),
        };

    public static string ServerToClientSchemaFile(this A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V10 => "agent_to_renderer.json",
            _ => "server_to_client.json",
        };

    public static string? CommonTypesSchemaFile(this A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V08 => null,
            A2uiVersion.V09 => "common_types.json",
            A2uiVersion.V091 => "common_types.json",
            A2uiVersion.V10 => "common_types.json",
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, null),
        };
}
