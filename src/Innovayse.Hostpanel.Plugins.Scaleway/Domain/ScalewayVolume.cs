using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// A volume attached to a server, as far as a terminate needs it.
/// </summary>
/// <param name="Id">The platform's id of the volume, a canonical lower case UUID.</param>
/// <param name="Kind">The API the volume is deleted through.</param>
public sealed record ScalewayVolume(string Id, ScalewayVolumeKind Kind);
