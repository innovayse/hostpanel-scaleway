using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// One page of servers.
/// </summary>
/// <param name="Servers">The servers on the page.</param>
internal sealed record ScalewayServerListWire(
    [property: JsonPropertyName("servers")] List<ScalewayServerWire>? Servers);
