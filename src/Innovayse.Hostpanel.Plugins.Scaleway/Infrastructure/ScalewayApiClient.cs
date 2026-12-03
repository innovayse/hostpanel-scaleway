using System.Globalization;
using Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure;

/// <summary>
/// Calls one Scaleway project over the client the host's transport provides. Reads are GET; every change is a POST,
/// PATCH or DELETE with a JSON body, so no secret is ever in an address. A call that starts a change returns only after
/// the change has happened; a clear, final refusal is a failed result, and any other unexpected answer is thrown (see
/// <see cref="ScalewaySender"/> and <see cref="ScalewayWaiter"/>).
/// </summary>
internal sealed class ScalewayApiClient : IScalewayApi
{
    /// <summary>
    /// The action word that powers a server on.
    /// </summary>
    private const string PowerOnAction = "poweron";

    /// <summary>
    /// The action word that powers a server off and releases its hypervisor slot.
    /// </summary>
    private const string PowerOffAction = "poweroff";

    /// <summary>
    /// The action word that restarts a server.
    /// </summary>
    private const string RebootAction = "reboot";

    /// <summary>
    /// The query argument that names the page.
    /// </summary>
    private const string PageArgument = "page";

    /// <summary>
    /// The query argument that names the size of a page.
    /// </summary>
    private const string PerPageArgument = "per_page";

    /// <summary>
    /// The query argument that narrows a list to one project.
    /// </summary>
    private const string ProjectArgument = "project";

    /// <summary>
    /// The query argument that narrows a list of servers by name.
    /// </summary>
    private const string NameArgument = "name";

    /// <summary>
    /// The query argument that narrows a list of images to the public ones.
    /// </summary>
    private const string PublicArgument = "public";

    /// <summary>
    /// Sends the calls.
    /// </summary>
    private readonly ScalewaySender _sender;

    /// <summary>
    /// Waits for the changes the calls start.
    /// </summary>
    private readonly ScalewayWaiter _waiter;

    /// <summary>
    /// The project every server is created and listed in.
    /// </summary>
    private readonly string _projectId;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers, the key to sign with and the project.</param>
    /// <param name="time">The clock the waits for a change are measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    public ScalewayApiClient(
        HttpClient http,
        ScalewayEndpoint endpoint,
        TimeProvider time,
        ILogger logger,
        ScalewayLimits limits)
    {
        _sender = new ScalewaySender(http, endpoint, logger, limits, time);
        _waiter = new ScalewayWaiter(GetServerAsync, time);
        _projectId = endpoint.ProjectId;
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<ScalewayServer>> GetServerAsync(ScalewayServerRef server, CancellationToken ct)
    {
        var call = ScalewayCall.Get(ScalewayOperations.GetServer, ScalewayPaths.Server(server), []);
        var reply = await _sender.SendAsync<ScalewayServerEnvelopeWire>(call, ct);
        return reply.Failure is { } failure
            ? ScalewayResult<ScalewayServer>.Fail(failure)
            : ScalewayResult<ScalewayServer>.Accept(ScalewayWireMapper.ToServer(reply.Value.Server, server.Zone));
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<IReadOnlyList<ScalewayServer>>> FindServersByNameAsync(
        string zone,
        string name,
        CancellationToken ct)
    {
        var found = await ReadAllAsync<ScalewayServerListWire, ScalewayServer>(
            query => ScalewayCall.Get(
                ScalewayOperations.FindServers,
                ScalewayPaths.Servers(zone),
                [.. query, Pair(ProjectArgument, _projectId), Pair(NameArgument, name)]),
            page => (page.Servers ?? []).Select(wire => ScalewayWireMapper.ToServer(wire, zone)).ToList(),
            ct);
        return found.Failure is { } failure
            ? ScalewayResult<IReadOnlyList<ScalewayServer>>.Fail(failure)
            : ScalewayResult<IReadOnlyList<ScalewayServer>>.Accept(
                found.Value.Where(server => server.Name == name).ToList());
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<ScalewayPage<ScalewayServer>>> ListServersAsync(
        string zone,
        string? cursor,
        CancellationToken ct)
    {
        if (!ScalewayPaging.TryReadPage(cursor, out var page))
        {
            throw new ScalewayApiException(
                ScalewayApiFailureKind.Unexpected,
                "the cursor is not one the plugin issued");
        }

        var call = ScalewayCall.Get(
            ScalewayOperations.ListServers,
            ScalewayPaths.Servers(zone),
            [.. PageQuery(page), Pair(ProjectArgument, _projectId)]);
        var reply = await _sender.SendAsync<ScalewayServerListWire>(call, ct);
        if (reply.Failure is { } failure)
        {
            return ScalewayResult<ScalewayPage<ScalewayServer>>.Fail(failure);
        }

        var servers = (reply.Value.Servers ?? []).Select(wire => ScalewayWireMapper.ToServer(wire, zone)).ToList();
        return ScalewayResult<ScalewayPage<ScalewayServer>>.Accept(
            new ScalewayPage<ScalewayServer>(servers, ScalewayPaging.NextCursor(page, servers.Count)));
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<IReadOnlyList<ScalewayPlan>>> ListPlansAsync(string zone, CancellationToken ct)
    {
        var capacity = await ReadAllAsync<ScalewayAvailabilityListWire, KeyValuePair<string, string?>>(
            query => ScalewayCall.Get(
                ScalewayOperations.ListAvailability,
                ScalewayPaths.ServerTypesAvailability(zone),
                query),
            page => (page.Servers ?? new())
                .Select(entry => new KeyValuePair<string, string?>(entry.Key, entry.Value?.Availability))
                .ToList(),
            ct);
        if (capacity.Failure is { } capacityFailure)
        {
            return ScalewayResult<IReadOnlyList<ScalewayPlan>>.Fail(capacityFailure);
        }

        var byName = capacity.Value
            .DistinctBy(entry => entry.Key)
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        var types = await ReadAllAsync<ScalewayServerTypesWire, ScalewayPlan?>(
            query => ScalewayCall.Get(ScalewayOperations.ListServerTypes, ScalewayPaths.ServerTypes(zone), query),
            page => (page.Servers ?? new())
                .Where(entry => entry.Value is not null)
                .Select(entry => ScalewayWireMapper.ToPlan(entry.Key, entry.Value, byName))
                .ToList(),
            ct);
        if (types.Failure is { } typesFailure)
        {
            return ScalewayResult<IReadOnlyList<ScalewayPlan>>.Fail(typesFailure);
        }

        IReadOnlyList<ScalewayPlan> plans = types.Value
            .OfType<ScalewayPlan>()
            .DistinctBy(plan => plan.Name)
            .ToList();
        return ScalewayResult<IReadOnlyList<ScalewayPlan>>.Accept(plans);
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<IReadOnlyList<ScalewayImage>>> ListImagesAsync(
        string zone,
        CancellationToken ct)
    {
        var images = await ReadAllAsync<ScalewayImageListWire, ScalewayImage>(
            query => ScalewayCall.Get(
                ScalewayOperations.ListImages,
                ScalewayPaths.Images(zone),
                [.. query, Pair(PublicArgument, "true")]),
            page => (page.Images ?? []).Select(ScalewayWireMapper.ToImage).ToList(),
            ct);
        if (images.Failure is { } failure)
        {
            return ScalewayResult<IReadOnlyList<ScalewayImage>>.Fail(failure);
        }

        IReadOnlyList<ScalewayImage> available = images.Value
            .Where(image => image.IsAvailable)
            .DistinctBy(image => image.Id)
            .ToList();
        return ScalewayResult<IReadOnlyList<ScalewayImage>>.Accept(available);
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<ScalewayImage>> GetImageAsync(
        string zone,
        string imageId,
        CancellationToken ct)
    {
        var call = ScalewayCall.Get(ScalewayOperations.GetImage, ScalewayPaths.Image(zone, imageId), []);
        var reply = await _sender.SendAsync<ScalewayImageEnvelopeWire>(call, ct);
        return reply.Failure is { } failure
            ? ScalewayResult<ScalewayImage>.Fail(failure)
            : ScalewayResult<ScalewayImage>.Accept(ScalewayWireMapper.ToImage(reply.Value.Image));
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<IReadOnlyList<string>>> ListCompatibleTypesAsync(
        ScalewayServerRef server,
        CancellationToken ct)
    {
        var call = ScalewayCall.Get(
            ScalewayOperations.ListCompatibleTypes,
            ScalewayPaths.CompatibleTypes(server),
            []);
        var reply = await _sender.SendAsync<ScalewayCompatibleTypesWire>(call, ct);
        return reply.Failure is { } failure
            ? ScalewayResult<IReadOnlyList<string>>.Fail(failure)
            : ScalewayResult<IReadOnlyList<string>>.Accept(reply.Value.CompatibleTypes ?? []);
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<ScalewayServer>> CreateServerAsync(
        ScalewayNewServer server,
        CancellationToken ct)
    {
        var tags = new List<string> { ScalewayTags.ForService(server.ServiceId), server.AuthorizedKeyTag };

        var body = new ScalewayCreateServerWire(
            server.Name,
            server.CommercialType,
            server.ImageId,
            _projectId,
            tags,
            true);
        var call = ScalewayCall.Post(ScalewayOperations.CreateServer, ScalewayPaths.Servers(server.Zone), body);
        var reply = await _sender.SendAsync<ScalewayServerEnvelopeWire>(call, ct);
        return reply.Failure is { } failure
            ? ScalewayResult<ScalewayServer>.Fail(failure)
            : ScalewayResult<ScalewayServer>.Accept(ScalewayWireMapper.ToServer(reply.Value.Server, server.Zone));
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult<ScalewayServer>> PowerOnAsync(ScalewayServerRef server, CancellationToken ct)
    {
        var started = await ActAsync(server, ScalewayOperations.PowerOn, PowerOnAction, ct);
        if (started.Failure is { } failure)
        {
            return ScalewayResult<ScalewayServer>.Fail(failure);
        }

        var running = await _waiter.WaitForAsync(
            server,
            ScalewayOperations.PowerOn,
            ScalewayServerState.Running,
            ScalewayPolling.CreateWait,
            ct);
        return ScalewayResult<ScalewayServer>.Accept(running);
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult> PowerOffAsync(ScalewayServerRef server, CancellationToken ct)
    {
        var stopped = await ActAsync(server, ScalewayOperations.PowerOff, PowerOffAction, ct);
        if (stopped.Failure is not null)
        {
            return stopped;
        }

        _ = await _waiter.WaitForAsync(
            server,
            ScalewayOperations.PowerOff,
            ScalewayServerState.Stopped,
            ScalewayPolling.ChangeWait,
            ct);
        return ScalewayResult.Accept();
    }

    /// <inheritdoc/>
    public Task<ScalewayResult> RebootAsync(ScalewayServerRef server, CancellationToken ct)
    {
        return ActAsync(server, ScalewayOperations.Reboot, RebootAction, ct);
    }

    /// <inheritdoc/>
    public Task<ScalewayResult> ChangeTypeAsync(
        ScalewayServerRef server,
        string commercialType,
        CancellationToken ct)
    {
        var call = ScalewayCall.Patch(
            ScalewayOperations.ChangeType,
            ScalewayPaths.Server(server),
            new ScalewayChangeTypeWire(commercialType));
        return _sender.SendAsync(call, ct);
    }

    /// <inheritdoc/>
    public async Task<ScalewayResult> DeleteServerAsync(ScalewayServerRef server, CancellationToken ct)
    {
        var call = ScalewayCall.Delete(ScalewayOperations.DeleteServer, ScalewayPaths.Server(server));
        var deleted = await _sender.SendAsync(call, ct);
        if (deleted.Failure is not null)
        {
            return deleted;
        }

        await _waiter.WaitUntilGoneAsync(server, ScalewayOperations.DeleteServer, ScalewayPolling.ChangeWait, ct);
        return ScalewayResult.Accept();
    }

    /// <inheritdoc/>
    public Task<ScalewayResult> DeleteVolumeAsync(string zone, ScalewayVolume volume, CancellationToken ct)
    {
        var path = volume.Kind switch
        {
            ScalewayVolumeKind.Instance => ScalewayPaths.InstanceVolume(zone, volume.Id),
            ScalewayVolumeKind.Block => ScalewayPaths.BlockVolume(zone, volume.Id),
            _ => throw new InvalidOperationException("The volume kind is a value this code does not handle."),
        };
        return _sender.SendAsync(ScalewayCall.Delete(ScalewayOperations.DeleteVolume, path), ct);
    }

    /// <summary>
    /// Builds one query argument.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The argument.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// Builds the query arguments of one page.
    /// </summary>
    /// <param name="page">The number of the page.</param>
    /// <returns>The arguments.</returns>
    private static List<KeyValuePair<string, string>> PageQuery(int page)
    {
        return
        [
            Pair(PageArgument, page.ToString(CultureInfo.InvariantCulture)),
            Pair(PerPageArgument, ScalewayPaging.PageSize.ToString(CultureInfo.InvariantCulture)),
        ];
    }

    /// <summary>
    /// Runs an action on a server.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="operation">The label of the call.</param>
    /// <param name="action">The action word.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    private Task<ScalewayResult> ActAsync(
        ScalewayServerRef server,
        string operation,
        string action,
        CancellationToken ct)
    {
        var call = ScalewayCall.Post(operation, ScalewayPaths.ServerAction(server), new ScalewayActionWire(action));
        return _sender.SendAsync(call, ct);
    }

    /// <summary>
    /// Reads every page of a list. A page that holds fewer items than asked for is the last.
    /// </summary>
    /// <typeparam name="TWire">The shape of one page.</typeparam>
    /// <typeparam name="TItem">The kind of item.</typeparam>
    /// <param name="callFor">Builds the call of a page from its query arguments.</param>
    /// <param name="itemsOf">Reads the items of a page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every item, or the refusal of the first page that was refused.</returns>
    /// <exception cref="ScalewayApiException">The list goes on for more pages than the plugin follows.</exception>
    private async Task<ScalewayResult<List<TItem>>> ReadAllAsync<TWire, TItem>(
        Func<List<KeyValuePair<string, string>>, ScalewayCall> callFor,
        Func<TWire, IReadOnlyList<TItem>> itemsOf,
        CancellationToken ct)
        where TWire : class
    {
        var items = new List<TItem>();
        for (var page = ScalewayPaging.FirstPage; page <= ScalewayPaging.MaxPages; page++)
        {
            var reply = await _sender.SendAsync<TWire>(callFor(PageQuery(page)), ct);
            if (reply.Failure is { } failure)
            {
                return ScalewayResult<List<TItem>>.Fail(failure);
            }

            var onPage = itemsOf(reply.Value);
            items.AddRange(onPage);
            if (onPage.Count < ScalewayPaging.PageSize)
            {
                return ScalewayResult<List<TItem>>.Accept(items);
            }
        }

        throw new ScalewayApiException(
            ScalewayApiFailureKind.Unexpected,
            "the list has more pages than the plugin follows");
    }
}
