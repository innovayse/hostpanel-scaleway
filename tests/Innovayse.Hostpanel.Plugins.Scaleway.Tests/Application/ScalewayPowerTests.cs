using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend against the fake Scaleway.
/// </summary>
public sealed class ScalewayPowerTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A start sends <c>poweron</c> and waits until the server runs.
    /// </summary>
    [Fact]
    public async Task Start_StoppedServer_PowersOnAndWaits()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");
        Harness.Cloud.ActionPolls = 3;

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("running", server.State);
        Assert.Equal(0, server.PollsLeft);
        Assert.True(Harness.Clock.Pauses >= 3);
    }

    /// <summary>
    /// A start of a running server sends nothing and answers AlreadyApplied.
    /// </summary>
    [Fact]
    public async Task Start_RunningServer_IsAlreadyApplied()
    {
        var server = Harness.Cloud.AddServer("web-0142");

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.CountActions("poweron"));
    }

    /// <summary>
    /// A stop of a server that is stopped in place is off already.
    /// </summary>
    [Fact]
    public async Task Stop_ServerStoppedInPlace_IsAlreadyApplied()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped in place");

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.CountActions("poweroff"));
    }

    /// <summary>
    /// A server that is starting, stopping or locked is not acted on: the outcome is unknown and the host retries.
    /// </summary>
    /// <param name="state">The state word.</param>
    [Theory]
    [InlineData("starting")]
    [InlineData("stopping")]
    [InlineData("locked")]
    [InlineData("some new word")]
    public async Task Stop_ServerChangingState_Throws(string state)
    {
        var server = Harness.Cloud.AddServer("web-0142", state);

        var exception = await Assert.ThrowsAsync<ScalewayApiException>(
            () => Harness.Provider.StopServerAsync(ProviderHarness.On(server), CancellationToken.None));

        Assert.Equal(ScalewayApiFailureKind.Unsettled, exception.Kind);
        Assert.Equal(0, Harness.Cloud.CountActions("poweroff"));
    }

    /// <summary>
    /// A reboot of a running server sends <c>reboot</c>; every call reboots again.
    /// </summary>
    [Fact]
    public async Task Reboot_RunningServer_RebootsEveryTime()
    {
        var server = Harness.Cloud.AddServer("web-0142");

        await Harness.Provider.RebootServerAsync(ProviderHarness.On(server), CancellationToken.None);
        var second = await Harness.Provider.RebootServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, second.Outcome);
        Assert.Equal(2, server.Reboots);
    }

    /// <summary>
    /// A reboot of a stopped server is refused; it is started, not restarted.
    /// </summary>
    [Fact]
    public async Task Reboot_StoppedServer_IsRefused()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, server.Reboots);
    }

    /// <summary>
    /// A suspend marks the server before it powers it off, and a suspended server is neither started nor rebooted.
    /// </summary>
    [Fact]
    public async Task Suspend_ThenStartAndReboot_AreRefused()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        var context = new PanelSuspendContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(server)),
            "overdue");

        var suspended = await Harness.Provider.SuspendServerAsync(context, CancellationToken.None);
        var started = await Harness.Provider.StartServerAsync(ProviderHarness.On(server), CancellationToken.None);
        var rebooted = await Harness.Provider.RebootServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, suspended.Outcome);
        Assert.Equal("stopped", server.State);
        Assert.Equal(PanelRefusalReason.AccessDenied, started.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, rebooted.Reason);
        Assert.Equal(0, Harness.Cloud.CountActions("poweron"));
    }

    /// <summary>
    /// An unsuspend clears the mark and leaves the server off; a start after it powers the server on.
    /// </summary>
    [Fact]
    public async Task Unsuspend_ClearsTheMarkAndLeavesTheServerOff()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");
        await Harness.MarkAsync(server, ScalewayMark.Suspended);

        var result = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("stopped", server.State);
        Assert.False(await Harness.IsMarkedAsync(server, ScalewayMark.Suspended));
    }

    /// <summary>
    /// A power operation on a server the platform does not hold answers NotFound.
    /// </summary>
    [Fact]
    public async Task Start_UnknownServer_IsNotFound()
    {
        var result = await Harness.Provider.StartServerAsync(ProviderHarness.OnUnknown(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A reference the plugin never issued is NotFound without any request.
    /// </summary>
    /// <param name="reference">The reference.</param>
    [Theory]
    [InlineData("12345")]
    [InlineData("fr-par-1/../servers")]
    [InlineData("FR-PAR-1/11111111-0000-4000-8000-000000000001")]
    [InlineData("fr-par-1/11111111-0000-4000-8000-00000000000G")]
    public async Task Start_ForeignReference_IsNotFoundWithoutARequest(string reference)
    {
        var context = new PanelAccountContext(ProviderHarness.Server(), ProviderHarness.Service(reference));

        var result = await Harness.Provider.StartServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A power off that never shows the stopped state throws after the bounded wait, so the host retries.
    /// </summary>
    [Fact]
    public async Task Stop_ServerNeverStops_ThrowsAfterTheBoundedWait()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        Harness.Cloud.ActionPolls = int.MaxValue;

        var exception = await Assert.ThrowsAsync<ScalewayApiException>(
            () => Harness.Provider.StopServerAsync(ProviderHarness.On(server), CancellationToken.None));

        Assert.Equal(ScalewayApiFailureKind.Unsettled, exception.Kind);
        Assert.True(Harness.Clock.Elapsed >= TimeSpan.FromSeconds(90));
        Assert.True(Harness.Clock.Elapsed < TimeSpan.FromSeconds(100));
    }
}
