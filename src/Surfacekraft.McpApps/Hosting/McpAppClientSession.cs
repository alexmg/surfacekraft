using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Surfacekraft.McpApps;

/// <summary>
/// Shared SEP-1865 mediation helpers over one connected <see cref="McpClient"/>: timeout-bounded
/// <c>tools/call</c>, <c>ui://</c> <c>resources/read</c> (with <see cref="McpAppCspBuilder"/> applied), raw text/binary
/// <c>resources/read</c>, and <c>notifications/resources/list_changed</c> subscription.
/// </summary>
public sealed class McpAppClientSession
{
    private static readonly TimeSpan DefaultResourceTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultToolTimeout = TimeSpan.FromSeconds(60);

    private readonly McpClient _client;
    private readonly TimeSpan _requestTimeout;
    private readonly bool _allowLoopbackHttpCsp;

    /// <summary>Initializes a new <see cref="McpAppClientSession"/>.</summary>
    /// <param name="client">The connected MCP client.</param>
    /// <param name="requestTimeout">Per-request timeout; when not positive, 30 s (resources) and 60 s (tools) apply.</param>
    /// <param name="allowLoopbackHttpCsp">Whether <c>http://localhost</c> origins are allowed in resource CSP declarations.</param>
    public McpAppClientSession(McpClient client, TimeSpan requestTimeout = default, bool allowLoopbackHttpCsp = false)
    {
        ArgumentNullException.ThrowIfNull(client);

        _client = client;
        _requestTimeout = requestTimeout;
        _allowLoopbackHttpCsp = allowLoopbackHttpCsp;
    }

    /// <summary>Gets the wrapped MCP client.</summary>
    public McpClient Client => _client;

    /// <summary>Reads a <c>ui://</c> HTML resource into a validated <see cref="McpAppResourceSnapshot"/>, or <see langword="null"/> when it has no HTML text.</summary>
    public async Task<McpAppResourceSnapshot?> ReadResourceAsync(
        string resourceUri,
        CancellationToken cancellationToken = default)
    {
        using var timeoutCts = LinkWithTimeout(cancellationToken, DefaultResourceTimeout);
        var result = await _client.ReadResourceAsync(resourceUri, cancellationToken: timeoutCts.Token)
            .ConfigureAwait(false);
        var textContent = result.Contents?.OfType<TextResourceContents>().FirstOrDefault();
        if (textContent is null || string.IsNullOrWhiteSpace(textContent.Text))
        {
            return null;
        }

        var mimeType = string.IsNullOrWhiteSpace(textContent.MimeType)
            ? McpAppConstants.HtmlMimeType
            : textContent.MimeType;
        var meta = McpAppMetadataReader.ReadResourceMetadata(textContent.Meta);
        var csp = McpAppCspBuilder.Build(meta, allowLoopbackHttp: _allowLoopbackHttpCsp);

        return new McpAppResourceSnapshot(
            ResourceUri: textContent.Uri ?? resourceUri,
            Html: textContent.Text,
            MimeType: mimeType,
            Metadata: meta,
            Csp: csp);
    }

    /// <summary>Reads the first text or binary (<see cref="BlobResourceContents"/>) content of a resource.</summary>
    public async Task<McpAppResourceReadResult?> ReadRawResourceAsync(
        string resourceUri,
        CancellationToken cancellationToken = default)
    {
        using var timeoutCts = LinkWithTimeout(cancellationToken, DefaultResourceTimeout);
        var result = await _client.ReadResourceAsync(resourceUri, cancellationToken: timeoutCts.Token)
            .ConfigureAwait(false);

        switch (result.Contents?.FirstOrDefault())
        {
            case TextResourceContents text:
                return new McpAppResourceReadResult(
                    Uri: text.Uri ?? resourceUri,
                    MimeType: text.MimeType,
                    Text: text.Text);

            case BlobResourceContents blob:
                var base64 = !blob.Blob.IsEmpty
                    ? Encoding.UTF8.GetString(blob.Blob.Span)
                    : !blob.DecodedData.IsEmpty
                        ? Convert.ToBase64String(blob.DecodedData.Span)
                        : string.Empty;
                return new McpAppResourceReadResult(
                    Uri: blob.Uri ?? resourceUri,
                    MimeType: blob.MimeType,
                    BlobBase64: base64);

            default:
                return null;
        }
    }

    /// <summary>Calls <paramref name="toolName"/> and converts the result via <see cref="McpAppToolWrapper.ConvertToolResultToJson"/>.</summary>
    public async Task<McpAppToolExecutionResult> CallToolAsync(
        string toolName,
        JsonObject? arguments,
        CancellationToken cancellationToken = default)
    {
        using var timeoutCts = LinkWithTimeout(cancellationToken, DefaultToolTimeout);

        Dictionary<string, object?>? argDict = null;
        if (arguments is { Count: > 0 })
        {
            argDict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var (key, value) in arguments)
            {
                if (value is null)
                {
                    argDict[key] = null;
                }
                else
                {
                    using var doc = JsonDocument.Parse(value.ToJsonString());
                    argDict[key] = doc.RootElement.Clone();
                }
            }
        }

        var callResult = await _client.CallToolAsync(toolName, arguments: argDict, cancellationToken: timeoutCts.Token)
            .ConfigureAwait(false);
        var (node, isError) = McpAppToolWrapper.ConvertToolResultToJson(callResult);
        return new McpAppToolExecutionResult(node, isError);
    }

    /// <summary>
    /// Invokes <paramref name="onResourceListChanged"/> whenever the server sends
    /// <c>notifications/resources/list_changed</c> (for example, to invalidate cached <c>ui://</c> bundles).
    /// The registration ends when the client is disposed or the returned handle is disposed.
    /// </summary>
    public IAsyncDisposable SubscribeResourceListChanged(Action onResourceListChanged)
    {
        ArgumentNullException.ThrowIfNull(onResourceListChanged);

        return _client.RegisterNotificationHandler(
            NotificationMethods.ResourceListChangedNotification,
            (_, _) =>
            {
                onResourceListChanged();
                return ValueTask.CompletedTask;
            });
    }

    private CancellationTokenSource LinkWithTimeout(CancellationToken cancellationToken, TimeSpan fallbackTimeout)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_requestTimeout > TimeSpan.Zero ? _requestTimeout : fallbackTimeout);
        return cts;
    }
}
