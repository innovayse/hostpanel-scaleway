using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// The body of a create. No volume is named, so the platform gives the server the root volume of the image; a public
/// IPv4 address is asked for with <c>dynamic_ip_required</c>.
/// </summary>
/// <param name="Name">The name of the server.</param>
/// <param name="CommercialType">The server type.</param>
/// <param name="Image">The id of the image.</param>
/// <param name="Project">The id of the project.</param>
/// <param name="Tags">The tags: the service tag, and the key tag when there is a key.</param>
/// <param name="DynamicIpRequired">Whether the platform attaches a public IPv4 address; always true.</param>
internal sealed record ScalewayCreateServerWire(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("commercial_type")] string CommercialType,
    [property: JsonPropertyName("image")] string Image,
    [property: JsonPropertyName("project")] string Project,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("dynamic_ip_required")] bool DynamicIpRequired);
