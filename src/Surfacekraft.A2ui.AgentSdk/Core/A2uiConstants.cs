namespace Surfacekraft.A2ui.AgentSdk.Core;

/// <summary>
/// Well-known schema keys, capability keys, protocol version strings, and prompt delimiter constants for A2UI.
/// </summary>
public static class A2uiConstants
{
    /// <summary>Schema map key for the server-to-client message schema.</summary>
    public const string ServerToClientSchemaKey = "server_to_client";

    /// <summary>Schema map key for shared common-types definitions.</summary>
    public const string CommonTypesSchemaKey = "common_types";

    /// <summary>Schema map key for a component catalog schema.</summary>
    public const string CatalogSchemaKey = "catalog";

    /// <summary>JSON property key for catalog component definitions.</summary>
    public const string CatalogComponentsKey = "components";

    /// <summary>JSON property key for a catalog identifier.</summary>
    public const string CatalogIdKey = "catalogId";

    /// <summary>JSON property key for catalog style definitions.</summary>
    public const string CatalogStylesKey = "styles";

    /// <summary>JSON property key for a surface identifier.</summary>
    public const string SurfaceIdKey = "surfaceId";

    /// <summary>Capability property key listing supported catalog IDs.</summary>
    public const string SupportedCatalogIdsKey = "supportedCatalogIds";

    /// <summary>Capability property key containing inline catalog definitions.</summary>
    public const string InlineCatalogsKey = "inlineCatalogs";

    /// <summary>Metadata property key for v0.8/v0.9 client capabilities.</summary>
    public const string A2uiClientCapabilitiesKey = "a2uiClientCapabilities";

    /// <summary>Metadata property key for v1.0 renderer capabilities.</summary>
    public const string A2uiRendererCapabilitiesKey = "a2uiRendererCapabilities";

    /// <summary>Metadata property key for client data model state.</summary>
    public const string A2uiClientDataModelKey = "a2uiClientDataModel";

    /// <summary>Property key inside <see cref="A2uiClientDataModelKey"/> holding surface state entries.</summary>
    public const string A2uiClientDataModelSurfacesKey = "surfaces";

    /// <summary>Base URL prefix for standard A2UI specification schemas.</summary>
    public const string BaseSchemaUrl = "https://a2ui.org/";

    /// <summary>Default display name assigned to inline catalogs.</summary>
    public const string InlineCatalogName = "inline";

    /// <summary>Canonical string for A2UI v0.8.</summary>
    public const string Version08 = "0.8";

    /// <summary>Canonical string for A2UI v0.9.</summary>
    public const string Version09 = "0.9";

    /// <summary>Canonical string for A2UI v0.9.1.</summary>
    public const string Version091 = "0.9.1";

    /// <summary>Canonical string for A2UI v1.0.</summary>
    public const string Version10 = "1.0";

    /// <summary>Canonical numeric version string for A2UI v1.0.</summary>
    public const string CanonicalVersion10 = "1.0";

    /// <summary>Opening delimiter tag for DirectJson A2UI output blocks.</summary>
    public const string A2uiOpenTag = "<a2ui-json>";

    /// <summary>Closing delimiter tag for DirectJson A2UI output blocks.</summary>
    public const string A2uiCloseTag = "</a2ui-json>";

    /// <summary>Opening delimiter tag for Express DSL output blocks.</summary>
    public const string A2uiExpressOpenTag = "<a2ui>";

    /// <summary>Closing delimiter tag for Express DSL output blocks.</summary>
    public const string A2uiExpressCloseTag = "</a2ui>";

    /// <summary>Prompt delimiter marking the start of an embedded A2UI JSON schema block.</summary>
    public const string A2uiSchemaBlockStart = "---BEGIN A2UI JSON SCHEMA---";

    /// <summary>Prompt delimiter marking the end of an embedded A2UI JSON schema block.</summary>
    public const string A2uiSchemaBlockEnd = "---END A2UI JSON SCHEMA---";

    /// <summary>Markdown heading inserted before prompt examples.</summary>
    public const string ExamplesHeading = "\n\n### Examples:\n\n";

    /// <summary>Default workflow instructions embedded in DirectJson system prompts.</summary>
    public const string DefaultWorkflowRules =
        "\n" +
        "The generated response MUST follow these rules:\n" +
        "- The response can contain one or more A2UI JSON blocks.\n" +
        "- Each A2UI JSON block MUST be wrapped in literal `<a2ui-json>` and `</a2ui-json>` tags (always include both the opening and closing tags; do NOT wrap the tags in backticks or replace the opening tag with a markdown code fence such as ```json).\n" +
        "- Between or around these blocks, you can provide conversational text.\n" +
        "- The JSON part MUST be a JSON array of A2UI messages, each following the provided A2UI JSON SCHEMA.\n" +
        "- Top-Down Component Ordering: Within the `components` list of a message:\n" +
        "    - The 'root' component MUST be the FIRST element.\n" +
        "    - Parent components MUST appear before their child components.\n" +
        "    This specific ordering allows the streaming parser to yield and render the UI incrementally as it arrives.\n";
}
