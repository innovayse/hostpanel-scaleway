namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// Reads and writes the provisioning reference of a server: its zone and its id joined by a slash, such as
/// <c>fr-par-1/11111111-2222-4333-8444-555555555555</c>. Only that form is accepted, so a reference can never carry
/// anything else into a path.
/// </summary>
public static class ScalewayReferences
{
    /// <summary>
    /// The separator between the zone and the id.
    /// </summary>
    private const char Separator = '/';

    /// <summary>
    /// Reads a reference.
    /// </summary>
    /// <param name="reference">The reference the host stored, or <see langword="null"/> when it has none.</param>
    /// <param name="server">The zone and the id when the reference is one the plugin issued.</param>
    /// <returns><see langword="true"/> when the reference is a valid zone, a slash and a canonical id.</returns>
    public static bool TryParse(string? reference, out ScalewayServerRef server)
    {
        server = new ScalewayServerRef(string.Empty, string.Empty);
        var parts = reference?.Split(Separator);
        if (parts is not [var zone, var id] || !ScalewayZones.IsValid(zone) || !ScalewayIds.IsValid(id))
        {
            return false;
        }

        server = new ScalewayServerRef(zone, id);
        return true;
    }

    /// <summary>
    /// Writes the reference of a server.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <returns>The reference.</returns>
    public static string Format(ScalewayServerRef server)
    {
        return server.Zone + Separator + server.Id;
    }
}
