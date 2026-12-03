using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// The body of an update that moves a stopped server to another type.
/// </summary>
/// <param name="CommercialType">The new server type.</param>
internal sealed record ScalewayChangeTypeWire(
    [property: JsonPropertyName("commercial_type")] string CommercialType);
