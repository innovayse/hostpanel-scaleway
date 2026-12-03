using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;

/// <summary>
/// What the plugin keeps about a server outside Scaleway: that the host suspended it, that an operation powered it off
/// and has yet to power it on again, and the volumes a terminate still has to delete after the server itself is gone.
/// They live in the host's plugin store, which only this plugin writes, so nothing else can replace them. A store that
/// cannot be reached throws, so the host retries.
/// </summary>
public interface IScalewayMarks
{
    /// <summary>
    /// Tells whether a mark is set on a server.
    /// </summary>
    /// <param name="serverId">The platform's id of the server.</param>
    /// <param name="mark">The mark.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the mark is set.</returns>
    Task<bool> IsSetAsync(string serverId, ScalewayMark mark, CancellationToken ct);

    /// <summary>
    /// Sets or clears a mark. Setting a mark that is set, and clearing one that is not, change nothing.
    /// </summary>
    /// <param name="serverId">The platform's id of the server.</param>
    /// <param name="mark">The mark.</param>
    /// <param name="present"><see langword="true"/> to set the mark, <see langword="false"/> to clear it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the new state.</returns>
    Task SetAsync(string serverId, ScalewayMark mark, bool present, CancellationToken ct);

    /// <summary>
    /// Reads the volumes a terminate of a server still has to delete.
    /// </summary>
    /// <param name="serverId">The platform's id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The volumes; empty when none is pending.</returns>
    Task<IReadOnlyList<ScalewayVolume>> GetPendingVolumesAsync(string serverId, CancellationToken ct);

    /// <summary>
    /// Records the volumes a terminate of a server has to delete once the server is gone.
    /// </summary>
    /// <param name="serverId">The platform's id of the server.</param>
    /// <param name="volumes">The volumes.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the list.</returns>
    Task SetPendingVolumesAsync(string serverId, IReadOnlyList<ScalewayVolume> volumes, CancellationToken ct);

    /// <summary>
    /// Clears everything kept about a server, for a server that has been deleted with its volumes.
    /// </summary>
    /// <param name="serverId">The platform's id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds nothing of the server.</returns>
    Task ClearAsync(string serverId, CancellationToken ct);
}
