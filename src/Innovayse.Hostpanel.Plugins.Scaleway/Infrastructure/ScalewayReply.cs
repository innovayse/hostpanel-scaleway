using System.Net;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure;

/// <summary>
/// The successful answer to a call, read completely within the limits.
/// </summary>
/// <param name="Status">The HTTP status, always a success.</param>
/// <param name="Text">The body; empty for an answer without one.</param>
internal sealed record ScalewayReply(HttpStatusCode Status, string Text);
