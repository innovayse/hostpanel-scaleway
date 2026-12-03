namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

/// <summary>
/// One request the plugin sent to the fake Scaleway, captured for assertions.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Scheme">The scheme of the address, <c>https</c> or <c>http</c>.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="Port">The port the request was addressed to.</param>
/// <param name="Path">The absolute path.</param>
/// <param name="RawQuery">The query exactly as sent.</param>
/// <param name="Query">The query arguments, names and values decoded.</param>
/// <param name="Body">The JSON body as sent; empty when there was none.</param>
/// <param name="AuthToken">The <c>X-Auth-Token</c> header as sent; empty when the request carried none.</param>
/// <param name="HasAuthorization">Whether the request carried an <c>Authorization</c> header.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Scheme,
    string Host,
    int Port,
    string Path,
    string RawQuery,
    IReadOnlyDictionary<string, string> Query,
    string Body,
    string AuthToken,
    bool HasAuthorization);
