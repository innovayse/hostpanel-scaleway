namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

/// <summary>
/// Which API a volume of a server is deleted through. Deleting a server does not delete its volumes, so a terminate
/// deletes each one itself. The values start at 1 and are never renumbered.
/// </summary>
public enum ScalewayVolumeKind
{
    /// <summary>
    /// A volume of the Instance API (<c>l_ssd</c>, <c>scratch</c> or the older <c>b_ssd</c>), deleted at
    /// <c>/instance/v1/zones/{zone}/volumes/{id}</c>.
    /// </summary>
    Instance = 1,

    /// <summary>
    /// A Block Storage volume (<c>sbs_volume</c>), deleted at <c>/block/v1/zones/{zone}/volumes/{id}</c>.
    /// </summary>
    Block = 2,
}
