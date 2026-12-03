namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

/// <summary>
/// The <c>state</c> of a Scaleway Instance, read from its exact word by <see cref="ScalewayServerStates.Parse"/>. The
/// values start at 1 and are never renumbered.
/// </summary>
public enum ScalewayServerState
{
    /// <summary>
    /// A word the plugin does not know; the server is treated as changing, so nothing acts on it.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// <c>running</c>: the server is powered on.
    /// </summary>
    Running = 2,

    /// <summary>
    /// <c>stopped</c>: the server is powered off and its slot on the hypervisor is released.
    /// </summary>
    Stopped = 3,

    /// <summary>
    /// <c>stopped in place</c>: the server is powered off and keeps its slot on the hypervisor.
    /// </summary>
    StoppedInPlace = 4,

    /// <summary>
    /// <c>starting</c>: the server is being powered on.
    /// </summary>
    Starting = 5,

    /// <summary>
    /// <c>stopping</c>: the server is being powered off.
    /// </summary>
    Stopping = 6,

    /// <summary>
    /// <c>locked</c>: Scaleway holds the server; no action is allowed on it.
    /// </summary>
    Locked = 7,
}
