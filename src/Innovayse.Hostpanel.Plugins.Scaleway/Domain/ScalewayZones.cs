using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// The rule for a Scaleway zone id, such as <c>fr-par-1</c>: a two letter country, a hyphen, a three letter city, a
/// hyphen and one digit from 1 to 9, all lower case. The plugin checks the form only; a zone Scaleway does not have is
/// answered by the platform. A zone goes into an address, so nothing else is accepted.
/// </summary>
public static class ScalewayZones
{
    /// <summary>
    /// The length of a zone id.
    /// </summary>
    public const int Length = 8;

    /// <summary>
    /// Tells whether a text is a zone id.
    /// </summary>
    /// <param name="zone">The text, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text has the form of a zone id.</returns>
    public static bool IsValid([NotNullWhen(true)] string? zone)
    {
        return zone is { Length: Length }
            && IsLetter(zone[0])
            && IsLetter(zone[1])
            && zone[2] == '-'
            && IsLetter(zone[3])
            && IsLetter(zone[4])
            && IsLetter(zone[5])
            && zone[6] == '-'
            && zone[7] is >= '1' and <= '9';
    }

    /// <summary>
    /// Tells whether a character is a lower case letter.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a to z.</returns>
    private static bool IsLetter(char character)
    {
        return character is >= 'a' and <= 'z';
    }
}
