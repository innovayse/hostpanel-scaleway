using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Application;

/// <summary>
/// What the provider answers when the platform refuses, fails or cannot be reached, and that no secret leaks on the
/// way.
/// </summary>
public sealed class ScalewayFailureTests
{
    /// <summary>
    /// Caller text a platform message could echo; it must never come back.
    /// </summary>
    private const string EchoedText = "echoed-caller-text-7731";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A rate limit, a server error, an unknown client error and an error body that is not Scaleway's leave the outcome
    /// unknown: the operation throws with the matching kind, so the host retries and the service stays pending.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="type">The error type of the body, or <see langword="null"/> for a body that is not JSON.</param>
    /// <param name="kind">The kind expected.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "too_many_requests", ScalewayApiFailureKind.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, "internal_error", ScalewayApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadRequest, "invalid_arguments", ScalewayApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.Conflict, "transient_state", ScalewayApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.NotFound, null, ScalewayApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.Forbidden, null, ScalewayApiFailureKind.Unexpected)]
    public async Task Start_TransientOrUnknownAnswer_ThrowsWithItsKind(
        HttpStatusCode status,
        string? type,
        ScalewayApiFailureKind kind)
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");
        Harness.Cloud.Override = request => request.Path.EndsWith("/action", StringComparison.Ordinal)
            ? type is null
                ? new HttpResponseMessage(status) { Content = new StringContent("<html>proxy</html>") }
                : FakeScaleway.Error(status, type, EchoedText)
            : null;

        var exception = await Assert.ThrowsAsync<ScalewayApiException>(
            () => Harness.Provider.StartServerAsync(ProviderHarness.On(server), CancellationToken.None));

        Assert.Equal(kind, exception.Kind);
        Assert.DoesNotContain(EchoedText, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refused secret key is a refusal with AccessDenied on every operation, never an exception.
    /// </summary>
    [Fact]
    public async Task Operations_RefusedKey_AreRefusedWithAccessDenied()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        Harness.Cloud.AcceptedKey = "99999999-9999-4999-8999-999999999999";

        var start = await Harness.Provider.StartServerAsync(ProviderHarness.On(server), CancellationToken.None);
        var create = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);
        var plans = await Harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);
        var terminate = await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, start.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, create.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, plans.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, terminate.Reason);
        Assert.Single(Harness.Cloud.Servers);
    }

    /// <summary>
    /// A server record that cannot be called (no key, no or a malformed project id, no SSL, another host or port) is
    /// refused with AccessDenied and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Operations_ServerThatCannotBeCalled_AreRefusedWithoutARequest()
    {
        var records = new[]
        {
            ProviderHarness.Server(key: null),
            ProviderHarness.Server(key: "with space"),
            ProviderHarness.Server(project: null),
            ProviderHarness.Server(project: "my-project"),
            ProviderHarness.Server(useSsl: false),
            ProviderHarness.Server() with { Hostname = "api.example.test" },
            ProviderHarness.Server() with { Port = 8443 },
        };

        foreach (var record in records)
        {
            var context = new PanelAccountContext(record, ProviderHarness.OnUnknown().Service);
            var result = await Harness.Provider.StartServerAsync(context, CancellationToken.None);

            Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        }

        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A cancelled call throws the cancellation.
    /// </summary>
    [Fact]
    public async Task Start_Cancelled_PropagatesTheCancellation()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Harness.Provider.StartServerAsync(ProviderHarness.On(server), cancellation.Token));
    }

    /// <summary>
    /// The secret key travels only in the <c>X-Auth-Token</c> header to the API's own host over HTTPS: never in an
    /// address, a body, an <c>Authorization</c> header or a log line.
    /// </summary>
    [Fact]
    public async Task Operations_SendTheKeyInTheAuthHeaderOnly()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(name: "web-0143"), CancellationToken.None);
        await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, "cancelled"),
            CancellationToken.None);

        Assert.NotEmpty(Harness.Cloud.Requests);
        Assert.All(Harness.Cloud.Requests, request =>
        {
            Assert.Equal("https", request.Scheme);
            Assert.Equal("api.scaleway.com", request.Host);
            Assert.Equal(443, request.Port);
            Assert.Equal(FakeScaleway.SecretKey, request.AuthToken);
            Assert.False(request.HasAuthorization);
            Assert.DoesNotContain(FakeScaleway.SecretKey, request.RawQuery, StringComparison.Ordinal);
            Assert.DoesNotContain(FakeScaleway.SecretKey, request.Body, StringComparison.Ordinal);
        });
        Assert.All(
            Harness.Log.Lines,
            line => Assert.DoesNotContain(FakeScaleway.SecretKey, line, StringComparison.Ordinal));
    }

    /// <summary>
    /// The records that carry secrets print them masked.
    /// </summary>
    [Fact]
    public void Contexts_PrintWithoutSecrets()
    {
        var text = ProviderHarness.Create().ToString() + ProviderHarness.Server();

        Assert.DoesNotContain(FakeScaleway.SecretKey, text, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.SamplePassword, text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refusal is logged once with the call and the HTTP status, and nothing of the platform's message.
    /// </summary>
    [Fact]
    public async Task Refusal_LogsTheCallAndTheStatusOnly()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeScaleway.Error(HttpStatusCode.Forbidden, "quotas_exceeded", EchoedText)
            : null;

        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Lines, line => line.Contains("refused", StringComparison.Ordinal));
        Assert.Contains("create server", line, StringComparison.Ordinal);
        Assert.Contains("403", line, StringComparison.Ordinal);
        Assert.All(Harness.Log.Lines, entry => Assert.DoesNotContain(EchoedText, entry, StringComparison.Ordinal));
    }
}
