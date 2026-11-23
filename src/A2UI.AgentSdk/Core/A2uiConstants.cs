namespace A2UI.AgentSdk.Core;

public static class A2uiConstants
{
    public const string ServerToClientSchemaKey = "server_to_client";
    public const string CommonTypesSchemaKey = "common_types";
    public const string CatalogSchemaKey = "catalog";
    public const string CatalogComponentsKey = "components";
    public const string CatalogIdKey = "catalogId";
    public const string CatalogStylesKey = "styles";
    public const string SurfaceIdKey = "surfaceId";

    public const string SupportedCatalogIdsKey = "supportedCatalogIds";
    public const string InlineCatalogsKey = "inlineCatalogs";
    public const string A2uiClientCapabilitiesKey = "a2uiClientCapabilities";
    public const string A2uiRendererCapabilitiesKey = "a2uiRendererCapabilities";
    public const string A2uiClientDataModelKey = "a2uiClientDataModel";
    public const string A2uiClientDataModelSurfacesKey = "surfaces";

    public const string BaseSchemaUrl = "https://a2ui.org/";
    public const string InlineCatalogName = "inline";

    public const string Version08 = "0.8";
    public const string Version09 = "0.9";
    public const string Version091 = "0.9.1";
    public const string Version10 = "1.0";
    public const string CanonicalVersion10 = "1.0";

    public const string A2uiOpenTag = "<a2ui-json>";
    public const string A2uiCloseTag = "</a2ui-json>";
    public const string A2uiExpressOpenTag = "<a2ui>";
    public const string A2uiExpressCloseTag = "</a2ui>";
    public const string A2uiSchemaBlockStart = "---BEGIN A2UI JSON SCHEMA---";
    public const string A2uiSchemaBlockEnd = "---END A2UI JSON SCHEMA---";
    public const string ExamplesHeading = "\n\n### Examples:\n\n";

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
