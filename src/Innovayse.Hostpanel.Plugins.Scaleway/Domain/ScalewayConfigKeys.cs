namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// The keys of the settings the plugin reads, as written in the <c>settings</c> of <c>plugin.json</c>.
/// </summary>
public static class ScalewayConfigKeys
{
    /// <summary>
    /// The zone new servers are created in and the catalogue is read from, such as <c>fr-par-1</c>.
    /// </summary>
    public const string Zone = "zone";
}
