using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// The answer that holds one image.
/// </summary>
/// <param name="Image">The image.</param>
internal sealed record ScalewayImageEnvelopeWire([property: JsonPropertyName("image")] ScalewayImageWire? Image);
