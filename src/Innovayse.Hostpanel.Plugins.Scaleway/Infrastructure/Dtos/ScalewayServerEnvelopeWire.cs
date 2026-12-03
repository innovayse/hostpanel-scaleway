using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// The answer that holds one server: a read, a create and an update.
/// </summary>
/// <param name="Server">The server.</param>
internal sealed record ScalewayServerEnvelopeWire([property: JsonPropertyName("server")] ScalewayServerWire? Server);
