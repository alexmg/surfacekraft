using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Transformers.Macros;
using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.A2ui.Playground.Catalogs;

public sealed record CatalogProfile(
    string CatalogId,
    A2uiCatalog Catalog,
    A2uiCatalog TransportCatalog,
    MacroExpander MacroExpander,
    A2uiExpressDecompilerService DecompilerService,
    JsonObject Capabilities,
    string CSharpCatalogClassName);
