using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// One page of the capacity of the server types of a zone, keyed by the type name.
/// </summary>
/// <param name="Servers">The capacity by type name.</param>
internal sealed record ScalewayAvailabilityListWire(
    [property: JsonPropertyName("servers")] Dictionary<string, ScalewayAvailabilityWire>? Servers);
