using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Extensions.Apps;
using Surfacekraft.McpApps;

namespace McpAppsServer;

/// <summary>
/// Minimal .NET MCP Apps (SEP-1865 / <c>io.modelcontextprotocol/ui</c>) server.
/// Exposes Streamable HTTP MCP at <c>/mcp</c> by default (connect to <c>http://localhost:5058/mcp</c>),
/// or runs over stdio when launched with <c>--stdio</c> (used automatically by Surfacekraft Playground).
/// </summary>
public static class Program
{
    public static async Task Main(string[] args)
    {
        if (args.Contains("--stdio", StringComparer.OrdinalIgnoreCase))
        {
            var stdioBuilder = Host.CreateApplicationBuilder(args);
            stdioBuilder.Logging.ClearProviders();
            stdioBuilder.Logging.AddConsole(options =>
            {
                options.LogToStandardErrorThreshold = LogLevel.Trace;
            });

            stdioBuilder.Services
                .AddMcpServer(options =>
                {
                    options.ServerInfo = new()
                    {
                        Name = "surfacekraft-demo-mcp-apps",
                        Version = "1.0.0",
                    };
                })
                .WithStdioServerTransport()
                .WithTools<FeatureFlagAppTools>()
                .WithResources<FeatureFlagAppResources>()
                .WithMcpApps();

            await stdioBuilder.Build().RunAsync().ConfigureAwait(false);
            return;
        }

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
            .WithTools<FeatureFlagAppTools>()
            .WithResources<FeatureFlagAppResources>()
            .WithMcpApps();

        var app = builder.Build();

        app.MapGet("/", () => Results.Json(new
        {
            name = "Surfacekraft Demo MCP Apps Server",
            mcpEndpoint = "/mcp",
            resourceUri = FeatureFlagAppResources.ConsoleUri,
            mimeType = McpAppConstants.HtmlMimeType,
        }));

        app.MapMcp("/mcp");

        await app.RunAsync().ConfigureAwait(false);
    }
}
