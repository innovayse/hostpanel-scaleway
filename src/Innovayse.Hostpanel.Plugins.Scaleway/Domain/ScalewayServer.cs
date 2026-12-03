using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// A Scaleway Instance as the plugin sees it.
/// </summary>
/// <param name="Location">The zone and the id of the server.</param>
/// <param name="Name">The name of the server.</param>
/// <param name="CommercialType">The server type, such as <c>DEV1-S</c>, which is the plan.</param>
/// <param name="State">The power state.</param>
/// <param name="Tags">The tags of the server.</param>
/// <param name="Ipv4Address">The first public IPv4 address, or <see langword="null"/> when there is none yet.</param>
/// <param name="Ipv6Address">The first public IPv6 address, or <see langword="null"/> when there is none.</param>
/// <param name="Volumes">
/// The volumes attached to the server, or <see langword="null"/> when one has a type the plugin cannot delete.
/// </param>
public sealed record ScalewayServer(
    ScalewayServerRef Location,
    string Name,
    string CommercialType,
    ScalewayServerState State,
    IReadOnlyList<string> Tags,
    string? Ipv4Address,
    string? Ipv6Address,
    IReadOnlyList<ScalewayVolume>? Volumes)
{
    /// <summary>
    /// Gets the provisioning reference of the server.
    /// </summary>
    public string Reference => ScalewayReferences.Format(Location);

    /// <summary>
    /// Gets a value indicating whether the server is powered on.
    /// </summary>
    public bool IsRunning => State == ScalewayServerState.Running;

    /// <summary>
    /// Gets a value indicating whether the server is powered off, with or without its hypervisor slot.
    /// </summary>
    public bool IsPoweredOff => State is ScalewayServerState.Stopped or ScalewayServerState.StoppedInPlace;

    /// <summary>
    /// Gets a value indicating whether the server is in no change of state, the only condition the plugin acts on.
    /// </summary>
    public bool IsSettled => IsRunning || IsPoweredOff;

    /// <summary>
    /// Tells the power state the host shows.
    /// </summary>
    /// <param name="suspended">Whether the host suspended the server.</param>
    /// <returns>The power state; <see langword="null"/> while the server is changing or its state is unknown.</returns>
    public VirtualServerPowerState? PowerStateWhen(bool suspended)
    {
        if (suspended)
        {
            return VirtualServerPowerState.Suspended;
        }

        return State switch
        {
            ScalewayServerState.Running => VirtualServerPowerState.Running,
            ScalewayServerState.Stopped or ScalewayServerState.StoppedInPlace => VirtualServerPowerState.Stopped,
            _ => null,
        };
    }
}
