using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Application;

/// <summary>
/// Usage, console, the plan and image catalogue, the listing and the connection test.
/// </summary>
public sealed class ScalewayReadTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// The usage reports the power state stamped with the clock; the Instance API has no resource figures.
    /// </summary>
    [Fact]
    public async Task Usage_RunningServer_ReportsThePowerStateOnly()
    {
        var server = Harness.Cloud.AddServer("web-0142");

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(VirtualServerPowerState.Running, result.Value!.State);
        Assert.Null(result.Value.CpuPercent);
        Assert.Null(result.Value.BandwidthUsedBytes);
        Assert.Equal(ProviderHarness.Now, result.Value.ReadAt);
    }

    /// <summary>
    /// A suspended server is reported as suspended.
    /// </summary>
    [Fact]
    public async Task Usage_SuspendedServer_ReportsSuspended()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");
        await Harness.MarkAsync(server, ScalewayMark.Suspended);

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(VirtualServerPowerState.Suspended, result.Value!.State);
    }

    /// <summary>
    /// The Instance API has no console session call: a known server answers NotSupported, an unknown one NotFound.
    /// </summary>
    [Fact]
    public async Task Console_IsNotSupported()
    {
        var server = Harness.Cloud.AddServer("web-0142");

        var provider = Harness.Provider;
        var known = await provider.CreateConsoleSessionAsync(ProviderHarness.On(server), CancellationToken.None);
        var unknown = await provider.CreateConsoleSessionAsync(ProviderHarness.OnUnknown(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, known.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
    }

    /// <summary>
    /// The plans are the types of the zone that are not at their end of service and not in shortage, with their
    /// processors, memory and local disk; a Block Storage type has no disk size of its own.
    /// </summary>
    [Fact]
    public async Task ListPlans_ListsTheOfferedTypesOfTheZone()
    {
        var result = await Harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[] { "AMP2-C1", "DEV1-M", "DEV1-S", "PLAY2-NANO" },
            result.Value!.Select(plan => plan.Name).Order(StringComparer.Ordinal).ToArray());
        var small = result.Value!.Single(plan => plan.Name == "DEV1-S");
        Assert.Equal(new VirtualServerPlan("DEV1-S", 2, 2L << 30, 20_000_000_000), small);
        Assert.Null(result.Value!.Single(plan => plan.Name == "PLAY2-NANO").DiskBytes);
        Assert.All(Harness.Cloud.Requests, request => Assert.Equal("100", request.Query["per_page"]));
    }

    /// <summary>
    /// The images are the available public images of the zone, named with their architecture and storage so two of
    /// the same name can be told apart.
    /// </summary>
    [Fact]
    public async Task ListImages_ListsTheAvailablePublicImages()
    {
        var result = await Harness.Provider.ListImagesAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(3, result.Value!.Count);
        Assert.DoesNotContain(result.Value!, image => image.Id == FakeScaleway.CreatingImage);
        Assert.Contains(
            result.Value!,
            image => image.Id == FakeScaleway.UbuntuLocalImage
                && image.Name == "Ubuntu 24.04 Noble Numbat (x86_64, l_ssd)");
        Assert.Equal("true", Harness.Cloud.Requests.Single().Query["public"]);
    }

    /// <summary>
    /// Without a zone setting the catalogue is refused before any request.
    /// </summary>
    [Fact]
    public async Task Catalogue_WithoutZone_IsRefusedBeforeAnyRequest()
    {
        var harness = new ProviderHarness(null);
        var context = new VirtualServerCatalogContext(ProviderHarness.Server());

        var plans = await harness.Provider.ListPlansAsync(context, CancellationToken.None);
        var images = await harness.Provider.ListImagesAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, plans.Reason);
        Assert.Equal(PanelRefusalReason.Other, images.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }

    /// <summary>
    /// The listing asks for the servers of the project and answers each with its reference, name, type and status.
    /// </summary>
    [Fact]
    public async Task ListServers_ListsTheServersOfTheProject()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");
        await Harness.MarkAsync(server, ScalewayMark.Suspended);

        var result = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), null),
            CancellationToken.None);

        var account = Assert.Single(result.Accounts);
        Assert.Equal(ProviderHarness.Reference(server), account.ProvisioningRef);
        Assert.Equal("web-0142", account.Domain);
        Assert.Equal(PanelAccountStatus.Suspended, account.Status);
        Assert.Equal("DEV1-S", account.PackageName);
        Assert.Null(result.NextCursor);
        Assert.Equal(FakeScaleway.ProjectId, Harness.Cloud.Requests.Single().Query["project"]);
    }

    /// <summary>
    /// A cursor the plugin never handed out is refused before any request.
    /// </summary>
    /// <param name="cursor">The cursor.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("02")]
    [InlineData("abc")]
    [InlineData("999")]
    public async Task ListServers_ForeignCursor_IsRefused(string cursor)
    {
        var result = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), cursor),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// The connection test needs the zone setting; without it the plugin is not configured.
    /// </summary>
    [Fact]
    public async Task TestConnection_WithoutZone_IsNotConfigured()
    {
        var harness = new ProviderHarness(null);

        var result = await harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
    }
}
