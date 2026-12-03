using Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Application;

/// <summary>
/// The mark an operation writes before it powers a running server off, and the restore that follows it. The platform
/// cannot say that a server used to run, so the plugin sets <see cref="ScalewayMark.WasRunning"/> in its store first.
/// A retry, or a refusal that left the server untouched, finds the mark and brings the server back to the running
/// state, and only then clears the mark, so an interrupted operation never leaves a client's server off for good.
/// </summary>
internal static class ScalewayRunningMark
{
    /// <summary>
    /// Sets the mark of a server that is about to be powered off.
    /// </summary>
    /// <param name="marks">The marks of the servers.</param>
    /// <param name="serverId">The platform's id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the mark is stored.</returns>
    public static Task SetAsync(IScalewayMarks marks, string serverId, CancellationToken ct)
    {
        return marks.SetAsync(serverId, ScalewayMark.WasRunning, true, ct);
    }

    /// <summary>
    /// Brings a server that carries the mark back to the running state and clears the mark. The server is read again,
    /// because the operation that powered it off may have changed it, and a server without the mark is left alone.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="marks">The marks of the servers.</param>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The failure of the first step that was refused, or <see langword="null"/> when the server runs and carries no
    /// mark.
    /// </returns>
    /// <exception cref="ScalewayApiException">
    /// The server is changing state, so it cannot be started yet; the host retries and the retry restores it.
    /// </exception>
    public static async Task<ScalewayFailure?> RestoreAsync(
        IScalewayApi api,
        IScalewayMarks marks,
        ScalewayServerRef server,
        CancellationToken ct)
    {
        if (!await marks.IsSetAsync(server.Id, ScalewayMark.WasRunning, ct))
        {
            return null;
        }

        var read = await api.GetServerAsync(server, ct);
        if (read.Failure is { } missing)
        {
            return missing;
        }

        ScalewayServerAccess.RequireSettled(read.Value);
        if (!read.Value.IsRunning)
        {
            var started = await api.PowerOnAsync(server, ct);
            if (started.Failure is { } notStarted)
            {
                return notStarted;
            }
        }

        await marks.SetAsync(server.Id, ScalewayMark.WasRunning, false, ct);
        return null;
    }
}
