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
/// Create, terminate and rebuild. A create is keyed on the name and on the <c>hostpanel-service-&lt;id&gt;</c> tag:
/// Scaleway does not keep names unique, so a server that holds the name and carries the tag of the same service is the
/// earlier attempt and is answered <c>AlreadyApplied</c>; a server that holds the name without that tag makes the name
/// unusable and the create is refused. A terminate deletes the server and then every volume it had, because Scaleway
/// deletes neither with the other and bills a volume until it is gone.
/// </summary>
internal sealed class ScalewayLifecycleOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the servers and the volumes a terminate still has to delete.
    /// </summary>
    private readonly IScalewayMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the servers.</param>
    public ScalewayLifecycleOperations(ILogger logger, IScalewayMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Creates a server and powers it on, or finds the one an earlier attempt created and finishes it.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="context">What to create.</param>
    /// <param name="zone">The zone from the plugin settings, or <see langword="null"/> when there is none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The server, or a refusal. Scaleway sets no root password on a Linux server and generates none either: access is
    /// by the SSH keys of the project and the key the host sent, which a create therefore requires (<c>Other</c> when it
    /// is missing or malformed). The answer is marked <c>SshKeyOnly</c> and carries no generated password.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown, the new server did not come up in time, or the
    /// server of an earlier attempt is still changing state.
    /// </exception>
    public async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateAsync(
        IScalewayApi api,
        VirtualServerCreateContext context,
        string? zone,
        CancellationToken ct)
    {
        if (!ScalewayNames.IsValid(context.Name))
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        if (string.IsNullOrWhiteSpace(context.Plan.Name))
        {
            return Refused(PanelRefusalReason.PackageUnknown);
        }

        if (!ScalewayIds.IsValid(context.ImageId))
        {
            return Refused(PanelRefusalReason.ImageUnknown);
        }

        // Scaleway sets no root password on a Linux server, so the SSH key is the only way into the new server: a create
        // without a usable one would sell a server nobody can log in to.
        if (string.IsNullOrWhiteSpace(context.SshPublicKey)
            || ScalewayTags.ForAuthorizedKey(context.SshPublicKey) is not { } keyTag)
        {
            return Refused(PanelRefusalReason.Other);
        }

        if (zone is null || !ScalewayZones.IsValid(zone))
        {
            return Refused(PanelRefusalReason.Other);
        }

        var existing = await api.FindServersByNameAsync(zone, context.Name, ct);
        if (existing.Failure is { } lookup)
        {
            return Refused(ScalewayErrors.ToRefusal(lookup));
        }

        if (existing.Value.Count > 0)
        {
            return await EarlierAttemptAsync(api, existing.Value, context.Service.ServiceId, ct);
        }

        if (await CheckCatalogueAsync(api, zone, context.Plan.Name, context.ImageId, ct) is { } refusal)
        {
            return Refused(refusal);
        }

        var created = await api.CreateServerAsync(
            new ScalewayNewServer(
                zone,
                context.Name,
                context.Plan.Name,
                context.ImageId,
                context.Service.ServiceId,
                keyTag),
            ct);
        if (created.Failure is { } failure)
        {
            return Refused(ScalewayErrors.ToRefusal(failure));
        }

        var started = await api.PowerOnAsync(created.Value.Location, ct);
        if (started.Failure is { } notStarted)
        {
            return await RefusedAfterCreateAsync(api, created.Value.Location, context.Service.ServiceId, notStarted, ct);
        }

        _logger.LogInformation("Scaleway server created for service {ServiceId}.", context.Service.ServiceId);
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(Described(started.Value));
    }

    /// <summary>
    /// Deletes a server for good, with its volumes. A running server is powered off first, because the platform
    /// deletes only a stopped server. The volumes are recorded in the plugin store before the server is deleted, so a
    /// retry after the server is gone still deletes them.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the server was deleted now, <c>AlreadyApplied</c> when the platform holds no such server
    /// (or the host never got a reference), <c>Refused</c> when the platform refused and the server is still there.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown, the server is changing state, a volume of a
    /// type the plugin cannot delete is attached, or a volume could not be deleted yet; the host retries.
    /// </exception>
    public async Task<PanelActionResult> TerminateAsync(IScalewayApi api, PanelService service, CancellationToken ct)
    {
        if (!ScalewayReferences.TryParse(service.ProvisioningRef, out var location))
        {
            return PanelActionResult.AlreadyDone();
        }

        return await DeleteServerWithVolumesAsync(api, location, service.ServiceId, ct);
    }

    /// <summary>
    /// Deletes the server at a location with its volumes; the body of a terminate, shared with the rollback of a create.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="location">The zone and the id of the server.</param>
    /// <param name="serviceId">The host's id of the service, for the log.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer of a terminate.</returns>
    /// <exception cref="ScalewayApiException">
    /// See <see cref="TerminateAsync"/>.
    /// </exception>
    private async Task<PanelActionResult> DeleteServerWithVolumesAsync(
        IScalewayApi api,
        ScalewayServerRef location,
        int serviceId,
        CancellationToken ct)
    {
        var read = await api.GetServerAsync(location, ct);
        if (read.Failure == ScalewayFailure.NotFound)
        {
            await DeletePendingVolumesAsync(api, location, ct);
            return PanelActionResult.AlreadyDone();
        }

        if (read.Failure is { } readFailure)
        {
            return ScalewayServerAccess.ActionFor(readFailure);
        }

        var server = read.Value;
        ScalewayServerAccess.RequireSettled(server);
        var volumes = server.Volumes ?? throw new ScalewayApiException(
            ScalewayApiFailureKind.Unexpected,
            "the server has a volume of a type the plugin cannot delete");
        if (server.IsRunning)
        {
            var stopped = await api.PowerOffAsync(location, ct);
            if (stopped.Failure is { } notStopped)
            {
                return ScalewayServerAccess.ActionFor(notStopped);
            }
        }

        await _marks.SetPendingVolumesAsync(location.Id, volumes, ct);
        var deleted = await api.DeleteServerAsync(location, ct);
        if (deleted.Failure is { } failure and not ScalewayFailure.NotFound)
        {
            return PanelActionResult.Refused(ScalewayErrors.ToRefusal(failure));
        }

        await DeletePendingVolumesAsync(api, location, ct);
        _logger.LogInformation("Scaleway server of service {ServiceId} deleted.", serviceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Answers a rebuild. The Instance API has no call that reinstalls a server from an image, so a server the project
    /// holds is answered <c>NotSupported</c>.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for a server the project does not hold, otherwise <c>NotSupported</c>.</returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildAsync(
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
    /// Answers a create whose server exists but could not be powered on. Scaleway bills a stopped server and its
    /// volumes, and the host keeps no reference after a refusal, so the server of this service is deleted with its
    /// volumes before the refusal is given: a refused create must not leave a paid server nobody can reach. A rollback
    /// that cannot finish throws, and the retry finds the server by its name again.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="location">The zone and the id of the server.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="failure">The refusal of the power on.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refusal of the power on.</returns>
    /// <exception cref="ScalewayApiException">The rollback left the outcome unknown.</exception>
    private async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> RefusedAfterCreateAsync(
        IScalewayApi api,
        ScalewayServerRef location,
        int serviceId,
        ScalewayFailure failure,
        CancellationToken ct)
    {
        var reason = ScalewayErrors.ToRefusal(failure);
        var removed = await DeleteServerWithVolumesAsync(api, location, serviceId, ct);
        if (removed.Outcome == PanelOperationOutcome.Refused)
        {
            throw new ScalewayApiException(
                ScalewayApiFailureKind.Unsettled,
                "the server that could not be powered on could not be removed");
        }

        return Refused(reason);
    }

    /// <summary>
    /// Builds a refused create.
    /// </summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> Refused(PanelRefusalReason reason)
    {
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Describes a server the way the host stores a virtual server. Scaleway has no root password, so none is
    /// returned and the server is marked as reached by SSH key only.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The description.</returns>
    private static VirtualServerInstance Described(ScalewayServer server)
    {
        return new VirtualServerInstance(server.Reference, server.Ipv4Address, server.Ipv6Address, null) { SshKeyOnly = true };
    }

    /// <summary>
    /// Checks that the zone offers the server type and holds the image, and that both are for the same processor
    /// architecture, before anything is created.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="zone">The zone.</param>
    /// <param name="planName">The server type.</param>
    /// <param name="imageId">The id of the image.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refusal, or <see langword="null"/> when the plan and the image fit.</returns>
    private static async Task<PanelRefusalReason?> CheckCatalogueAsync(
        IScalewayApi api,
        string zone,
        string planName,
        string imageId,
        CancellationToken ct)
    {
        var plans = await api.ListPlansAsync(zone, ct);
        if (plans.Failure is { } planFailure)
        {
            return ScalewayErrors.ToRefusal(planFailure);
        }

        var plan = plans.Value.FirstOrDefault(candidate => candidate.Name == planName);
        if (plan is null)
        {
            return PanelRefusalReason.PackageUnknown;
        }

        var image = await api.GetImageAsync(zone, imageId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == ScalewayFailure.NotFound
                ? PanelRefusalReason.ImageUnknown
                : ScalewayErrors.ToRefusal(imageFailure);
        }

        var fits = image.Value.IsAvailable && image.Value.Arch == plan.Arch;
        return fits ? null : PanelRefusalReason.ImageUnknown;
    }

    /// <summary>
    /// Answers a create that found servers under its name: the earlier attempt of the same service, which is powered
    /// on when the first attempt stopped before that step, or a stranger's server.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="holders">The servers that hold the name.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the reference of the server that carries the tag of the same service, otherwise
    /// <c>NameInvalid</c>.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The earlier server is still changing state, so its address and state are not final and the host has to ask
    /// again.
    /// </exception>
    private async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> EarlierAttemptAsync(
        IScalewayApi api,
        IReadOnlyList<ScalewayServer> holders,
        int serviceId,
        CancellationToken ct)
    {
        var earlier = holders.FirstOrDefault(holder => ScalewayTags.IsOwnedBy(holder.Tags, serviceId));
        if (earlier is null)
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        ScalewayServerAccess.RequireSettled(earlier);
        if (earlier.IsRunning)
        {
            return ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(Described(earlier));
        }

        var started = await api.PowerOnAsync(earlier.Location, ct);
        return started.Failure is { } failure
            ? await RefusedAfterCreateAsync(api, earlier.Location, serviceId, failure, ct)
            : ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(Described(started.Value));
    }

    /// <summary>
    /// Deletes the volumes a terminate recorded for a server that is gone, then clears everything kept about it. A
    /// volume that is already gone counts as deleted.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="location">The zone and the id of the deleted server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when every recorded volume is deleted.</returns>
    /// <exception cref="ScalewayApiException">
    /// A volume could not be deleted: the platform refused it or left the outcome unknown. The list stays in the store
    /// and the host retries.
    /// </exception>
    private async Task DeletePendingVolumesAsync(IScalewayApi api, ScalewayServerRef location, CancellationToken ct)
    {
        foreach (var volume in await _marks.GetPendingVolumesAsync(location.Id, ct))
        {
            var deleted = await api.DeleteVolumeAsync(location.Zone, volume, ct);
            if (deleted.Failure is { } failure and not ScalewayFailure.NotFound)
            {
                throw new ScalewayApiException(
                    ScalewayApiFailureKind.Unsettled,
                    "a volume of the deleted server was refused deletion (" + failure + ")");
            }
        }

        await _marks.ClearAsync(location.Id, ct);
    }
}
