namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

/// <summary>
/// The facts the plugin keeps about a server in the host's plugin store, because Scaleway has no field for them and
/// a server tag is replaced as a whole, so one written by someone else can be lost. The values are fixed.
/// </summary>
public enum ScalewayMark
{
    /// <summary>
    /// The host suspended the server: it is shut down and a client may neither start nor change it.
    /// </summary>
    Suspended = 1,

    /// <summary>
    /// The server was running when an operation powered it off, and has yet to be powered on again.
    /// </summary>
    WasRunning = 2,
}
