using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend. Every operation reads the server first and acts only when its state is
/// not already the wanted one, so a repeat is a success. Scaleway has no suspension the host can set: a suspended
/// server is powered off and carries the <see cref="ScalewayMark.Suspended"/> mark in the plugin store, and a start, a
/// reboot and a plan change are refused for it until the mark is cleared. The mark is set before the power off, so a
/// client cannot start a server between the two steps through the host. Anyone holding the project's own key can still
/// start it in the Scaleway console; the plugin cannot prevent that.
/// </summary>
internal sealed class ScalewayPowerOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the servers, which say whether one is suspended.
    /// </summary>
    private readonly IScalewayMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the servers.</param>
    public ScalewayPowerOperations(ILogger logger, IScalewayMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Powers a server on.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a running server, <c>AccessDenied</c> for a suspended one, otherwise the outcome of
    /// the power on.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown, or the server is changing state.
    /// </exception>
    public async Task<PanelActionResult> StartAsync(IScalewayApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return ScalewayServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (await _marks.IsSetAsync(server.Location.Id, ScalewayMark.Suspended, ct))
        {
            return ScalewayServerAccess.Suspended();
        }

        if (server.IsRunning)
        {
            return PanelActionResult.AlreadyDone();
        }

        ScalewayServerAccess.RequireSettled(server);
        var started = await api.PowerOnAsync(server.Location, ct);
        if (started.Failure is { } failure)
        {
            return ScalewayServerAccess.ActionFor(failure);
        }

        _logger.LogInformation("Scaleway server of service {ServiceId} powered on.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Powers a server off. A server that is stopped in place is off already.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c> for a server that is off, otherwise the outcome of the power off.</returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown, or the server is changing state.
    /// </exception>
    public async Task<PanelActionResult> StopAsync(IScalewayApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return ScalewayServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (server.IsPoweredOff)
        {
            return PanelActionResult.AlreadyDone();
        }

        ScalewayServerAccess.RequireSettled(server);
        var stopped = await api.PowerOffAsync(server.Location, ct);
        if (stopped.Failure is null)
        {
            _logger.LogInformation("Scaleway server of service {ServiceId} powered off.", service.ServiceId);
        }

        return ScalewayServerAccess.ActionFor(stopped, PanelActionResult.Done());
    }

    /// <summary>
    /// Restarts a server.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AccessDenied</c> for a suspended server, <c>Other</c> for a server that is off (it is started, not
    /// restarted), otherwise the outcome of the reboot.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown, or the server is changing state.
    /// </exception>
    public async Task<PanelActionResult> RebootAsync(IScalewayApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return ScalewayServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (await _marks.IsSetAsync(server.Location.Id, ScalewayMark.Suspended, ct))
        {
            return ScalewayServerAccess.Suspended();
        }

        ScalewayServerAccess.RequireSettled(server);
        if (server.IsPoweredOff)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var rebooted = await api.RebootAsync(server.Location, ct);
        if (rebooted.Failure is null)
        {
            _logger.LogInformation("Scaleway server of service {ServiceId} rebooted.", service.ServiceId);
        }

        return ScalewayServerAccess.ActionFor(rebooted, PanelActionResult.Done());
    }

    /// <summary>
    /// Suspends a server: marks it, then powers it off.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a server that is marked and off, otherwise <c>Succeeded</c> once both steps are in
    /// place.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown, or the server is changing state.
    /// </exception>
    public async Task<PanelActionResult> SuspendAsync(IScalewayApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return ScalewayServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        ScalewayServerAccess.RequireSettled(server);
        var changed = false;
        if (!await _marks.IsSetAsync(server.Location.Id, ScalewayMark.Suspended, ct))
        {
            await _marks.SetAsync(server.Location.Id, ScalewayMark.Suspended, true, ct);
            changed = true;
        }

        if (server.IsRunning)
        {
            var stopped = await api.PowerOffAsync(server.Location, ct);
            if (stopped.Failure is { } notStopped)
            {
                return ScalewayServerAccess.ActionFor(notStopped);
            }

            changed = true;
        }

        if (changed)
        {
            _logger.LogInformation("Scaleway server of service {ServiceId} suspended.", service.ServiceId);
        }

        return changed ? PanelActionResult.Done() : PanelActionResult.AlreadyDone();
    }

    /// <summary>
    /// Lifts a suspension by clearing the mark. The server stays off until the host starts it.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a server that is not marked, otherwise <c>Succeeded</c> once the mark is cleared.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> UnsuspendAsync(IScalewayApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return ScalewayServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (!await _marks.IsSetAsync(server.Location.Id, ScalewayMark.Suspended, ct))
        {
            return PanelActionResult.AlreadyDone();
        }

        await _marks.SetAsync(server.Location.Id, ScalewayMark.Suspended, false, ct);
        _logger.LogInformation("Scaleway server of service {ServiceId} unsuspended.", service.ServiceId);
        return PanelActionResult.Done();
    }
}
