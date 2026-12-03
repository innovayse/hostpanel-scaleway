using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

/// <summary>
/// A small Scaleway Instance API (and the volume deletion of the Block Storage API) written from the vendor's API
/// reference: servers, server actions, server types and their availability, images and volumes of one zone, kept in
/// memory, with the <c>X-Auth-Token</c> check and the error shapes the plugin depends on. The bodies follow the
/// documented shapes (<c>{"server": {...}}</c>, <c>{"servers": [...]}</c>, <c>{"servers": {"DEV1-S": {...}}}</c>,
/// <c>{"images": [...]}</c>, <c>{"type": "...", "message": "..."}</c>), reduced to the documented members the plugin
/// reads plus a few it ignores. It records every request. A test can force any answer through <see cref="Override"/>,
/// or make the platform never answer with <see cref="Stalled"/>. A power change shows its in between word
/// (<c>starting</c>, <c>stopping</c>) to the first <see cref="ActionPolls"/> reads.
/// </summary>
internal sealed class FakeScaleway : HttpMessageHandler
{
    /// <summary>
    /// The secret key the fake accepts; synthetic.
    /// </summary>
    public const string SecretKey = "0a0a0a0a-1b1b-4c2c-8d3d-4e4e4e4e4e4e";

    /// <summary>
    /// The project every server belongs to; synthetic.
    /// </summary>
    public const string ProjectId = "5f5f5f5f-6a6a-4b7b-8c8c-9d9d9d9d9d9d";

    /// <summary>
    /// The one zone the fake serves.
    /// </summary>
    public const string Zone = "fr-par-1";

    /// <summary>
    /// The id of the public Ubuntu image on local storage for x86_64.
    /// </summary>
    public const string UbuntuLocalImage = "aaaaaaaa-0000-4000-8000-000000000001";

    /// <summary>
    /// The id of the public Ubuntu image on Block Storage for x86_64.
    /// </summary>
    public const string UbuntuBlockImage = "aaaaaaaa-0000-4000-8000-000000000002";

    /// <summary>
    /// The id of the public Ubuntu image for arm64.
    /// </summary>
    public const string UbuntuArmImage = "aaaaaaaa-0000-4000-8000-000000000003";

    /// <summary>
    /// The id of an image that is still being created.
    /// </summary>
    public const string CreatingImage = "aaaaaaaa-0000-4000-8000-000000000004";

    /// <summary>
    /// The start of every Instance API path of the zone.
    /// </summary>
    private const string InstancePrefix = "/instance/v1/zones/" + Zone + "/";

    /// <summary>
    /// The start of every Block Storage API path of the zone.
    /// </summary>
    private const string BlockPrefix = "/block/v1/zones/" + Zone + "/";

    /// <summary>
    /// The server types of the zone: name, processors, memory, local storage, architecture, end of service and
    /// capacity word.
    /// </summary>
    private static readonly (string Name, int Cpus, long Ram, long MaxLocal, string Arch, bool Eos, string Stock)[]
        Types =
        [
            ("DEV1-S", 2, 2L << 30, 20_000_000_000, "x86_64", false, "available"),
            ("DEV1-M", 3, 4L << 30, 40_000_000_000, "x86_64", false, "available"),
            ("PLAY2-NANO", 1, 2L << 30, 0, "x86_64", false, "scarce"),
            ("AMP2-C1", 1, 2L << 30, 0, "arm64", false, "available"),
            ("GP1-XS", 4, 16L << 30, 150_000_000_000, "x86_64", true, "available"),
            ("POP2-2C-8G", 2, 8L << 30, 0, "x86_64", false, "shortage"),
        ];

    /// <summary>
    /// The public images of the zone: id, name, architecture, state and root volume type.
    /// </summary>
    private static readonly (string Id, string Name, string Arch, string State, string Root)[] Images =
    [
        (UbuntuLocalImage, "Ubuntu 24.04 Noble Numbat", "x86_64", "available", "l_ssd"),
        (UbuntuBlockImage, "Ubuntu 24.04 Noble Numbat", "x86_64", "available", "sbs_snapshot"),
        (UbuntuArmImage, "Ubuntu 24.04 Noble Numbat", "arm64", "available", "sbs_snapshot"),
        (CreatingImage, "Debian 13", "x86_64", "creating", "sbs_snapshot"),
    ];

    /// <summary>
    /// The number the next server or volume gets.
    /// </summary>
    private int _next = 1;

    /// <summary>
    /// Gets the servers by id.
    /// </summary>
    public Dictionary<string, FakeServer> Servers { get; } = [];

    /// <summary>
    /// Gets the volumes that exist, by id, with their API: <c>instance</c> or <c>block</c>.
    /// </summary>
    public Dictionary<string, string> Volumes { get; } = [];

    /// <summary>
    /// Gets every request, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Gets or sets how many reads show the in between word after a power change; zero shows the end state at once.
    /// </summary>
    public int ActionPolls { get; set; } = 1;

    /// <summary>
    /// Gets or sets a value indicating whether the fake accepts every request and never answers it.
    /// </summary>
    public bool Stalled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the fake ignores the name filter of a list and answers every server.
    /// </summary>
    public bool IgnoreNameFilter { get; set; }

    /// <summary>
    /// Gets or sets a function that may answer a request in place of the fake, or return <see langword="null"/>.
    /// </summary>
    public Func<RecordedRequest, HttpResponseMessage?>? Override { get; set; }

    /// <summary>
    /// Gets or sets the secret key the fake accepts.
    /// </summary>
    public string AcceptedKey { get; set; } = SecretKey;

    /// <summary>
    /// Builds an error answer in the documented shape: a <c>type</c>, a <c>message</c> and, for some types, more
    /// members.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="type">The error type.</param>
    /// <param name="message">
    /// The message; a test puts caller text in it to prove the plugin never reads or repeats it.
    /// </param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Error(HttpStatusCode status, string type, string message = "synthetic message")
    {
        return Json(status, new Dictionary<string, object?> { ["type"] = type, ["message"] = message });
    }

    /// <summary>
    /// Builds the documented answer of a project that has reached a quota.
    /// </summary>
    /// <returns>The answer: HTTP 403 with the type <c>quotas_exceeded</c> and its details.</returns>
    public static HttpResponseMessage QuotaExceeded()
    {
        return Json(
            HttpStatusCode.Forbidden,
            new Dictionary<string, object?>
            {
                ["type"] = "quotas_exceeded",
                ["message"] = "Quota exceeded for this resource.",
                ["details"] = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["resource"] = "instances_dev1_s",
                        ["quota"] = 2,
                        ["current"] = 2,
                    },
                },
            });
    }

    /// <summary>
    /// Builds a JSON answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="value">The body.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Json(HttpStatusCode status, object value)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// Adds a server with one local root volume.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="state">The state word.</param>
    /// <param name="serviceId">The service the server is tagged for, or <see langword="null"/> for no tag.</param>
    /// <param name="type">The server type.</param>
    /// <param name="volumeType">The type word of its root volume.</param>
    /// <returns>The server.</returns>
    public FakeServer AddServer(
        string name,
        string state = "running",
        int? serviceId = 42,
        string type = "DEV1-S",
        string volumeType = "l_ssd")
    {
        var server = NewServer(name, type, state);
        if (state == "running")
        {
            server.Ipv4 = server.Ipv4WhenRunning;
        }

        if (serviceId is { } id)
        {
            server.Tags.Add("hostpanel-service-" + id.ToString(CultureInfo.InvariantCulture));
        }

        AttachVolume(server, volumeType);
        return server;
    }

    /// <summary>
    /// Attaches one more volume to a server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="volumeType">The volume type word.</param>
    /// <returns>The id of the volume.</returns>
    public string AttachVolume(FakeServer server, string volumeType)
    {
        var id = NextId("bbbbbbbb");
        server.Volumes.Add((id, volumeType));
        Volumes[id] = volumeType == "sbs_volume" ? "block" : "instance";
        return id;
    }

    /// <summary>
    /// Finds a server by name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The first server with the name, or <see langword="null"/>.</returns>
    public FakeServer? Find(string name)
    {
        return Servers.Values.FirstOrDefault(server => server.Name == name);
    }

    /// <summary>
    /// Counts the requests with a method and a path.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The absolute path.</param>
    /// <returns>How many were sent.</returns>
    public int Count(HttpMethod method, string path)
    {
        return Requests.Count(request => request.Method == method && request.Path == path);
    }

    /// <summary>
    /// Counts the actions sent to servers.
    /// </summary>
    /// <param name="action">The action word.</param>
    /// <returns>How many were sent.</returns>
    public int CountActions(string action)
    {
        return Requests.Count(request => request.Path.EndsWith("/action", StringComparison.Ordinal)
            && request.Body.Contains("\"" + action + "\"", StringComparison.Ordinal));
    }

    /// <summary>
    /// Builds the path of a server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The absolute path.</returns>
    public static string PathOf(FakeServer server)
    {
        return InstancePrefix + "servers/" + server.Id;
    }

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var answer = await RespondAsync(request, cancellationToken);
        // The real handler sets it to the request the answer finally came from, after any redirect; a test that
        // simulates a redirect sets its own.
        answer.RequestMessage ??= request;
        return answer;
    }

    /// <summary>
    /// Reads a query string.
    /// </summary>
    /// <param name="query">The query, with its leading question mark.</param>
    /// <returns>The arguments, decoded.</returns>
    private static Dictionary<string, string> ParseQuery(string query)
    {
        return query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                parts => Uri.UnescapeDataString(parts[0]),
                parts => parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty);
    }

    /// <summary>
    /// Builds the documented 404 answer of a missing resource.
    /// </summary>
    /// <param name="resource">The resource word, such as <c>instance_server</c>.</param>
    /// <param name="id">The id that was asked for.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage NotFound(string resource, string id)
    {
        return Json(
            HttpStatusCode.NotFound,
            new Dictionary<string, object?>
            {
                ["type"] = "not_found",
                ["resource"] = resource,
                ["resource_id"] = id,
                ["message"] = "resource is not found",
            });
    }

    /// <summary>
    /// Builds a 204 answer without a body, as a delete gives.
    /// </summary>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage NoContent()
    {
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    /// <summary>
    /// Takes one page of a list.
    /// </summary>
    /// <typeparam name="T">The kind of item.</typeparam>
    /// <param name="items">The whole list.</param>
    /// <param name="query">The query, with <c>page</c> and <c>per_page</c>.</param>
    /// <returns>The items of the page.</returns>
    private static List<T> PageOf<T>(IEnumerable<T> items, IReadOnlyDictionary<string, string> query)
    {
        var page = query.TryGetValue("page", out var p) ? int.Parse(p, CultureInfo.InvariantCulture) : 1;
        var size = query.TryGetValue("per_page", out var s) ? int.Parse(s, CultureInfo.InvariantCulture) : 50;
        return items.Skip((page - 1) * size).Take(size).ToList();
    }

    /// <summary>
    /// Describes the server types of the zone.
    /// </summary>
    /// <param name="query">The query of the page.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage ServerTypes(IReadOnlyDictionary<string, string> query)
    {
        var types = PageOf(Types, query).ToDictionary(
            type => type.Name,
            type => (object?)new Dictionary<string, object?>
            {
                ["ncpus"] = type.Cpus,
                ["ram"] = type.Ram,
                ["arch"] = type.Arch,
                ["end_of_service"] = type.Eos,
                ["hourly_price"] = 0.01,
                ["volumes_constraint"] = new Dictionary<string, object?>
                {
                    ["min_size"] = 0,
                    ["max_size"] = type.MaxLocal,
                },
            });
        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["servers"] = types });
    }

    /// <summary>
    /// Describes the capacity of the server types of the zone.
    /// </summary>
    /// <param name="query">The query of the page.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Availability(IReadOnlyDictionary<string, string> query)
    {
        var stock = PageOf(Types, query).ToDictionary(
            type => type.Name,
            type => (object?)new Dictionary<string, object?> { ["availability"] = type.Stock });
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?> { ["servers"] = stock, ["total_count"] = Types.Length });
    }

    /// <summary>
    /// Describes an image.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> ImageJson(
        (string Id, string Name, string Arch, string State, string Root) image)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = image.Id,
            ["name"] = image.Name,
            ["arch"] = image.Arch,
            ["state"] = image.State,
            ["public"] = true,
            ["zone"] = Zone,
            ["root_volume"] = new Dictionary<string, object?>
            {
                ["id"] = "cccccccc-0000-4000-8000-000000000001",
                ["name"] = "snapshot",
                ["size"] = 10_000_000_000,
                ["volume_type"] = image.Root,
            },
        };
    }

    /// <summary>
    /// Answers a request after recording it.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    private async Task<HttpResponseMessage> RespondAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var token = request.Headers.TryGetValues("X-Auth-Token", out var values)
            ? string.Join(",", values)
            : string.Empty;
        var recorded = new RecordedRequest(
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.AbsolutePath,
            uri.Query,
            ParseQuery(uri.Query),
            body,
            token,
            request.Headers.Authorization is not null);
        Requests.Add(recorded);
        if (Override?.Invoke(recorded) is { } forced)
        {
            return forced;
        }

        if (Stalled)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (recorded.AuthToken != AcceptedKey)
        {
            return Json(
                HttpStatusCode.Unauthorized,
                new Dictionary<string, object?>
                {
                    ["type"] = "denied_authentication",
                    ["method"] = "api_key",
                    ["reason"] = "invalid_argument",
                    ["message"] = "authentication is denied",
                });
        }

        return Route(recorded);
    }

    /// <summary>
    /// Sends a request to the part of the fake that answers it.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Route(RecordedRequest request)
    {
        if (request.Path.StartsWith(BlockPrefix + "volumes/", StringComparison.Ordinal))
        {
            return DeleteVolume(request, request.Path[(BlockPrefix + "volumes/").Length..], "block");
        }

        if (!request.Path.StartsWith(InstancePrefix, StringComparison.Ordinal))
        {
            return Error(HttpStatusCode.NotFound, "not_found");
        }

        var rest = request.Path[InstancePrefix.Length..];
        var parts = rest.Split('/');
        return (request.Method.Method, parts) switch
        {
            ("GET", ["servers"]) => ListServers(request.Query),
            ("POST", ["servers"]) => CreateServer(request.Body),
            ("GET", ["servers", var id]) => WithServer(id, ServerAnswer),
            ("PATCH", ["servers", var id]) => WithServer(id, server => UpdateServer(server, request.Body)),
            ("DELETE", ["servers", var id]) => WithServer(id, DeleteServer),
            ("POST", ["servers", var id, "action"]) => WithServer(id, server => Act(server, request.Body)),
            ("GET", ["servers", var id, "compatible-types"]) => WithServer(id, CompatibleTypes),
            ("GET", ["products", "servers"]) => ServerTypes(request.Query),
            ("GET", ["products", "servers", "availability"]) => Availability(request.Query),
            ("GET", ["images"]) => ListImages(request.Query),
            ("GET", ["images", var id]) => GetImage(id),
            ("DELETE", ["volumes", var id]) => DeleteVolume(request, id, "instance"),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        };
    }

    /// <summary>
    /// Runs a function on a server, or answers 404 when the zone holds none under the id.
    /// </summary>
    /// <param name="id">The id from the path.</param>
    /// <param name="answer">Answers for the server.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage WithServer(string id, Func<FakeServer, HttpResponseMessage> answer)
    {
        return Servers.TryGetValue(id, out var server) ? answer(server) : NotFound("instance_server", id);
    }

    /// <summary>
    /// Answers a read of a server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ServerAnswer(FakeServer server)
    {
        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["server"] = ServerJson(server, true) });
    }

    /// <summary>
    /// Describes a server in the state a read shows.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="countRead">Whether the read counts toward the end of an in between state.</param>
    /// <returns>The description as the API gives it.</returns>
    private Dictionary<string, object?> ServerJson(FakeServer server, bool countRead)
    {
        var word = server.State;
        if (server is { PollsLeft: > 0, TransitionWord: { } transition })
        {
            word = transition;
            if (countRead)
            {
                server.PollsLeft--;
            }
        }

        var ips = new List<Dictionary<string, object?>>();
        if (server.Ipv4 is { } address)
        {
            ips.Add(new Dictionary<string, object?>
            {
                ["id"] = "dddddddd-0000-4000-8000-" + server.Id[^12..],
                ["address"] = address,
                ["family"] = "inet",
                ["dynamic"] = true,
                ["provisioning_mode"] = "dhcp",
                ["state"] = "attached",
            });
        }

        var volumes = new Dictionary<string, object?>();
        for (var index = 0; index < server.Volumes.Count; index++)
        {
            volumes[index.ToString(CultureInfo.InvariantCulture)] = new Dictionary<string, object?>
            {
                ["id"] = server.Volumes[index].Id,
                ["volume_type"] = server.Volumes[index].Type,
                ["boot"] = index == 0,
                ["zone"] = Zone,
            };
        }

        return new Dictionary<string, object?>
        {
            ["id"] = server.Id,
            ["name"] = server.Name,
            ["organization"] = ProjectId,
            ["project"] = ProjectId,
            ["commercial_type"] = server.CommercialType,
            ["state"] = word,
            ["state_detail"] = "booted",
            ["tags"] = server.Tags.ToArray(),
            ["public_ips"] = ips,
            ["volumes"] = volumes,
            ["zone"] = Zone,
            ["arch"] = "x86_64",
            ["allowed_actions"] = new[] { "poweroff", "terminate", "reboot", "stop_in_place", "backup" },
        };
    }

    /// <summary>
    /// Answers a page of the servers of the project, narrowed by name when the query asks.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ListServers(IReadOnlyDictionary<string, string> query)
    {
        IEnumerable<FakeServer> servers = Servers.Values;
        if (!IgnoreNameFilter && query.TryGetValue("name", out var name))
        {
            // Documented: the filter matches names that contain the text, so "server1" also finds "server100".
            servers = servers.Where(server => server.Name.Contains(name, StringComparison.Ordinal));
        }

        var page = PageOf(servers, query).Select(server => ServerJson(server, false)).ToList();
        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["servers"] = page });
    }

    /// <summary>
    /// Creates a server, powered off, as the platform does.
    /// </summary>
    /// <param name="body">The JSON body.</param>
    /// <returns>The answer: 201 with the server, or 400 for an unknown type or image.</returns>
    private HttpResponseMessage CreateServer(string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var type = root.GetProperty("commercial_type").GetString() ?? string.Empty;
        var image = root.GetProperty("image").GetString() ?? string.Empty;
        if (Types.All(candidate => candidate.Name != type) || Images.All(candidate => candidate.Id != image))
        {
            return Error(HttpStatusCode.BadRequest, "invalid_request_error");
        }

        var server = NewServer(root.GetProperty("name").GetString() ?? string.Empty, type, "stopped");
        foreach (var tag in root.GetProperty("tags").EnumerateArray())
        {
            server.Tags.Add(tag.GetString() ?? string.Empty);
        }

        var rootType = Images.First(candidate => candidate.Id == image).Root == "l_ssd" ? "l_ssd" : "sbs_volume";
        AttachVolume(server, rootType);
        return Json(HttpStatusCode.Created, new Dictionary<string, object?> { ["server"] = ServerJson(server, false) });
    }

    /// <summary>
    /// Runs a power action.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The answer: 202 with the task, or 400 for an action the state does not allow.</returns>
    private HttpResponseMessage Act(FakeServer server, string body)
    {
        using var document = JsonDocument.Parse(body);
        var action = document.RootElement.GetProperty("action").GetString();
        switch (action)
        {
            case "poweron" when server.State is "stopped" or "stopped in place":
                Transition(server, "starting", "running");
                server.Ipv4 = server.Ipv4WhenRunning;
                break;
            case "poweroff" when server.State == "running":
                Transition(server, "stopping", "stopped");
                server.Ipv4 = null;
                break;
            case "reboot" when server.State == "running":
                server.Reboots++;
                break;
            default:
                return Error(HttpStatusCode.BadRequest, "invalid_request_error");
        }

        return Json(
            HttpStatusCode.Accepted,
            new Dictionary<string, object?>
            {
                ["task"] = new Dictionary<string, object?>
                {
                    ["id"] = "eeeeeeee-0000-4000-8000-000000000001",
                    ["description"] = "server_" + action,
                    ["status"] = "pending",
                    ["href_from"] = "/servers/" + server.Id + "/action",
                },
            });
    }

    /// <summary>
    /// Changes the type of a stopped server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The answer: 200 with the server, or 400 for a server that is not stopped.</returns>
    private HttpResponseMessage UpdateServer(FakeServer server, string body)
    {
        if (server.State != "stopped")
        {
            return Error(HttpStatusCode.BadRequest, "invalid_request_error");
        }

        using var document = JsonDocument.Parse(body);
        server.CommercialType = document.RootElement.GetProperty("commercial_type").GetString() ?? string.Empty;
        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["server"] = ServerJson(server, false) });
    }

    /// <summary>
    /// Deletes a stopped server and leaves its volumes, as the platform does.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The answer: 204, or 400 for a server that is not stopped.</returns>
    private HttpResponseMessage DeleteServer(FakeServer server)
    {
        if (server.State != "stopped")
        {
            return Error(HttpStatusCode.BadRequest, "invalid_request_error");
        }

        Servers.Remove(server.Id);
        return NoContent();
    }

    /// <summary>
    /// Lists the types a server can be moved to: the other types of its architecture that are not at their end of
    /// service.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage CompatibleTypes(FakeServer server)
    {
        var arch = Types.First(type => type.Name == server.CommercialType).Arch;
        var compatible = Types
            .Where(type => type.Arch == arch && !type.Eos && type.Name != server.CommercialType)
            .Select(type => type.Name)
            .ToArray();
        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["compatible_types"] = compatible });
    }

    /// <summary>
    /// Answers a page of the public images.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ListImages(IReadOnlyDictionary<string, string> query)
    {
        var page = PageOf(Images, query).Select(ImageJson).ToList();
        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["images"] = page });
    }

    /// <summary>
    /// Answers a read of one image.
    /// </summary>
    /// <param name="id">The id from the path.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage GetImage(string id)
    {
        var image = Images.FirstOrDefault(candidate => candidate.Id == id);
        return image.Id is null
            ? NotFound("instance_image", id)
            : Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["image"] = ImageJson(image) });
    }

    /// <summary>
    /// Deletes a volume that no server holds.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="id">The id from the path.</param>
    /// <param name="api">The API the request came through, <c>instance</c> or <c>block</c>.</param>
    /// <returns>The answer: 204, 404, or 412 for a volume a server still holds.</returns>
    private HttpResponseMessage DeleteVolume(RecordedRequest request, string id, string api)
    {
        if (request.Method != HttpMethod.Delete || !Volumes.TryGetValue(id, out var owner) || owner != api)
        {
            return NotFound(api == "block" ? "volume" : "instance_volume", id);
        }

        if (Servers.Values.Any(server => server.Volumes.Any(volume => volume.Id == id)))
        {
            return Error(HttpStatusCode.PreconditionFailed, "precondition_failed");
        }

        Volumes.Remove(id);
        return NoContent();
    }

    /// <summary>
    /// Starts a power change that shows its in between word to the next reads.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="between">The in between word.</param>
    /// <param name="end">The end state word.</param>
    private void Transition(FakeServer server, string between, string end)
    {
        server.State = end;
        server.TransitionWord = between;
        server.PollsLeft = ActionPolls;
    }

    /// <summary>
    /// Builds a server and adds it.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="type">The server type.</param>
    /// <param name="state">The state word.</param>
    /// <returns>The server.</returns>
    private FakeServer NewServer(string name, string type, string state)
    {
        var number = _next;
        var server = new FakeServer
        {
            Id = NextId("11111111"),
            Name = name,
            CommercialType = type,
            State = state,
            Ipv4WhenRunning = "192.0.2." + (number % 250 + 1).ToString(CultureInfo.InvariantCulture),
        };
        Servers[server.Id] = server;
        return server;
    }

    /// <summary>
    /// Builds the next synthetic id.
    /// </summary>
    /// <param name="prefix">The first eight hexadecimal digits.</param>
    /// <returns>A canonical lower case UUID.</returns>
    private string NextId(string prefix)
    {
        var number = _next++;
        return prefix + "-0000-4000-8000-" + number.ToString("x12", CultureInfo.InvariantCulture);
    }
}
