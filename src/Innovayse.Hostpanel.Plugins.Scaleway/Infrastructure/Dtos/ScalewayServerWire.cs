using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// A server as the Instance API answers it, with the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the server.</param>
/// <param name="Name">The name of the server.</param>
/// <param name="CommercialType">The server type.</param>
/// <param name="State">The state word.</param>
/// <param name="Tags">The tags; <see langword="null"/> when the answer has none.</param>
/// <param name="PublicIps">The public addresses; <see langword="null"/> when the answer has none.</param>
/// <param name="Volumes">The attached volumes by their index; <see langword="null"/> when the answer has none.</param>
internal sealed record ScalewayServerWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("commercial_type")] string? CommercialType,
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("tags")] List<string>? Tags,
    [property: JsonPropertyName("public_ips")] List<ScalewayServerIpWire>? PublicIps,
    [property: JsonPropertyName("volumes")] Dictionary<string, ScalewayServerVolumeWire>? Volumes);
