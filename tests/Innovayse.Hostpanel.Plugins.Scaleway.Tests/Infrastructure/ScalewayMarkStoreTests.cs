using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Storage;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Infrastructure;

/// <summary>
/// The marks and pending volumes of the servers in the host's plugin store.
/// </summary>
public sealed class ScalewayMarkStoreTests
{
    /// <summary>
    /// One server id.
    /// </summary>
    private const string First = "11111111-0000-4000-8000-000000000001";

    /// <summary>
    /// Another server id.
    /// </summary>
    private const string Second = "11111111-0000-4000-8000-000000000002";

    /// <summary>
    /// Gets the store the marks are kept in.
    /// </summary>
    private InMemoryPluginStore Backing { get; } = new();

    /// <summary>
    /// A mark that was never set is absent.
    /// </summary>
    [Fact]
    public async Task IsSet_NeverSet_IsFalse()
    {
        Assert.False(await Marks().IsSetAsync(First, ScalewayMark.Suspended, CancellationToken.None));
    }

    /// <summary>
    /// Setting a mark twice keeps one key; clearing it removes it and leaves the other mark and server alone.
    /// </summary>
    [Fact]
    public async Task SetAndClear_TouchOnlyTheOneMark()
    {
        var marks = Marks();
        await marks.SetAsync(First, ScalewayMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(First, ScalewayMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(First, ScalewayMark.WasRunning, true, CancellationToken.None);
        await marks.SetAsync(Second, ScalewayMark.Suspended, true, CancellationToken.None);

        await marks.SetAsync(First, ScalewayMark.Suspended, false, CancellationToken.None);
        await marks.SetAsync(First, ScalewayMark.Suspended, false, CancellationToken.None);

        Assert.False(await marks.IsSetAsync(First, ScalewayMark.Suspended, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(First, ScalewayMark.WasRunning, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(Second, ScalewayMark.Suspended, CancellationToken.None));
    }

    /// <summary>
    /// The pending volumes are read back as they were written, and an empty list removes the key.
    /// </summary>
    [Fact]
    public async Task PendingVolumes_RoundTripAndClearOnEmpty()
    {
        var marks = Marks();
        var volumes = new[]
        {
            new ScalewayVolume("bbbbbbbb-0000-4000-8000-000000000001", ScalewayVolumeKind.Instance),
            new ScalewayVolume("bbbbbbbb-0000-4000-8000-000000000002", ScalewayVolumeKind.Block),
        };

        await marks.SetPendingVolumesAsync(First, volumes, CancellationToken.None);
        var read = await marks.GetPendingVolumesAsync(First, CancellationToken.None);
        await marks.SetPendingVolumesAsync(First, [], CancellationToken.None);

        Assert.Equal(volumes, read.ToArray());
        Assert.Null(await Backing.GetAsync(ScalewayMarkKeys.ForVolumes(First), CancellationToken.None));
    }

    /// <summary>
    /// Clearing a server removes its marks and pending volumes, and nothing of another server.
    /// </summary>
    [Fact]
    public async Task Clear_RemovesEverythingOfTheServerOnly()
    {
        var marks = Marks();
        await marks.SetAsync(First, ScalewayMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(First, ScalewayMark.WasRunning, true, CancellationToken.None);
        await marks.SetPendingVolumesAsync(
            First,
            [new ScalewayVolume("bbbbbbbb-0000-4000-8000-000000000001", ScalewayVolumeKind.Instance)],
            CancellationToken.None);
        await marks.SetAsync(Second, ScalewayMark.Suspended, true, CancellationToken.None);

        await marks.ClearAsync(First, CancellationToken.None);

        Assert.False(await marks.IsSetAsync(First, ScalewayMark.Suspended, CancellationToken.None));
        Assert.False(await marks.IsSetAsync(First, ScalewayMark.WasRunning, CancellationToken.None));
        Assert.Empty(await marks.GetPendingVolumesAsync(First, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(Second, ScalewayMark.Suspended, CancellationToken.None));
    }

    /// <summary>
    /// Builds the store of marks under test.
    /// </summary>
    /// <returns>The store.</returns>
    private ScalewayMarkStore Marks()
    {
        return new ScalewayMarkStore(Backing);
    }
}
