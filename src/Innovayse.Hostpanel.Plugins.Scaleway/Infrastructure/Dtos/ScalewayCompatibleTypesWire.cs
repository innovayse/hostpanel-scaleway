using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// The server types a server can be moved to.
/// </summary>
/// <param name="CompatibleTypes">The type names.</param>
internal sealed record ScalewayCompatibleTypesWire(
    [property: JsonPropertyName("compatible_types")] List<string>? CompatibleTypes);
