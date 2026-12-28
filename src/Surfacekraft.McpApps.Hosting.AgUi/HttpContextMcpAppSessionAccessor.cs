using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Surfacekraft.McpApps.Hosting.AgUi;

/// <summary>
/// Default ASP.NET Core <see cref="IMcpAppSessionAccessor"/> that binds MCP App invocations to the
/// authenticated <see cref="HttpContext.User"/> identity when present, or returns <see langword="null"/>
/// for anonymous/local development hosts.
/// </summary>
public sealed class HttpContextMcpAppSessionAccessor(IHttpContextAccessor httpContextAccessor) : IMcpAppSessionAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor =
        httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));

    /// <inheritdoc />
    public string? GetCurrentSessionKey()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var id = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("sub")?.Value
            ?? user.Identity.Name;

        return string.IsNullOrWhiteSpace(id) ? null : $"user:{id.Trim()}";
    }
}
