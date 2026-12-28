using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Surfacekraft.IntelligentUi.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class IntelligentUiHostFunctionSecurityTests
{
    private static JsonObject Args(string id) => new() { ["id"] = id };

    [Fact]
    public void ConfirmationTokens_AreBoundToTheIssuingSession()
    {
        var registry = new IntelligentUiHostFunctionRegistry();
        var token = registry.IssueConfirmationToken("deleteRecord", Args("1"), sessionKey: "user:alice");

        registry.TryConsumeConfirmationToken(token, "deleteRecord", Args("1"), "user:bob", out var code, out _)
            .Should().BeFalse();
        code.Should().Be("session_mismatch");

        // A foreign attempt must not burn alice's token.
        registry.TryConsumeConfirmationToken(token, "deleteRecord", Args("1"), "user:alice", out _, out _)
            .Should().BeTrue();
    }

    [Fact]
    public void PendingChallenges_AreCapped_AndOldestAreEvicted()
    {
        var registry = new IntelligentUiHostFunctionRegistry(new IntelligentUiHostFunctionPolicy { MaxPendingChallenges = 2 });
        var first = registry.IssueConfirmationToken("f", Args("1"));
        var second = registry.IssueConfirmationToken("f", Args("1"));
        var third = registry.IssueConfirmationToken("f", Args("1"));

        registry.TryConsumeConfirmationToken(first, "f", Args("1"), null, out var code, out _).Should().BeFalse();
        code.Should().Be("token_invalid");
        registry.TryConsumeConfirmationToken(second, "f", Args("1"), null, out _, out _).Should().BeTrue();
        registry.TryConsumeConfirmationToken(third, "f", Args("1"), null, out _, out _).Should().BeTrue();
    }

    [Fact]
    public async Task Invoke_RejectsAnonymousWhenSessionRequired()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddIntelligentUiHostFunctions(registry =>
        {
            registry.Policy.RequireSession = true;
            registry.Register(new IntelligentUiHostFunction("ping", "Ping.", (_, _) => Task.FromResult<JsonNode?>(null)));
        });
        await using var app = builder.Build();
        app.MapIntelligentUiSandboxEndpoints();
        await app.StartAsync(ct);

        var response = await app.GetTestClient().PostAsync(
            "/api/intelligent-ui/invoke",
            new StringContent("""{"functionName":"ping","arguments":{}}""", Encoding.UTF8, "application/json"),
            ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Invoke_DoesNotLeakExceptionMessages()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddIntelligentUiHostFunctions(registry =>
            registry.Register(new IntelligentUiHostFunction(
                "explode",
                "Throws.",
                (_, _) => throw new InvalidOperationException(@"db password at C:\secret"))));
        await using var app = builder.Build();
        app.MapIntelligentUiSandboxEndpoints();
        await app.StartAsync(ct);

        var response = await app.GetTestClient().PostAsync(
            "/api/intelligent-ui/invoke",
            new StringContent("""{"functionName":"explode","arguments":{}}""", Encoding.UTF8, "application/json"),
            ct);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync(ct)).Should().NotContain("secret").And.Contain("The host function failed.");
    }
}
