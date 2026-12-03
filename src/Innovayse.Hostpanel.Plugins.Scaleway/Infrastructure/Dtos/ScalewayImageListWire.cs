using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// One page of images.
/// </summary>
/// <param name="Images">The images on the page.</param>
internal sealed record ScalewayImageListWire([property: JsonPropertyName("images")] List<ScalewayImageWire>? Images);
