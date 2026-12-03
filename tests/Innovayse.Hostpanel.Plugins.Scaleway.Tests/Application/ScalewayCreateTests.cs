using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Application;

/// <summary>
/// Creating a server: what is sent, what comes back, the refusals before and from the platform, and the retry that
/// must never create a second paid server.
/// </summary>
public sealed class ScalewayCreateTests
{
    /// <summary>
    /// The path of the servers of the zone.
    /// </summary>
    private const string ServersPath = "/instance/v1/zones/fr-par-1/servers";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A create sends the name, the type, the image, the project and the service tag, powers the new server on and
    /// answers its zone and id with the IPv4 address it got once running.
    /// </summary>
    [Fact]
    public async Task Create_NewServer_CreatesPowersOnAndAnswersTheAddress()
    {
        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var server = Assert.Single(Harness.Cloud.Servers.Values);
        Assert.Equal("running", server.State);
        Assert.Equal(ProviderHarness.Reference(server), result.Value!.ProvisioningRef);
        Assert.Equal(server.Ipv4WhenRunning, result.Value.IpAddress);
        Assert.Null(result.Value.GeneratedPassword);
        Assert.True(result.Value.SshKeyOnly);
        var create = Harness.Cloud.Requests.Single(request =>
            request.Method == HttpMethod.Post && request.Path == ServersPath);
        using var body = JsonDocument.Parse(create.Body);
        Assert.Equal("web-0142", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("DEV1-S", body.RootElement.GetProperty("commercial_type").GetString());
        Assert.Equal(FakeScaleway.UbuntuLocalImage, body.RootElement.GetProperty("image").GetString());
        Assert.Equal(FakeScaleway.ProjectId, body.RootElement.GetProperty("project").GetString());
        Assert.True(body.RootElement.GetProperty("dynamic_ip_required").GetBoolean());
        Assert.Contains("hostpanel-service-42", server.Tags);
    }

    /// <summary>
    /// The root password the host asked for is never sent, because Scaleway has no field for it, and never logged.
    /// </summary>
    [Fact]
    public async Task Create_NeverSendsOrLogsTheRootPassword()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.All(
            Harness.Cloud.Requests,
            request => Assert.DoesNotContain(ProviderHarness.SamplePassword, request.Body, StringComparison.Ordinal));
        Assert.All(
            Harness.Log.Lines,
            line => Assert.DoesNotContain(ProviderHarness.SamplePassword, line, StringComparison.Ordinal));
    }

    /// <summary>
    /// An SSH key is sent as the documented <c>AUTHORIZED_KEY</c> tag, with its spaces as underscores and without
    /// its comment.
    /// </summary>
    [Fact]
    public async Task Create_WithSshKey_TagsTheKeyWithoutItsComment()
    {
        await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(sshKey: ProviderHarness.SampleKey),
            CancellationToken.None);

        var server = Assert.Single(Harness.Cloud.Servers.Values);
        var tag = Assert.Single(server.Tags, tag => tag.StartsWith("AUTHORIZED_KEY=", StringComparison.Ordinal));
        Assert.StartsWith("AUTHORIZED_KEY=ssh-ed25519_AAAAC3", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("example.test", tag, StringComparison.Ordinal);
    }

    /// <summary>
    /// A retry after a lost answer finds the server by its name and service tag and creates no second one.
    /// </summary>
    [Fact]
    public async Task Create_RetryAfterLostAnswer_DoesNotCreateTwice()
    {
        var first = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var retry = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(first.Value!.ProvisioningRef, retry.Value!.ProvisioningRef);
        Assert.True(retry.Value.SshKeyOnly);
        Assert.Single(Harness.Cloud.Servers);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, ServersPath));
    }

    /// <summary>
    /// The SDK's check that a create with an SSH key reports the server as reachable by that key only passes.
    /// </summary>
    [Fact]
    public async Task Create_SdkContract_ReportsSshKeyOnly()
    {
        await VirtualServerContract.AssertSshKeyOnlyIsReportedAsync(Harness.Provider, ProviderHarness.Create());
    }

    /// <summary>
    /// A retry after the first attempt created the server but stopped before it was powered on finishes the job: it
    /// powers the same server on and creates none.
    /// </summary>
    [Fact]
    public async Task Create_RetryAfterCreateButBeforePowerOn_PowersTheSameServerOn()
    {
        var earlier = Harness.Cloud.AddServer("web-0142", "stopped");

        var retry = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(ProviderHarness.Reference(earlier), retry.Value!.ProvisioningRef);
        Assert.Equal("running", earlier.State);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, ServersPath));
    }

    /// <summary>
    /// A server of another service under the same name, and one that only starts with the name, are not taken for
    /// the earlier attempt: the exact name of a stranger makes the name unusable, the prefix match is ignored.
    /// </summary>
    [Fact]
    public async Task Create_NameHeldByAStranger_IsRefusedAndCreatesNothing()
    {
        Harness.Cloud.AddServer("web-0142", serviceId: 7);
        Harness.Cloud.AddServer("web-01420", serviceId: 42);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, ServersPath));
    }

    /// <summary>
    /// The documented quota answer (HTTP 403, <c>quotas_exceeded</c>) is a final refusal with LimitReached, and the
    /// platform's message is not repeated.
    /// </summary>
    [Fact]
    public async Task Create_QuotaExceeded_IsRefusedWithLimitReached()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == ServersPath
            ? FakeScaleway.QuotaExceeded()
            : null;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
        Assert.Empty(Harness.Cloud.Servers);
        Assert.All(Harness.Log.Lines, line => Assert.DoesNotContain("Quota", line, StringComparison.Ordinal));
    }

    /// <summary>
    /// A zone without capacity for the type (<c>out_of_stock</c>) is a final refusal with LimitReached.
    /// </summary>
    [Fact]
    public async Task Create_OutOfStock_IsRefusedWithLimitReached()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == ServersPath
            ? FakeScaleway.Error(HttpStatusCode.Conflict, "out_of_stock")
            : null;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
    }

    /// <summary>
    /// A server that was created but cannot be powered on (<c>out_of_stock</c>) is deleted again before the refusal,
    /// because the host keeps no reference to it and Scaleway bills a stopped server.
    /// </summary>
    [Fact]
    public async Task Create_PowerOnRefused_DeletesTheNewServerAndRefuses()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post
            && request.Path.EndsWith("/action", StringComparison.Ordinal)
            && request.Body.Contains("poweron", StringComparison.Ordinal)
                ? FakeScaleway.Error(HttpStatusCode.Conflict, "out_of_stock")
                : null;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
        Assert.Empty(Harness.Cloud.Servers);
        Assert.Empty(Harness.Cloud.Volumes);
    }

    /// <summary>
    /// A platform that cannot be reached leaves the outcome unknown: the create throws, so the host keeps the service
    /// pending and retries, and never reports it active.
    /// </summary>
    [Fact]
    public async Task Create_PlatformUnreachable_ThrowsSoTheServiceStaysPending()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == ServersPath
            ? throw new HttpRequestException("connection refused by api.scaleway.com:443")
            : null;

        var exception = await Assert.ThrowsAsync<ScalewayApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.DoesNotContain("api.scaleway.com", exception.Message, StringComparison.Ordinal);
        Assert.Null(exception.InnerException);
    }

    /// <summary>
    /// A type the zone does not offer, one at its end of service and one in shortage are refused with PackageUnknown
    /// before anything is created.
    /// </summary>
    /// <param name="plan">The server type.</param>
    [Theory]
    [InlineData("NOPE-1")]
    [InlineData("GP1-XS")]
    [InlineData("POP2-2C-8G")]
    public async Task Create_PlanNotOffered_IsRefusedWithPackageUnknown(string plan)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(plan: plan),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, ServersPath));
    }

    /// <summary>
    /// An image that is not a UUID, one the zone does not hold, one that is not available and one for another
    /// architecture than the type are refused with ImageUnknown before anything is created.
    /// </summary>
    /// <param name="image">The image id.</param>
    [Theory]
    [InlineData("ubuntu_noble")]
    [InlineData("aaaaaaaa-0000-4000-8000-0000000000ff")]
    [InlineData(FakeScaleway.CreatingImage)]
    [InlineData(FakeScaleway.UbuntuArmImage)]
    public async Task Create_ImageNotUsable_IsRefusedWithImageUnknown(string image)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(image: image),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, ServersPath));
    }

    /// <summary>
    /// A name that is not a host name is refused with NameInvalid before any request.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("Web")]
    [InlineData("web_01")]
    [InlineData("web--01")]
    [InlineData("-web")]
    public async Task Create_InvalidName_IsRefusedBeforeAnyRequest(string name)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(name: name),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A missing key, a blank one and a text that is not one OpenSSH public key are refused before any request, because
    /// the server could not be logged in to.
    /// </summary>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("not a key")]
    public async Task Create_MissingOrMalformedSshKey_IsRefusedBeforeAnyRequest(string? key)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(sshKey: key),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// Without a valid zone setting nothing is sent.
    /// </summary>
    /// <param name="zone">The zone setting, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("paris")]
    [InlineData("fr-par-1/../x")]
    public async Task Create_WithoutAValidZone_IsRefusedBeforeAnyRequest(string? zone)
    {
        var harness = new ProviderHarness(zone);

        var result = await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }
}
