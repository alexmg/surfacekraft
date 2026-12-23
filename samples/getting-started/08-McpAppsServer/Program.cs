using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Extensions.Apps;
using Surfacekraft.McpApps;

namespace McpAppsServer;

/// <summary>
/// Minimal ASP.NET Core MCP Apps (SEP-1865 / <c>io.modelcontextprotocol/ui</c>) server.
/// Exposes Streamable HTTP MCP at <c>/mcp</c> using <c>ModelContextProtocol.Extensions.Apps</c>
/// and <c>Surfacekraft.McpApps</c>. Connect Surfacekraft Playground (MCP Servers drawer) or any
/// MCP Apps-capable host to <c>http://localhost:5058/mcp</c>.
/// </summary>
public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new()
                {
                    Name = "surfacekraft-demo-mcp-apps",
                    Version = "1.0.0",
                };
            })
            .WithHttpTransport()
            .WithTools<WeatherAppTools>()
            .WithResources<WeatherAppResources>()
            .WithMcpApps();

        var app = builder.Build();

        app.MapGet("/", () => Results.Json(new
        {
            name = "Surfacekraft Demo MCP Apps Server",
            mcpEndpoint = "/mcp",
            resourceUri = WeatherAppResources.WeatherCardUri,
            mimeType = McpAppConstants.HtmlMimeType,
        }));

        app.MapMcp("/mcp");

        app.Run();
    }
}
