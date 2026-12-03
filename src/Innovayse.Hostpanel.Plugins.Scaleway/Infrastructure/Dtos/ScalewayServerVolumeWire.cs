using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// One volume attached to a server, or the root volume of an image.
/// </summary>
/// <param name="Id">The id of the volume.</param>
/// <param name="VolumeType">The volume type word, such as <c>l_ssd</c> or <c>sbs_volume</c>.</param>
internal sealed record ScalewayServerVolumeWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("volume_type")] string? VolumeType);
