using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// The bounds of the local storage of a server type, in bytes; both are zero for a type without local storage.
/// </summary>
/// <param name="MinSize">The least local storage.</param>
/// <param name="MaxSize">The most local storage.</param>
internal sealed record ScalewayVolumeConstraintWire(
    [property: JsonPropertyName("min_size")] long MinSize,
    [property: JsonPropertyName("max_size")] long MaxSize);
