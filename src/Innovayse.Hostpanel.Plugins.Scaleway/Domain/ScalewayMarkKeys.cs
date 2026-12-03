using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// Names the keys of the plugin store that hold what the plugin remembers about a server: its marks, and the volumes a
/// terminate still has to delete. A key is 1 to 200 characters of letters, digits, <c>.</c>, <c>-</c>, <c>_</c> and
/// <c>:</c>, which these keys keep to.
/// </summary>
public static class ScalewayMarkKeys
{
    /// <summary>
    /// The start of every key; the store is the plugin's own, so no plugin id is needed.
    /// </summary>
    public const string Prefix = "server:";

    /// <summary>
    /// The value stored under a key whose mark is set. The mark is the key's presence, so the text only has to be
    /// non empty.
    /// </summary>
    public const string SetValue = "1";

    /// <summary>
    /// The word of the suspended mark in a key.
    /// </summary>
    private const string SuspendedWord = "suspended";

    /// <summary>
    /// The word of the was running mark in a key.
    /// </summary>
    private const string WasRunningWord = "was-running";

    /// <summary>
    /// The word of the key that lists the volumes a terminate still has to delete.
    /// </summary>
    private const string VolumesWord = "volumes";

    /// <summary>
    /// Builds the key that holds one mark of one server. Scaleway server ids are UUIDs, unique across zones and
    /// accounts, so the id alone tells servers apart.
    /// </summary>
    /// <param name="serverId">The platform's id of the server, a canonical UUID.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>The key.</returns>
    /// <exception cref="InvalidOperationException">The mark is a value this code does not handle.</exception>
    public static string For(string serverId, ScalewayMark mark)
    {
        var word = mark switch
        {
            ScalewayMark.Suspended => SuspendedWord,
            ScalewayMark.WasRunning => WasRunningWord,
            _ => throw new InvalidOperationException("The mark is a value this code does not handle."),
        };
        return Prefix + serverId + ":" + word;
    }

    /// <summary>
    /// Builds the key that lists the volumes a terminate of a server still has to delete.
    /// </summary>
    /// <param name="serverId">The platform's id of the server, a canonical UUID.</param>
    /// <returns>The key.</returns>
    public static string ForVolumes(string serverId)
    {
        return Prefix + serverId + ":" + VolumesWord;
    }
}
