using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// The body of a server action.
/// </summary>
/// <param name="Action">The action word: <c>poweron</c>, <c>poweroff</c> or <c>reboot</c>.</param>
internal sealed record ScalewayActionWire([property: JsonPropertyName("action")] string Action);
