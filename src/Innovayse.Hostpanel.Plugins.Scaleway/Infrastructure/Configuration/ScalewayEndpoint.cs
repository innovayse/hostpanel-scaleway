using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Configuration;

/// <summary>
/// Where the Scaleway API answers, the secret key the plugin signs its requests with and the project it works in. The
/// API has one address, <see cref="ScalewayConnectionDefaults.Host"/> over HTTPS on port
/// <see cref="ScalewayConnectionDefaults.Port"/>, and the plugin sends a key nowhere else: a server record that names
/// another host or port gets no endpoint, so a saved record can never steer the key to a stranger. The key goes only in
/// the <c>X-Auth-Token</c> header, never in an address, and never appears in <see cref="ToString"/>. A server saved
/// without SSL gets no endpoint either, so the key can never travel in clear text.
/// </summary>
public sealed class ScalewayEndpoint
{
    /// <summary>
    /// The header Scaleway reads the secret key from.
    /// </summary>
    public const string AuthHeader = "X-Auth-Token";

    /// <summary>
    /// The separator between two query arguments.
    /// </summary>
    private const string ArgumentSeparator = "&";

    /// <summary>
    /// The separator between the name and the value of a query argument.
    /// </summary>
    private const string ValueSeparator = "=";

    /// <summary>
    /// The address of the API: the one host, HTTPS, the standard port.
    /// </summary>
    private static readonly Uri ApiAddress =
        new UriBuilder(Uri.UriSchemeHttps, ScalewayConnectionDefaults.Host, ScalewayConnectionDefaults.Port).Uri;

    /// <summary>
    /// The secret key, kept private so only the header builder can read it.
    /// </summary>
    private readonly string _secretKey;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="secretKey">The secret key.</param>
    /// <param name="projectId">The project id.</param>
    private ScalewayEndpoint(string secretKey, string projectId)
    {
        _secretKey = secretKey;
        ProjectId = projectId;
    }

    /// <summary>
    /// Gets the address of the API, ending at its root.
    /// </summary>
    public Uri BaseAddress => ApiAddress;

    /// <summary>
    /// Gets the id of the project every server is created and listed in; not a secret.
    /// </summary>
    public string ProjectId { get; }

    /// <summary>
    /// Builds the endpoint of a server the host saved.
    /// </summary>
    /// <param name="server">
    /// The server: host name, optional port, the SSL setting, the secret key as the API token and the project id as
    /// the account id.
    /// </param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when there is no key, the key holds a space or a control character, the
    /// project id is not a canonical UUID, the server is not saved with SSL, or the host name or the port is not the
    /// API's.
    /// </returns>
    public static ScalewayEndpoint? TryCreate(PanelServerConnection server)
    {
        var key = server.ApiToken;
        if (!server.UseSsl || string.IsNullOrWhiteSpace(key) || key.Any(IsUnsafeInHeader))
        {
            return null;
        }

        var project = server.AccountId?.Trim();
        if (!ScalewayIds.IsValid(project))
        {
            return null;
        }

        return IsApiServer(server) ? new ScalewayEndpoint(key, project) : null;
    }

    /// <summary>
    /// Builds the address of a call.
    /// </summary>
    /// <param name="path">The absolute path, such as <c>/instance/v1/zones/fr-par-1/servers</c>.</param>
    /// <param name="query">The query arguments, holding every name and value in clear text.</param>
    /// <returns>The absolute address with the arguments escaped.</returns>
    public Uri Resolve(string path, IEnumerable<KeyValuePair<string, string>> query)
    {
        var text = string.Join(
            ArgumentSeparator,
            query.Select(pair => Uri.EscapeDataString(pair.Key) + ValueSeparator + Uri.EscapeDataString(pair.Value)));
        return new UriBuilder(BaseAddress) { Path = path, Query = text }.Uri;
    }

    /// <summary>
    /// Reads the secret key for the authentication header of a request.
    /// </summary>
    /// <returns>The key; a secret.</returns>
    public string SecretKey()
    {
        return _secretKey;
    }

    /// <summary>
    /// Describes the endpoint without its key, so a log line or a failed assertion cannot leak it.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"ScalewayEndpoint {{ BaseAddress = {BaseAddress}, ProjectId = {ProjectId}, SecretKey = *** }}";
    }

    /// <summary>
    /// Tells whether a saved server names the API: its host name, and no port or the standard one.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns><see langword="true"/> when requests to the server would reach the API and nothing else.</returns>
    private static bool IsApiServer(PanelServerConnection server)
    {
        var host = server.Hostname;
        var isApiHost = string.Equals(host, ScalewayConnectionDefaults.Host, StringComparison.OrdinalIgnoreCase);
        return isApiHost && (server.Port is null || server.Port == ScalewayConnectionDefaults.Port);
    }

    /// <summary>
    /// Tells whether a character of a key would break a header: a space or a control character.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a space or a control character.</returns>
    private static bool IsUnsafeInHeader(char character)
    {
        return char.IsWhiteSpace(character) || char.IsControl(character);
    }
}
