using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// Reads the <c>state</c> words of a Scaleway Instance, as the Instance API documents them. A word is matched by its
/// exact text; anything else is <see cref="ScalewayServerState.Unknown"/>.
/// </summary>
public static class ScalewayServerStates
{
    /// <summary>
    /// The word for a powered on server.
    /// </summary>
    public const string Running = "running";

    /// <summary>
    /// The word for a powered off server whose hypervisor slot is released.
    /// </summary>
    public const string Stopped = "stopped";

    /// <summary>
    /// The word for a powered off server that keeps its hypervisor slot.
    /// </summary>
    public const string StoppedInPlace = "stopped in place";

    /// <summary>
    /// The word for a server that is being powered on.
    /// </summary>
    public const string Starting = "starting";

    /// <summary>
    /// The word for a server that is being powered off.
    /// </summary>
    public const string Stopping = "stopping";

    /// <summary>
    /// The word for a server the platform holds.
    /// </summary>
    public const string Locked = "locked";

    /// <summary>
    /// Reads a state word.
    /// </summary>
    /// <param name="word">The word the platform answered, or <see langword="null"/>.</param>
    /// <returns>The state; <see cref="ScalewayServerState.Unknown"/> for any other text.</returns>
    public static ScalewayServerState Parse(string? word)
    {
        return word switch
        {
            Running => ScalewayServerState.Running,
            Stopped => ScalewayServerState.Stopped,
            StoppedInPlace => ScalewayServerState.StoppedInPlace,
            Starting => ScalewayServerState.Starting,
            Stopping => ScalewayServerState.Stopping,
            Locked => ScalewayServerState.Locked,
            _ => ScalewayServerState.Unknown,
        };
    }
}
