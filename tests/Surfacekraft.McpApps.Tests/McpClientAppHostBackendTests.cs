using System.ComponentModel;
using System.IO.Pipelines;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpClientAppHostBackendTests
{
    private sealed class MutableTimeProvider(DateTimeOffset initialUtc) : TimeProvider
    {
        private DateTimeOffset _now = initialUtc;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    [Fact]
    public void InMemoryResourceCache_RespectsTtlAndInvalidation()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));
        var cache = new InMemoryMcpAppResourceCache(
            maxEntries: 8,
            entryTtl: TimeSpan.FromMinutes(5),
            timeProvider: clock);

        var snapshot = new McpAppResourceSnapshot(
            "ui://demo/widget",
            "<html><body>Hi</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(null));

        cache.TryGet("srv-1", "ui://demo/widget", out _).Should().BeFalse();

        cache.Set("srv-1", "ui://demo/widget", snapshot);
        cache.TryGet("srv-1", "ui://demo/widget", out var hit).Should().BeTrue();
        hit!.Html.Should().Contain("Hi");

        cache.Invalidate("srv-1", "ui://demo/widget");
        cache.TryGet("srv-1", "ui://demo/widget", out _).Should().BeFalse();

        cache.Set("srv-1", "ui://demo/a", snapshot);
        cache.Set("srv-2", "ui://demo/b", snapshot);
        cache.InvalidateServer("srv-1");
        cache.TryGet("srv-1", "ui://demo/a", out _).Should().BeFalse();
        cache.TryGet("srv-2", "ui://demo/b", out _).Should().BeTrue();

        clock.Advance(TimeSpan.FromMinutes(6));
        cache.TryGet("srv-2", "ui://demo/b", out _).Should().BeFalse();
    }

    [Fact]
    public async Task RegisterClientAsync_FiltersAppOnlyTools_CachesUiResources_AndReadsBinaryBlobs()
    {
        var ct = TestContext.Current.CancellationToken;
        var htmlReadCount = 0;

        var clientToServer = new Pipe();
        var serverToClient = new Pipe();

        var hostBuilder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
        });
        hostBuilder.Services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new() { Name = "test-mcp-apps-server", Version = "1.0.0" };
            })
            .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
            .WithListToolsHandler((req, token) =>
            {
                var visibleTool = new Tool
                {
                    Name = "open_board",
                    Description = "Opens the interactive board.",
                    InputSchema = System.Text.Json.JsonDocument.Parse("""{"type":"object","properties":{"filter":{"type":"string"}}}""").RootElement.Clone(),
                    Meta = new JsonObject
                    {
                        ["ui"] = new JsonObject
                        {
                            ["resourceUri"] = "ui://board/index.html",
                            ["visibility"] = new JsonArray { (JsonNode)"model", (JsonNode)"app" },
                        },
                    },
                    Annotations = new ToolAnnotations { ReadOnlyHint = true },
                };

                var appOnlyTool = new Tool
                {
                    Name = "toggle_item",
                    Description = "App-only mutation tool.",
                    InputSchema = System.Text.Json.JsonDocument.Parse("""{"type":"object","properties":{"id":{"type":"string"}}}""").RootElement.Clone(),
                    Meta = new JsonObject
                    {
                        ["ui"] = new JsonObject
                        {
                            ["resourceUri"] = "ui://board/index.html",
                            ["visibility"] = new JsonArray { (JsonNode)"app" },
                        },
                    },
                    Annotations = new ToolAnnotations { ReadOnlyHint = false, DestructiveHint = true },
                };

                return ValueTask.FromResult(new ListToolsResult
                {
                    Tools = [visibleTool, appOnlyTool],
                });
            })
            .WithCallToolHandler((req, token) =>
            {
                var name = req.Params?.Name ?? string.Empty;
                return ValueTask.FromResult(new CallToolResult
                {
                    Content = [new TextContentBlock { Text = $"called:{name}" }],
                });
            })
            .WithReadResourceHandler((req, token) =>
            {
                var uri = req.Params?.Uri ?? string.Empty;
                if (uri == "ui://board/index.html")
                {
                    Interlocked.Increment(ref htmlReadCount);
                    return ValueTask.FromResult(new ReadResourceResult
                    {
                        Contents =
                        [
                            new TextResourceContents
                            {
                                Uri = uri,
                                MimeType = McpAppConstants.HtmlMimeType,
                                Text = "<!doctype html><html><body><h1>Board</h1></body></html>",
                                Meta = new JsonObject
                                {
                                    ["ui"] = new JsonObject
                                    {
                                        ["csp"] = new JsonObject
                                        {
                                            ["connectDomains"] = new JsonArray { (JsonNode)"http://127.0.0.1:5050" },
                                        },
                                    },
                                },
                            },
                        ],
                    });
                }

                if (uri == "data://board/icon.png")
                {
                    return ValueTask.FromResult(new ReadResourceResult
                    {
                        Contents =
                        [
                            BlobResourceContents.FromBytes(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, uri, "image/png"),
                        ],
                    });
                }

                return ValueTask.FromResult(new ReadResourceResult { Contents = [] });
            });

        using var serverHost = hostBuilder.Build();
        await serverHost.StartAsync(ct);
        try
        {
            var transport = new StreamClientTransport(
                clientToServer.Writer.AsStream(),
                serverToClient.Reader.AsStream());
            await using var client = await McpClient.CreateAsync(
                transport,
                new McpClientOptions { Capabilities = McpAppMetadataReader.CreateClientCapabilities() },
                cancellationToken: ct);

            var registry = new InMemoryMcpAppHostRegistry();
            var cache = new InMemoryMcpAppResourceCache();
            var options = new McpAppHostOptions { AllowLoopbackHttpCsp = true };
            var backend = new McpClientAppHostBackend(registry, options, cache);

            var modelTools = await backend.RegisterClientAsync("board", "Board Server", client, ct);

            // Model only sees open_board, NOT app-only toggle_item
            modelTools.Select(t => t.Name).Should().Equal("open_board");
            backend.GetModelTools().Select(t => t.Name).Should().Equal("open_board");

            // Bridge still discovers and calls app-only toggle_item
            var appOnlyDescriptor = await backend.FindToolAsync("board", "toggle_item", ct);
            appOnlyDescriptor.Should().NotBeNull();
            appOnlyDescriptor!.IsVisibleToApp.Should().BeTrue();
            appOnlyDescriptor.DestructiveHint.Should().BeTrue();

            var callResult = await backend.CallToolAsync("board", "toggle_item", new JsonObject { ["id"] = "42" }, ct);
            callResult.IsError.Should().BeFalse();
            callResult.Content!.ToJsonString().Should().Contain("called:toggle_item");

            // ui:// HTML resource is cached across reads and respects AllowLoopbackHttpCsp
            var first = await backend.ReadResourceAsync("board", "ui://board/index.html", ct);
            var second = await backend.ReadResourceAsync("board", "ui://board/index.html", ct);
            first.Should().NotBeNull();
            second.Should().NotBeNull();
            first!.Csp.Policy.Should().Contain("http://127.0.0.1:5050");
            htmlReadCount.Should().Be(1);

            // Cache invalidation forces a fresh read
            backend.InvalidateServerCache("board");
            var third = await backend.ReadResourceAsync("board", "ui://board/index.html", ct);
            third.Should().NotBeNull();
            htmlReadCount.Should().Be(2);

            // Binary blob resource is returned intact via ReadRawResourceAsync
            var blob = await backend.ReadRawResourceAsync("board", "data://board/icon.png", ct);
            blob.Should().NotBeNull();
            blob!.IsBlob.Should().BeTrue();
            blob.MimeType.Should().Be("image/png");
            Convert.FromBase64String(blob.BlobBase64!).Should().Equal(0x89, 0x50, 0x4E, 0x47);
        }
        finally
        {
            await serverHost.StopAsync(ct);
        }
    }
}
