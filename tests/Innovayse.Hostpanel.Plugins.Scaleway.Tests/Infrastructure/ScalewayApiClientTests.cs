using System.Globalization;
using System.Net;
using Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure;
using Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Infrastructure;

/// <summary>
/// The API client against the fake Scaleway: the reading of answers, the bounds of a read, what a failure reveals and
/// the waits for a change.
/// </summary>
public sealed class ScalewayApiClientTests
{
    /// <summary>
    /// A marker in the text of a transport fault, which must never come out.
    /// </summary>
    private const string FaultMessage = "marker-7731: connection refused by api.scaleway.com:443";

    /// <summary>
    /// A server answer in the documented shape, reduced to what the plugin reads.
    /// </summary>
    private const string GoodServer =
        "{\"server\":{\"id\":\"11111111-0000-4000-8000-000000000001\",\"name\":\"web-0142\","
        + "\"commercial_type\":\"DEV1-S\",\"state\":\"running\",\"tags\":[],\"public_ips\":[],\"volumes\":{}}}";

    /// <summary>
    /// The server every read asks for.
    /// </summary>
    private static readonly ScalewayServerRef Target = new(FakeScaleway.Zone, "11111111-0000-4000-8000-000000000001");

    /// <summary>
    /// Gets the fake platform.
    /// </summary>
    private FakeScaleway Cloud { get; } = new();

    /// <summary>
    /// Gets the clock the client measures on.
    /// </summary>
    private SteppingClock Clock { get; } = new(ProviderHarness.Now);

    /// <summary>
    /// Gets the logger the client writes to.
    /// </summary>
    private RecordingLogger<ScalewayApiClientTests> Log { get; } = new();

    /// <summary>
    /// A read of a server maps the documented members, the first IPv4 and IPv6 addresses and the volumes.
    /// </summary>
    [Fact]
    public async Task GetServer_MapsTheDocumentedMembers()
    {
        var fake = Cloud.AddServer("web-0142");
        var block = Cloud.AttachVolume(fake, "sbs_volume");

        var location = new ScalewayServerRef(FakeScaleway.Zone, fake.Id);
        var read = await Client().GetServerAsync(location, CancellationToken.None);

        var server = read.Value;
        Assert.Equal(fake.Id, server.Location.Id);
        Assert.Equal("DEV1-S", server.CommercialType);
        Assert.Equal(ScalewayServerState.Running, server.State);
        Assert.Equal(fake.Ipv4WhenRunning, server.Ipv4Address);
        Assert.Null(server.Ipv6Address);
        Assert.Contains(server.Volumes!, volume => volume.Id == block && volume.Kind == ScalewayVolumeKind.Block);
    }

    /// <summary>
    /// The name filter of the platform also matches longer names; only exact names are kept.
    /// </summary>
    [Fact]
    public async Task FindServersByName_KeepsExactNamesOnly()
    {
        Cloud.AddServer("web-0142");
        Cloud.AddServer("web-01420");
        Cloud.IgnoreNameFilter = true;
        Cloud.AddServer("db-1");

        var found = await Client().FindServersByNameAsync(FakeScaleway.Zone, "web-0142", CancellationToken.None);

        Assert.Equal("web-0142", Assert.Single(found.Value).Name);
        Assert.Equal("web-0142", Cloud.Requests.Single().Query["name"]);
        Assert.Equal(FakeScaleway.ProjectId, Cloud.Requests.Single().Query["project"]);
    }

    /// <summary>
    /// A full page has a next cursor; a short page is the last.
    /// </summary>
    [Fact]
    public async Task ListServers_FullPageHasANextCursor()
    {
        for (var index = 0; index < ScalewayPaging.PageSize; index++)
        {
            Cloud.AddServer($"srv-{index}");
        }

        var first = await Client().ListServersAsync(FakeScaleway.Zone, null, CancellationToken.None);
        var second = await Client().ListServersAsync(FakeScaleway.Zone, first.Value.NextCursor, CancellationToken.None);

        Assert.Equal("2", first.Value.NextCursor);
        Assert.Empty(second.Value.Items);
        Assert.Null(second.Value.NextCursor);
    }

    /// <summary>
    /// A list that never ends is thrown after the most pages the plugin follows.
    /// </summary>
    [Fact]
    public async Task ListImages_ListThatNeverEnds_ThrowsAfterTheMostPages()
    {
        var full = Enumerable.Range(0, ScalewayPaging.PageSize)
            .Select(index => new Dictionary<string, object?>
            {
                ["id"] = "aaaaaaaa-0000-4000-8000-" + index.ToString("x12", CultureInfo.InvariantCulture),
                ["name"] = "image",
                ["arch"] = "x86_64",
                ["state"] = "available",
            })
            .ToList();
        var page = new Dictionary<string, object?> { ["images"] = full };
        Cloud.Override = _ => FakeScaleway.Json(HttpStatusCode.OK, page);

        await Assert.ThrowsAsync<ScalewayApiException>(
            () => Client().ListImagesAsync(FakeScaleway.Zone, CancellationToken.None));

        Assert.Equal(ScalewayPaging.MaxPages, Cloud.Requests.Count);
    }

    /// <summary>
    /// A 404 is a missing resource only with Scaleway's own error type; any other 404 is thrown, so a proxy answer is
    /// never taken for a deleted server.
    /// </summary>
    /// <param name="body">The body of the 404.</param>
    [Theory]
    [InlineData("<html>not here</html>")]
    [InlineData("{\"message\":\"not found\"}")]
    [InlineData("{\"type\":\"Not_Found\"}")]
    [InlineData("{\"type\":\"invalid_arguments\"}")]
    public async Task DeleteServer_NotFoundThatIsNotScalewaysOwn_IsNeverTakenForGone(string body)
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(body) };

        await Assert.ThrowsAsync<ScalewayApiException>(
            () => Client().DeleteServerAsync(Target, CancellationToken.None));
    }

    /// <summary>
    /// Both documented forms of a missing server, the standard <c>not_found</c> and the Instance API's
    /// <c>unknown_resource</c>, are a missing server.
    /// </summary>
    /// <param name="type">The error type.</param>
    [Theory]
    [InlineData("not_found")]
    [InlineData("unknown_resource")]
    public async Task GetServer_DocumentedNotFound_IsNotFound(string type)
    {
        Cloud.Override = _ => FakeScaleway.Error(HttpStatusCode.NotFound, type);

        var read = await Client().GetServerAsync(Target, CancellationToken.None);

        Assert.Equal(ScalewayFailure.NotFound, read.Failure);
    }

    /// <summary>
    /// An answer whose id is not a canonical UUID is thrown, so it never reaches a path or the host.
    /// </summary>
    /// <param name="id">The id in the answer.</param>
    [Theory]
    [InlineData("../../servers")]
    [InlineData("11111111-0000-4000-8000-00000000000A")]
    [InlineData("")]
    public async Task GetServer_IdThatIsNotAUuid_Throws(string id)
    {
        Cloud.Override = _ => FakeScaleway.Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["server"] = new Dictionary<string, object?>
                {
                    ["id"] = id,
                    ["name"] = "web",
                    ["commercial_type"] = "DEV1-S",
                    ["state"] = "running",
                },
            });

        await Assert.ThrowsAsync<ScalewayApiException>(() => Client().GetServerAsync(Target, CancellationToken.None));
    }

    /// <summary>
    /// An answer that is larger than the limit is thrown.
    /// </summary>
    [Fact]
    public async Task GetServer_AnswerAboveTheLimit_Throws()
    {
        var large = new string('x', 2048);
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(large) };

        var thrown = await Assert.ThrowsAsync<ScalewayApiException>(
            () => Client(new ScalewayLimits(TimeSpan.FromSeconds(5), 1024))
                .GetServerAsync(Target, CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A platform that never answers is given up when the clock reaches the deadline.
    /// </summary>
    [Fact]
    public async Task GetServer_PlatformThatNeverAnswers_ThrowsAtTheDeadline()
    {
        Cloud.Stalled = true;
        var call = Client().GetServerAsync(Target, CancellationToken.None);

        Clock.Advance(ScalewayLimits.Default.Deadline);

        var thrown = await Assert.ThrowsAsync<ScalewayApiException>(() => call);
        Assert.Equal(ScalewayApiFailureKind.TimedOut, thrown.Kind);
    }

    /// <summary>
    /// A transport fault is thrown as the unreachable kind, with no inner exception and nothing of the fault's text.
    /// </summary>
    [Fact]
    public async Task GetServer_TransportFault_IsUnreachableAndRevealsNothing()
    {
        Cloud.Override = _ => throw new HttpRequestException(FaultMessage, new IOException(FaultMessage));

        var thrown = await Assert.ThrowsAsync<ScalewayApiException>(
            () => Client().GetServerAsync(Target, CancellationToken.None));

        Assert.Equal(ScalewayApiFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("marker-7731", thrown.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("api.scaleway.com", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A redirect the transport did not follow leaves the outcome unknown.
    /// </summary>
    [Fact]
    public async Task GetServer_Redirect_Throws()
    {
        Cloud.Override = _ =>
        {
            var redirect = new HttpResponseMessage(HttpStatusCode.Found);
            redirect.Headers.Location = new Uri("https://other.example.test/instance/v1/zones/fr-par-1/servers");
            return redirect;
        };

        var thrown = await Assert.ThrowsAsync<ScalewayApiException>(
            () => Client().GetServerAsync(Target, CancellationToken.None));

        Assert.Contains("redirect", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer that finally came from another address is not the platform's and is thrown.
    /// </summary>
    /// <param name="address">The address the answer came from.</param>
    [Theory]
    [InlineData("https://other.example.test/instance/v1/zones/fr-par-1/servers/x")]
    [InlineData("http://api.scaleway.com/instance/v1/zones/fr-par-1/servers/x")]
    public async Task GetServer_AnswerFromAnotherAddress_Throws(string address)
    {
        Cloud.Override = _ =>
        {
            var answer = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(GoodServer) };
            answer.RequestMessage = new HttpRequestMessage(HttpMethod.Get, address);
            return answer;
        };

        var thrown = await Assert.ThrowsAsync<ScalewayApiException>(
            () => Client().GetServerAsync(Target, CancellationToken.None));

        Assert.Contains("did not come from", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A server that vanishes while the client waits for it to start is not taken for a change that happened.
    /// </summary>
    [Fact]
    public async Task PowerOn_ServerVanishesWhileWaiting_Throws()
    {
        var fake = Cloud.AddServer("web-0142", "stopped");
        Cloud.Override = request => request.Method == HttpMethod.Get
            ? FakeScaleway.Error(HttpStatusCode.NotFound, "not_found")
            : null;

        await Assert.ThrowsAsync<ScalewayApiException>(
            () => Client().PowerOnAsync(new ScalewayServerRef(FakeScaleway.Zone, fake.Id), CancellationToken.None));
    }

    /// <summary>
    /// A Block Storage volume is deleted through the Block Storage API and a local one through the Instance API.
    /// </summary>
    [Fact]
    public async Task DeleteVolume_UsesTheApiOfTheVolume()
    {
        var fake = Cloud.AddServer("web-0142");
        var local = fake.Volumes[0].Id;
        var block = Cloud.AttachVolume(fake, "sbs_volume");
        Cloud.Servers.Clear();

        await Client().DeleteVolumeAsync(
            FakeScaleway.Zone,
            new ScalewayVolume(local, ScalewayVolumeKind.Instance),
            CancellationToken.None);
        await Client().DeleteVolumeAsync(
            FakeScaleway.Zone,
            new ScalewayVolume(block, ScalewayVolumeKind.Block),
            CancellationToken.None);

        Assert.Equal(1, Cloud.Count(HttpMethod.Delete, "/instance/v1/zones/fr-par-1/volumes/" + local));
        Assert.Equal(1, Cloud.Count(HttpMethod.Delete, "/block/v1/zones/fr-par-1/volumes/" + block));
        Assert.Empty(Cloud.Volumes);
    }

    /// <summary>
    /// Builds the client under test.
    /// </summary>
    /// <param name="limits">The read limits, or <see langword="null"/> for the defaults.</param>
    /// <returns>The client.</returns>
    private IScalewayApi Client(ScalewayLimits? limits = null)
    {
        var endpoint = ScalewayEndpoint.TryCreate(ProviderHarness.Server())!;
        return new ScalewayApiClient(
            new HttpClient(Cloud, disposeHandler: false),
            endpoint,
            Clock,
            Log,
            limits ?? ScalewayLimits.Default);
    }
}
