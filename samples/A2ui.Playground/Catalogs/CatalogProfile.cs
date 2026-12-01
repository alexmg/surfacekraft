using System.Text.Json.Nodes;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Transformers.Macros;
using A2ui.Hosting.AGUI;

namespace A2ui.Playground.Catalogs;

public sealed record CatalogProfile(
    string CatalogId,
    A2uiCatalog Catalog,
    A2uiCatalog TransportCatalog,
    MacroExpander MacroExpander,
    A2uiExpressDecompilerService DecompilerService,
    JsonObject Capabilities,
    string CSharpCatalogClassName);
