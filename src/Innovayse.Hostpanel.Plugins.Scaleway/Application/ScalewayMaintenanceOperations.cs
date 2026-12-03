using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Application;

/// <summary>
/// The plan change, which Scaleway allows only on a stopped server, and the root password reset, which Scaleway does
/// not offer. A plan change sets the <see cref="ScalewayMark.WasRunning"/> mark before a running server goes off and
/// brings it back to the running state at the end, on a retry that finds the mark and after a refusal that left the
/// server as it was, so an interrupted change never leaves a client's server off for good.
/// </summary>
internal sealed class ScalewayMaintenanceOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the servers: suspended, and running before a power off.
    /// </summary>
    private readonly IScalewayMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the servers.</param>
    public ScalewayMaintenanceOperations(ILogger logger, IScalewayMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Moves a server to another server type. The type must be one the platform lists as compatible with the server
    /// (same architecture and operating system family, enough local storage); any other is refused before the server
    /// is touched.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="context">The server and the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a server already on the plan that needs no restore, <c>AccessDenied</c> for a
    /// suspended server, <c>PackageUnknown</c> for a type the server cannot be moved to, otherwise the outcome of the
    /// move.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown, or the server is changing state.
    /// </exception>
    public async Task<PanelActionResult> ChangePlanAsync(
        IScalewayApi api,
        PanelChangePackageContext context,
        CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return ScalewayServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        var location = server.Location;
        if (await _marks.IsSetAsync(location.Id, ScalewayMark.Suspended, ct))
        {
            return ScalewayServerAccess.Suspended();
        }

        var target = context.Package.Name;
        var onPlan = server.CommercialType == target;
        var awaitingPowerOn = await _marks.IsSetAsync(location.Id, ScalewayMark.WasRunning, ct);
        ScalewayServerAccess.RequireSettled(server);
        if (onPlan && !awaitingPowerOn)
        {
            return PanelActionResult.AlreadyDone();
        }

        if (!onPlan)
        {
            var compatible = await api.ListCompatibleTypesAsync(location, ct);
            if (compatible.Failure is { } compatibleFailure)
            {
                return ScalewayServerAccess.ActionFor(compatibleFailure);
            }

            if (!compatible.Value.Contains(target, StringComparer.Ordinal))
            {
                return await RestoreThenAsync(
                    api,
                    location,
                    PanelActionResult.Refused(PanelRefusalReason.PackageUnknown),
                    ct);
            }

            if (server.IsRunning)
            {
                await ScalewayRunningMark.SetAsync(_marks, location.Id, ct);
                var stopped = await api.PowerOffAsync(location, ct);
                if (stopped.Failure is { } notStopped)
                {
                    return await RestoreThenAsync(api, location, ScalewayServerAccess.ActionFor(notStopped), ct);
                }
            }

            var moved = await api.ChangeTypeAsync(location, target, ct);
            if (moved.Failure is { } notMoved)
            {
                return await RestoreThenAsync(api, location, ScalewayServerAccess.ActionFor(notMoved), ct);
            }
        }

        if (await ScalewayRunningMark.RestoreAsync(api, _marks, location, ct) is { } notRestored)
        {
            return ScalewayServerAccess.ActionFor(notRestored);
        }

        _logger.LogInformation(
            "Scaleway server of service {ServiceId} moved to another plan.",
            context.Service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Answers a root password reset. Scaleway has no call that sets or resets the root password of a Linux server, so
    /// a server the project holds is answered <c>NotSupported</c>.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for a server the project does not hold, otherwise <c>NotSupported</c>.</returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        IScalewayApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, service, ct);
        return loaded.Failure is { } missing
            ? ScalewayServerAccess.ValueFor<VirtualServerRootPassword>(missing)
            : ValueResult<VirtualServerRootPassword, PanelRefusalReason>.NotSupported();
    }

    /// <summary>
    /// Brings a server that an earlier step powered off back to the running state, then gives the answer.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="location">The zone and the id of the server.</param>
    /// <param name="answer">The answer of the operation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><paramref name="answer"/>, or the failure of the restore when it was refused.</returns>
    private async Task<PanelActionResult> RestoreThenAsync(
        IScalewayApi api,
        ScalewayServerRef location,
        PanelActionResult answer,
        CancellationToken ct)
    {
        var notRestored = await ScalewayRunningMark.RestoreAsync(api, _marks, location, ct);
        return notRestored is { } failure ? ScalewayServerAccess.ActionFor(failure) : answer;
    }
}
