using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Application;

/// <summary>
/// Terminate and rebuild against the fake Scaleway.
/// </summary>
public sealed class ScalewayLifecycleTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A terminate of a running server powers it off, deletes it and then deletes every volume it had, local and
    /// Block Storage alike, through the API each belongs to.
    /// </summary>
    [Fact]
    public async Task Terminate_RunningServer_DeletesTheServerAndEveryVolume()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        var block = Harness.Cloud.AttachVolume(server, "sbs_volume");

        var result = await Harness.Provider.TerminateServerAsync(Terminate(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Cloud.Servers);
        Assert.Empty(Harness.Cloud.Volumes);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Delete, "/block/v1/zones/fr-par-1/volumes/" + block));
        Assert.Null(await Harness.Store.GetAsync(ScalewayMarkKeys.ForVolumes(server.Id), CancellationToken.None));
    }

    /// <summary>
    /// A terminate of a server that is already gone is a success (AlreadyApplied), never NotFound.
    /// </summary>
    [Fact]
    public async Task Terminate_MissingServer_IsAlreadyApplied()
    {
        var context = new PanelTerminateContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(FakeScaleway.Zone + "/99999999-0000-4000-8000-000000000000"),
            "cancelled");

        var result = await Harness.Provider.TerminateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method == HttpMethod.Delete));
    }

    /// <summary>
    /// A terminate of a service that never got a reference is a success without any request.
    /// </summary>
    [Fact]
    public async Task Terminate_WithoutReference_IsAlreadyAppliedWithoutARequest()
    {
        var context = new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service(null), "cancelled");

        var result = await Harness.Provider.TerminateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A volume that cannot be deleted yet after the server is gone is thrown; the retry finds the server gone, deletes
    /// the recorded volume and answers AlreadyApplied, so no volume is left billing.
    /// </summary>
    [Fact]
    public async Task Terminate_VolumeDeletionFailsOnce_RetryDeletesTheRecordedVolume()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        var volume = server.Volumes[0].Id;
        var refusals = 1;
        Harness.Cloud.Override = request =>
            request.Method == HttpMethod.Delete && request.Path.EndsWith(volume, StringComparison.Ordinal)
                && refusals-- > 0
                ? FakeScaleway.Error(HttpStatusCode.InternalServerError, "internal_error")
                : null;

        await Assert.ThrowsAsync<ScalewayApiException>(
            () => Harness.Provider.TerminateServerAsync(Terminate(server), CancellationToken.None));
        Assert.Empty(Harness.Cloud.Servers);
        Assert.Contains(volume, Harness.Cloud.Volumes.Keys);

        var retry = await Harness.Provider.TerminateServerAsync(Terminate(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Empty(Harness.Cloud.Volumes);
    }

    /// <summary>
    /// A server with a volume type the plugin does not know how to delete is not deleted: the outcome is thrown so no
    /// volume is silently left behind.
    /// </summary>
    [Fact]
    public async Task Terminate_UnknownVolumeType_ThrowsAndDeletesNothing()
    {
        var server = Harness.Cloud.AddServer("web-0142", volumeType: "some_new_type");

        await Assert.ThrowsAsync<ScalewayApiException>(
            () => Harness.Provider.TerminateServerAsync(Terminate(server), CancellationToken.None));

        Assert.Single(Harness.Cloud.Servers);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method == HttpMethod.Delete));
    }

    /// <summary>
    /// A terminate clears the marks of the server.
    /// </summary>
    [Fact]
    public async Task Terminate_SuspendedServer_ClearsItsMarks()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");
        await Harness.MarkAsync(server, ScalewayMark.Suspended);

        await Harness.Provider.TerminateServerAsync(Terminate(server), CancellationToken.None);

        Assert.False(await Harness.IsMarkedAsync(server, ScalewayMark.Suspended));
    }

    /// <summary>
    /// The Instance API has no reinstall call, so a rebuild of a known server answers NotSupported and changes
    /// nothing.
    /// </summary>
    [Fact]
    public async Task Rebuild_KnownServer_IsNotSupported()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        var context = new VirtualServerRebuildContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(server)),
            FakeScaleway.UbuntuLocalImage,
            ProviderHarness.SamplePassword);

        var result = await Harness.Provider.RebuildServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.All(Harness.Cloud.Requests, request => Assert.Equal(HttpMethod.Get, request.Method));
    }

    /// <summary>
    /// A rebuild of a server the platform does not hold answers NotFound.
    /// </summary>
    [Fact]
    public async Task Rebuild_UnknownServer_IsNotFound()
    {
        var context = new VirtualServerRebuildContext(
            ProviderHarness.Server(),
            ProviderHarness.OnUnknown().Service,
            FakeScaleway.UbuntuLocalImage,
            ProviderHarness.SamplePassword);

        var result = await Harness.Provider.RebuildServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// Builds the terminate of a server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The context.</returns>
    private static PanelTerminateContext Terminate(FakeServer server)
    {
        return new PanelTerminateContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(server)),
            "cancelled");
    }
}
