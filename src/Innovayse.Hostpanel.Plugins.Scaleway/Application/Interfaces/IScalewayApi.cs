using Innovayse.Hostpanel.Plugins.Scaleway.Domain;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one Scaleway project. Every method returns the value, or a clear, final refusal as a
/// <see cref="ScalewayResult"/>; an answer that leaves the outcome unknown (a rate limit, a server error, any other
/// client error, an answer that is too large or too slow, a state change that does not happen in time) is thrown as a
/// <see cref="Domain.Exceptions.ScalewayApiException"/>, as is an unreachable platform. A method that starts a change
/// returns only after the change has happened.
/// </summary>
public interface IScalewayApi
{
    /// <summary>
    /// Reads a server.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server, or <c>NotFound</c> when the zone holds none under the id.</returns>
    Task<ScalewayResult<ScalewayServer>> GetServerAsync(ScalewayServerRef server, CancellationToken ct);

    /// <summary>
    /// Finds the servers of the project that carry a name. The platform filters names by their start, and does not
    /// keep names unique, so there can be several and only exact matches are returned.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="name">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every server whose name equals the text exactly; empty when there is none.</returns>
    Task<ScalewayResult<IReadOnlyList<ScalewayServer>>> FindServersByNameAsync(
        string zone,
        string name,
        CancellationToken ct);

    /// <summary>
    /// Reads one page of the servers of the project in a zone.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="cursor">The cursor of the page, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    Task<ScalewayResult<ScalewayPage<ScalewayServer>>> ListServersAsync(
        string zone,
        string? cursor,
        CancellationToken ct);

    /// <summary>
    /// Lists the server types a zone offers and has capacity for, every type once. A type that has reached its end of
    /// service, or that the zone reports in <c>shortage</c>, is left out.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans; empty when the zone offers none.</returns>
    Task<ScalewayResult<IReadOnlyList<ScalewayPlan>>> ListPlansAsync(string zone, CancellationToken ct);

    /// <summary>
    /// Lists the public images of a zone that are available, every image once.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images.</returns>
    Task<ScalewayResult<IReadOnlyList<ScalewayImage>>> ListImagesAsync(string zone, CancellationToken ct);

    /// <summary>
    /// Reads an image by its id.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="imageId">The id of the image, a canonical UUID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The image, or <c>NotFound</c> when the zone holds none under the id.</returns>
    Task<ScalewayResult<ScalewayImage>> GetImageAsync(string zone, string imageId, CancellationToken ct);

    /// <summary>
    /// Lists the server types a server can be moved to.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The names of the types, or <c>NotFound</c> when the zone holds no such server.</returns>
    Task<ScalewayResult<IReadOnlyList<string>>> ListCompatibleTypesAsync(
        ScalewayServerRef server,
        CancellationToken ct);

    /// <summary>
    /// Creates a server. Scaleway creates a server powered off; the caller powers it on.
    /// </summary>
    /// <param name="server">What to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server as the platform created it, or the refusal.</returns>
    Task<ScalewayResult<ScalewayServer>> CreateServerAsync(ScalewayNewServer server, CancellationToken ct);

    /// <summary>
    /// Powers a server on and waits until it runs.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server as it was when it ran, or the refusal.</returns>
    Task<ScalewayResult<ScalewayServer>> PowerOnAsync(ScalewayServerRef server, CancellationToken ct);

    /// <summary>
    /// Powers a server off, releasing its hypervisor slot, and waits until it is stopped.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<ScalewayResult> PowerOffAsync(ScalewayServerRef server, CancellationToken ct);

    /// <summary>
    /// Restarts a server. The platform reports no state that is certain to be seen during a restart, so there is
    /// nothing to wait for.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<ScalewayResult> RebootAsync(ScalewayServerRef server, CancellationToken ct);

    /// <summary>
    /// Moves a powered off server to another server type.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="commercialType">The new server type.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<ScalewayResult> ChangeTypeAsync(ScalewayServerRef server, string commercialType, CancellationToken ct);

    /// <summary>
    /// Deletes a powered off server and waits until the platform no longer holds it. Its volumes are not deleted with
    /// it.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the zone holds no such server.</returns>
    Task<ScalewayResult> DeleteServerAsync(ScalewayServerRef server, CancellationToken ct);

    /// <summary>
    /// Deletes a volume that is no longer attached to a server.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="volume">The volume.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the zone holds no such volume.</returns>
    Task<ScalewayResult> DeleteVolumeAsync(string zone, ScalewayVolume volume, CancellationToken ct);
}
