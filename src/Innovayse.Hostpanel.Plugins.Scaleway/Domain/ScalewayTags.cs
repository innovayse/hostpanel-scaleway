using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// The tags the plugin writes on a server, only when it creates one. The service tag records which Hostpanel service
/// created the server, which is how a retried create tells its own earlier attempt from a server a stranger gave the
/// same name. The key tag is Scaleway's documented way to authorize an SSH public key on one server: the tag
/// <c>AUTHORIZED_KEY=</c> followed by the key with its spaces written as underscores. The plugin never rewrites the
/// tags afterwards, because Scaleway replaces all tags of a server at once; what else it remembers about a server lives
/// in the plugin store (see <see cref="ScalewayMarkKeys"/>).
/// </summary>
public static class ScalewayTags
{
    /// <summary>
    /// The start of the tag that holds the id of the service the server was created for.
    /// </summary>
    public const string ServicePrefix = "hostpanel-service-";

    /// <summary>
    /// The start of the tag that authorizes an SSH public key on the server.
    /// </summary>
    public const string AuthorizedKeyPrefix = "AUTHORIZED_KEY=";

    /// <summary>
    /// The longest key body the plugin accepts, in characters; a 4096 bit RSA key is about 720.
    /// </summary>
    private const int MaxKeyBodyLength = 1024;

    /// <summary>
    /// The key types the plugin accepts.
    /// </summary>
    private static readonly string[] KeyTypes =
    [
        "ssh-ed25519",
        "ssh-rsa",
        "ecdsa-sha2-nistp256",
        "ecdsa-sha2-nistp384",
        "ecdsa-sha2-nistp521",
    ];

    /// <summary>
    /// Builds the tag that records the service a server belongs to.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The tag.</returns>
    public static string ForService(int serviceId)
    {
        return ServicePrefix + serviceId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Tells whether the tags record the service as the one the server was created for.
    /// </summary>
    /// <param name="tags">The tags of a server.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns><see langword="true"/> when the server belongs to the service.</returns>
    public static bool IsOwnedBy(IReadOnlyList<string> tags, int serviceId)
    {
        return tags.Contains(ForService(serviceId), StringComparer.Ordinal);
    }

    /// <summary>
    /// Builds the tag that authorizes an SSH public key. Only the key type and the key body are written; the comment
    /// of the key, which often holds an e-mail address, is left out.
    /// </summary>
    /// <param name="sshPublicKey">The key in OpenSSH form, <c>type body [comment]</c>.</param>
    /// <returns>The tag, or <see langword="null"/> when the text is not one OpenSSH public key on one line.</returns>
    public static string? ForAuthorizedKey(string sshPublicKey)
    {
        var parts = sshPublicKey.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 2 or > 3 || !KeyTypes.Contains(parts[0], StringComparer.Ordinal))
        {
            return null;
        }

        var body = parts[1];
        if (body.Length > MaxKeyBodyLength || !body.All(IsBase64Character))
        {
            return null;
        }

        return AuthorizedKeyPrefix + parts[0] + "_" + body;
    }

    /// <summary>
    /// Tells whether a character belongs to the base64 alphabet, padding included.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for A to Z, a to z, 0 to 9, <c>+</c>, <c>/</c> and <c>=</c>.</returns>
    private static bool IsBase64Character(char character)
    {
        return character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '+' or '/' or '=';
    }
}
