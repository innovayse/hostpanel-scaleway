using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Application;

/// <summary>
/// The reads: usage, console, the plan and image lists, the server listing and the connection test. None of them
/// changes a server.
/// </summary>
internal sealed class ScalewayReadOperations
{
    /// <summary>
    /// The clock the usage figures are stamped with.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The marks of the servers, which say whether one is suspended.
    /// </summary>
    private readonly IScalewayMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="time">The clock the usage figures are stamped with.</param>
    /// <param name="marks">The marks of the servers.</param>
    public ScalewayReadOperations(TimeProvider time, IScalewayMarks marks)
    {
        _time = time;
        _marks = marks;
    }

    /// <summary>
    /// Reads what the Instance API reports for a server: its power state. The Instance API reports no processor,
    /// memory, disk or traffic figures (those live in Scaleway Cockpit, a separate product with its own credentials),
    /// so those figures are absent.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, or <c>NotFound</c>.</returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> UsageAsync(
        IScalewayApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return ScalewayServerAccess.ValueFor<VirtualServerUsage>(missing);
        }

        var server = loaded.Value;
        var suspended = await _marks.IsSetAsync(server.Location.Id, ScalewayMark.Suspended, ct);
        return ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage(
                server.PowerStateWhen(suspended),
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                _time.GetUtcNow()));
    }

    /// <summary>
    /// Answers a console request. The Instance API has no call that opens a console session (the serial console is
    /// offered in the Scaleway console only), so a server the project holds is answered <c>NotSupported</c>.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service and its server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for a server the project does not hold, otherwise <c>NotSupported</c>.</returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> ConsoleAsync(
        IScalewayApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await ScalewayServerAccess.LoadAsync(api, service, ct);
        return loaded.Failure is { } missing
            ? ScalewayServerAccess.ValueFor<VirtualServerConsole>(missing)
            : ValueResult<VirtualServerConsole, PanelRefusalReason>.NotSupported();
    }

    /// <summary>
    /// Lists the public images of the zone of the plugin settings. Each is named with its architecture and its
    /// storage, because Scaleway lists one image per architecture and storage under the same name.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="zone">The zone from the plugin settings, or <see langword="null"/> when there is none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images, or a refusal (<c>Other</c> when the zone setting is missing or malformed).</returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(
        IScalewayApi api,
        string? zone,
        CancellationToken ct)
    {
        if (zone is null || !ScalewayZones.IsValid(zone))
        {
            return ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Refused(
                PanelRefusalReason.Other);
        }

        var images = await api.ListImagesAsync(zone, ct);
        if (images.Failure is { } failure)
        {
            return ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Refused(
                ScalewayErrors.ToRefusal(failure));
        }

        IReadOnlyList<VirtualServerImage> listed = images.Value
            .Select(image => new VirtualServerImage(image.Id, image.DisplayName))
            .ToList();
        return ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Done(listed);
    }

    /// <summary>
    /// Lists the server types the zone of the plugin settings offers.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="zone">The zone from the plugin settings, or <see langword="null"/> when there is none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans, or a refusal (<c>Other</c> when the zone setting is missing or malformed).</returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(
        IScalewayApi api,
        string? zone,
        CancellationToken ct)
    {
        if (zone is null || !ScalewayZones.IsValid(zone))
        {
            return ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Refused(
                PanelRefusalReason.Other);
        }

        var plans = await api.ListPlansAsync(zone, ct);
        if (plans.Failure is { } failure)
        {
            return ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Refused(
                ScalewayErrors.ToRefusal(failure));
        }

        IReadOnlyList<VirtualServerPlan> listed = plans.Value.Select(plan => plan.ToVirtualServerPlan()).ToList();
        return ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Done(listed);
    }

    /// <summary>
    /// Lists one page of the servers of the project in the zone of the plugin settings. The cursor is the number of the
    /// next page; a server created or deleted while the listing runs can shift the pages.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="zone">The zone from the plugin settings, or <see langword="null"/> when there is none.</param>
    /// <param name="cursor">The cursor the host sent, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The page, or a refusal: <c>Other</c> for a missing zone setting or a cursor that cannot be one this plugin
    /// handed out, which is refused before any request is sent.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelAccountListResult> ListServersAsync(
        IScalewayApi api,
        string? zone,
        string? cursor,
        CancellationToken ct)
    {
        var badCursor = cursor is not null && !ScalewayPaging.IsValidCursor(cursor);
        if (zone is null || !ScalewayZones.IsValid(zone) || badCursor)
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var listed = await api.ListServersAsync(zone, cursor, ct);
        if (listed.Failure is { } failure)
        {
            return PanelAccountListResult.Refused(ScalewayErrors.ToRefusal(failure));
        }

        var accounts = new List<PanelAccount>();
        foreach (var server in listed.Value.Items)
        {
            var suspended = await _marks.IsSetAsync(server.Location.Id, ScalewayMark.Suspended, ct);
            accounts.Add(new PanelAccount(
                server.Reference,
                server.Name,
                suspended ? PanelAccountStatus.Suspended : PanelAccountStatus.Active,
                server.CommercialType,
                null));
        }

        return PanelAccountListResult.Page(accounts, listed.Value.NextCursor);
    }

    /// <summary>
    /// Checks that the secret key and the project are accepted by reading the first page of servers of the zone. It
    /// never throws for a platform that cannot be reached: that is the answer it exists to give. Scaleway reports no
    /// version, so none is returned.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="zone">The zone from the plugin settings, or <see langword="null"/> when there is none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Connected</c> with the number of servers on the first page, <c>NotConfigured</c> without a valid zone,
    /// <c>AuthenticationFailed</c> when the key is refused, <c>Unreachable</c> otherwise.
    /// </returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(
        IScalewayApi api,
        string? zone,
        CancellationToken ct)
    {
        if (zone is null || !ScalewayZones.IsValid(zone))
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var listed = await api.ListServersAsync(zone, null, ct);
            return listed.Failure switch
            {
                null => PanelConnectionTestResult.Connected(null, listed.Value.Items.Count),
                ScalewayFailure.AccessDenied => PanelConnectionTestResult.Failed(
                    PanelConnectionOutcome.AuthenticationFailed),
                _ => PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable),
            };
        }
        catch (ScalewayApiException)
        {
            // Every transport fault, deadline and unusable answer is a ScalewayApiException: it is the answer
            // asked for.
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }
}
