namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// Where a server lives: Scaleway addresses a server by its zone and its id, so the provisioning reference holds both,
/// and a later change of the zone setting never loses a server created before it.
/// </summary>
/// <param name="Zone">The zone, which passed <see cref="ScalewayZones.IsValid"/>.</param>
/// <param name="Id">The platform's id of the server, which passed <see cref="ScalewayIds.IsValid"/>.</param>
public sealed record ScalewayServerRef(string Zone, string Id);
