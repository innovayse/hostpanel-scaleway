namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// Where the Scaleway API answers. There is one address, and the plugin sends the secret key nowhere else.
/// </summary>
public static class ScalewayConnectionDefaults
{
    /// <summary>
    /// The host name of the Scaleway API, the only host the plugin talks to.
    /// </summary>
    public const string Host = "api.scaleway.com";

    /// <summary>
    /// The port the API answers on, the standard HTTPS port.
    /// </summary>
    public const int Port = 443;
}
