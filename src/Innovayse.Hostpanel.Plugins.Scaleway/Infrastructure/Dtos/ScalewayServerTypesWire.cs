using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// One page of the server types of a zone, keyed by the type name.
/// </summary>
/// <param name="Servers">The types by name.</param>
internal sealed record ScalewayServerTypesWire(
    [property: JsonPropertyName("servers")] Dictionary<string, ScalewayServerTypeWire>? Servers);
