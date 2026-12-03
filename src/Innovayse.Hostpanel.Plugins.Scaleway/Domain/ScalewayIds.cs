using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// The rule for the ids Scaleway gives a server, a volume, an image and a project: a UUID in its canonical lower case
/// form, <c>8-4-4-4-12</c> hexadecimal digits. Only that form is accepted, so an id can never carry anything into a
/// path or a query.
/// </summary>
public static class ScalewayIds
{
    /// <summary>
    /// The length of a canonical UUID.
    /// </summary>
    public const int Length = 36;

    /// <summary>
    /// Tells whether a text is a canonical lower case UUID.
    /// </summary>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a canonical lower case UUID.</returns>
    public static bool IsValid([NotNullWhen(true)] string? text)
    {
        if (text is null || text.Length != Length)
        {
            return false;
        }

        for (var index = 0; index < text.Length; index++)
        {
            var isDashPosition = index is 8 or 13 or 18 or 23;
            var character = text[index];
            if (isDashPosition ? character != '-' : !IsLowerHex(character))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Tells whether a character is a lower case hexadecimal digit.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for 0 to 9 and a to f.</returns>
    private static bool IsLowerHex(char character)
    {
        return character is >= '0' and <= '9' or >= 'a' and <= 'f';
    }
}
