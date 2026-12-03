using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Storage;

/// <summary>
/// Keeps what the plugin remembers about the servers in the host's plugin store. A mark is a key that is present or
/// absent, and the pending volumes are one text, both named by <see cref="ScalewayMarkKeys"/>.
/// </summary>
internal sealed class ScalewayMarkStore : IScalewayMarks
{
    /// <summary>
    /// The plugin-wide store the host provides, scoped to this plugin alone.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// Initializes the store of marks.
    /// </summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public ScalewayMarkStore(IPluginStore store)
    {
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<bool> IsSetAsync(string serverId, ScalewayMark mark, CancellationToken ct)
    {
        return await _store.GetAsync(ScalewayMarkKeys.For(serverId, mark), ct) is not null;
    }

    /// <inheritdoc/>
    public async Task SetAsync(string serverId, ScalewayMark mark, bool present, CancellationToken ct)
    {
        var key = ScalewayMarkKeys.For(serverId, mark);
        if (present)
        {
            await _store.SetAsync(key, ScalewayMarkKeys.SetValue, ct);
        }
        else
        {
            _ = await _store.RemoveAsync(key, ct);
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ScalewayVolume>> GetPendingVolumesAsync(string serverId, CancellationToken ct)
    {
        return ScalewayVolumes.Parse(await _store.GetAsync(ScalewayMarkKeys.ForVolumes(serverId), ct));
    }

    /// <inheritdoc/>
    public async Task SetPendingVolumesAsync(
        string serverId,
        IReadOnlyList<ScalewayVolume> volumes,
        CancellationToken ct)
    {
        var key = ScalewayMarkKeys.ForVolumes(serverId);
        if (volumes.Count == 0)
        {
            _ = await _store.RemoveAsync(key, ct);
            return;
        }

        await _store.SetAsync(key, ScalewayVolumes.Format(volumes), ct);
    }

    /// <inheritdoc/>
    public async Task ClearAsync(string serverId, CancellationToken ct)
    {
        foreach (var mark in Enum.GetValues<ScalewayMark>())
        {
            _ = await _store.RemoveAsync(ScalewayMarkKeys.For(serverId, mark), ct);
        }

        _ = await _store.RemoveAsync(ScalewayMarkKeys.ForVolumes(serverId), ct);
    }
}
