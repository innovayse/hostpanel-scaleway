using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// The capacity of one server type in a zone.
/// </summary>
/// <param name="Availability">The capacity word: <c>available</c>, <c>scarce</c> or <c>shortage</c>.</param>
internal sealed record ScalewayAvailabilityWire(
    [property: JsonPropertyName("availability")] string? Availability);
