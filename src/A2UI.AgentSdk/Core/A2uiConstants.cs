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

    public const string BaseSchemaUrl = "https://a2ui.org/";
    public const string InlineCatalogName = "inline";

    public const string Version08 = "0.8";
    public const string Version09 = "0.9";
    public const string Version091 = "0.9.1";
    public const string Version10 = "v1.0";

    public const string A2uiOpenTag = "<a2ui-json>";
    public const string A2uiCloseTag = "</a2ui-json>";
    public const string A2uiSchemaBlockStart = "---BEGIN A2UI JSON SCHEMA---";
    public const string A2uiSchemaBlockEnd = "---END A2UI JSON SCHEMA---";

    public const string DefaultWorkflowRules =
        """
        The generated response MUST follow these rules:
        - The response can contain one or more A2UI JSON blocks.
        - Each A2UI JSON block MUST be wrapped in `<a2ui-json>` and `</a2ui-json>` tags.
        - Between or around these blocks, you can provide conversational text.
        - The JSON part MUST be a single, raw JSON object (usually a list of A2UI messages) and MUST validate against the provided A2UI JSON SCHEMA.
        - Top-Down Component Ordering: Within the `components` list of a message:
            - The 'root' component MUST be the FIRST element.
            - Parent components MUST appear before their child components.
        """;
}
