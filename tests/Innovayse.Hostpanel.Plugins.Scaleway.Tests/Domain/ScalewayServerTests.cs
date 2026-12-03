using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Domain;

/// <summary>
/// The state words, the power states, the volume words, the mark keys and the paging cursor.
/// </summary>
public sealed class ScalewayServerTests
{
    /// <summary>
    /// The documented state words are read exactly; anything else is unknown.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The state.</param>
    [Theory]
    [InlineData("running", ScalewayServerState.Running)]
    [InlineData("stopped", ScalewayServerState.Stopped)]
    [InlineData("stopped in place", ScalewayServerState.StoppedInPlace)]
    [InlineData("starting", ScalewayServerState.Starting)]
    [InlineData("stopping", ScalewayServerState.Stopping)]
    [InlineData("locked", ScalewayServerState.Locked)]
    [InlineData("Running", ScalewayServerState.Unknown)]
    [InlineData("2", ScalewayServerState.Unknown)]
    [InlineData(null, ScalewayServerState.Unknown)]
    public void States_AreReadExactly(string? word, ScalewayServerState expected)
    {
        Assert.Equal(expected, ScalewayServerStates.Parse(word));
    }

    /// <summary>
    /// Only a running or a stopped server is settled, and the power state follows the state and the suspension.
    /// </summary>
    [Fact]
    public void PowerState_FollowsTheStateAndTheSuspension()
    {
        Assert.Equal(VirtualServerPowerState.Running, Server(ScalewayServerState.Running).PowerStateWhen(false));
        Assert.Equal(VirtualServerPowerState.Stopped, Server(ScalewayServerState.StoppedInPlace).PowerStateWhen(false));
        Assert.Equal(VirtualServerPowerState.Suspended, Server(ScalewayServerState.Stopped).PowerStateWhen(true));
        Assert.Null(Server(ScalewayServerState.Starting).PowerStateWhen(false));
        Assert.False(Server(ScalewayServerState.Locked).IsSettled);
        Assert.True(Server(ScalewayServerState.StoppedInPlace).IsSettled);
    }

    /// <summary>
    /// The volume words map to the API they are deleted through; an unknown word maps to none.
    /// </summary>
    [Fact]
    public void VolumeWords_MapToTheirApi()
    {
        Assert.Equal(ScalewayVolumeKind.Instance, ScalewayVolumes.KindOf("l_ssd"));
        Assert.Equal(ScalewayVolumeKind.Instance, ScalewayVolumes.KindOf("scratch"));
        Assert.Equal(ScalewayVolumeKind.Instance, ScalewayVolumes.KindOf("b_ssd"));
        Assert.Equal(ScalewayVolumeKind.Block, ScalewayVolumes.KindOf("sbs_volume"));
        Assert.Null(ScalewayVolumes.KindOf("sbs_snapshot"));
        Assert.Null(ScalewayVolumes.KindOf(null));
    }

    /// <summary>
    /// The stored list of volumes reads back as written, and an entry the plugin never writes is left out.
    /// </summary>
    [Fact]
    public void VolumeList_RoundTripsAndIgnoresForeignEntries()
    {
        var volumes = new[]
        {
            new ScalewayVolume("bbbbbbbb-0000-4000-8000-000000000001", ScalewayVolumeKind.Instance),
            new ScalewayVolume("bbbbbbbb-0000-4000-8000-000000000002", ScalewayVolumeKind.Block),
        };

        var text = ScalewayVolumes.Format(volumes);

        Assert.Equal(volumes, ScalewayVolumes.Parse(text).ToArray());
        Assert.Equal(volumes, ScalewayVolumes.Parse(text + ";x:../etc;b:not-a-uuid").ToArray());
        Assert.Empty(ScalewayVolumes.Parse(null));
    }

    /// <summary>
    /// The mark keys keep to the characters the plugin store allows and tell servers and marks apart.
    /// </summary>
    [Fact]
    public void MarkKeys_AreDistinctAndWellFormed()
    {
        const string id = "11111111-2222-4333-8444-555555555555";
        var keys = new[]
        {
            ScalewayMarkKeys.For(id, ScalewayMark.Suspended),
            ScalewayMarkKeys.For(id, ScalewayMark.WasRunning),
            ScalewayMarkKeys.ForVolumes(id),
        };

        Assert.Equal(3, keys.Distinct(StringComparer.Ordinal).Count());
        Assert.All(keys, key => Assert.Matches("^[A-Za-z0-9.:_-]{1,200}$", key));
    }

    /// <summary>
    /// A full page has a next cursor, a short page or the last followed page has none, and only canonical page
    /// numbers are cursors.
    /// </summary>
    [Fact]
    public void Paging_CursorFollowsTheFullPages()
    {
        Assert.Equal("2", ScalewayPaging.NextCursor(1, ScalewayPaging.PageSize));
        Assert.Null(ScalewayPaging.NextCursor(1, ScalewayPaging.PageSize - 1));
        Assert.Null(ScalewayPaging.NextCursor(ScalewayPaging.MaxPages, ScalewayPaging.PageSize));
        Assert.True(ScalewayPaging.IsValidCursor("2"));
        Assert.False(ScalewayPaging.IsValidCursor("02"));
        Assert.False(ScalewayPaging.IsValidCursor("0"));
        Assert.False(ScalewayPaging.IsValidCursor("-1"));
    }

    /// <summary>
    /// Builds a server in a state.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The server.</returns>
    private static ScalewayServer Server(ScalewayServerState state)
    {
        return new ScalewayServer(
            new ScalewayServerRef("fr-par-1", "11111111-2222-4333-8444-555555555555"),
            "web-0142",
            "DEV1-S",
            state,
            [],
            null,
            null,
            []);
    }
}
