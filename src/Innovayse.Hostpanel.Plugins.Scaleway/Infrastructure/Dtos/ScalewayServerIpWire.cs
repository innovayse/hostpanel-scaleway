using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// One public address of a server.
/// </summary>
/// <param name="Address">The address, or <see langword="null"/> while it is being assigned.</param>
/// <param name="Family">The family word, <c>inet</c> or <c>inet6</c>.</param>
internal sealed record ScalewayServerIpWire(
    [property: JsonPropertyName("address")] string? Address,
    [property: JsonPropertyName("family")] string? Family);
