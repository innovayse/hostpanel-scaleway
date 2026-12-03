using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// An image as the Instance API answers it, with the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the image.</param>
/// <param name="Name">The name of the image.</param>
/// <param name="Arch">The processor architecture.</param>
/// <param name="State">The state word.</param>
/// <param name="RootVolume">The root volume the image installs.</param>
internal sealed record ScalewayImageWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("arch")] string? Arch,
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("root_volume")] ScalewayServerVolumeWire? RootVolume);
