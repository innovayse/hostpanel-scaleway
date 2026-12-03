using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Application;

/// <summary>
/// The plan change, which Scaleway allows only on a stopped server, and the root password reset, which it does not
/// offer.
/// </summary>
public sealed class ScalewayMaintenanceTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A stopped server is moved without being started.
    /// </summary>
    [Fact]
    public async Task ChangePlan_StoppedServer_MovesAndStaysOff()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");

        var result = await Harness.Provider.ChangePlanAsync(Move(server, "DEV1-M"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("DEV1-M", server.CommercialType);
        Assert.Equal("stopped", server.State);
        Assert.Equal(0, Harness.Cloud.CountActions("poweron"));
    }

    /// <summary>
    /// A type the platform does not list as compatible (another architecture, or one at its end of service) is
    /// refused with PackageUnknown before the server is touched.
    /// </summary>
    /// <param name="plan">The server type.</param>
    [Theory]
    [InlineData("AMP2-C1")]
    [InlineData("GP1-XS")]
    [InlineData("NOPE-1")]
    public async Task ChangePlan_IncompatibleType_IsRefusedAndLeavesTheServerRunning(string plan)
    {
        var server = Harness.Cloud.AddServer("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(Move(server, plan), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal("running", server.State);
        Assert.Equal(0, Harness.Cloud.CountActions("poweroff"));
    }

    /// <summary>
    /// A move that fails after the server went off leaves the was running mark; the retry finds it, finishes the move
    /// and powers the server on again, so an interrupted change never leaves the client's server off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_InterruptedAfterPowerOff_RetryMovesAndRestartsTheServer()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        var failures = 1;
        Harness.Cloud.Override = request => request.Method == HttpMethod.Patch && failures-- > 0
            ? FakeScaleway.Error(HttpStatusCode.ServiceUnavailable, "service_unavailable")
            : null;

        await Assert.ThrowsAsync<ScalewayApiException>(
            () => Harness.Provider.ChangePlanAsync(Move(server, "DEV1-M"), CancellationToken.None));
        Assert.Equal("stopped", server.State);
        Assert.True(await Harness.IsMarkedAsync(server, ScalewayMark.WasRunning));

        var retry = await Harness.Provider.ChangePlanAsync(Move(server, "DEV1-M"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("DEV1-M", server.CommercialType);
        Assert.Equal("running", server.State);
        Assert.False(await Harness.IsMarkedAsync(server, ScalewayMark.WasRunning));
    }

    /// <summary>
    /// A suspended server is not moved.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SuspendedServer_IsRefusedWithAccessDenied()
    {
        var server = Harness.Cloud.AddServer("web-0142", "stopped");
        await Harness.MarkAsync(server, ScalewayMark.Suspended);

        var result = await Harness.Provider.ChangePlanAsync(Move(server, "DEV1-M"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal("DEV1-S", server.CommercialType);
    }

    /// <summary>
    /// Scaleway has no root password call, so a reset of a known server answers NotSupported and changes nothing.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_KnownServer_IsNotSupported()
    {
        var server = Harness.Cloud.AddServer("web-0142");
        var context = new PanelChangePasswordContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(server)),
            ProviderHarness.SamplePassword);

        var result = await Harness.Provider.ResetRootPasswordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.All(Harness.Cloud.Requests, request => Assert.Equal(HttpMethod.Get, request.Method));
        Assert.All(
            Harness.Cloud.Requests,
            request => Assert.DoesNotContain(
                ProviderHarness.SamplePassword,
                request.RawQuery,
                StringComparison.Ordinal));
    }

    /// <summary>
    /// Builds a plan change.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="plan">The new server type.</param>
    /// <returns>The context.</returns>
    private static PanelChangePackageContext Move(FakeServer server, string plan)
    {
        return new PanelChangePackageContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(server)),
            new PanelPackage(plan));
    }
}
