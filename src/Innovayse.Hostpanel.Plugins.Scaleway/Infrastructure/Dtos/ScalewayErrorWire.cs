using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// An error answer of Scaleway. Only the type is read; the message can echo what the caller sent and is never read.
/// </summary>
/// <param name="Type">The error type, such as <c>not_found</c> or <c>quotas_exceeded</c>.</param>
internal sealed record ScalewayErrorWire([property: JsonPropertyName("type")] string? Type);
