namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// The rule for a server name. The plugin sends the name as the name of the server, which Scaleway also makes its
/// host name. The plugin accepts 3 to 63 characters (the longest host name label) of lower case letters, digits and
/// hyphens that start with a letter and end with a letter or a digit, with no two hyphens side by side, so the name
/// is a valid host name and a name read back is always the name that was sent. Anything else is
/// refused before a request is sent.
/// </summary>
public static class ScalewayNames
{
    /// <summary>
    /// The fewest characters a name may have.
    /// </summary>
    public const int MinLength = 3;

    /// <summary>
    /// The most characters a name may have.
    /// </summary>
    public const int MaxLength = 63;

    /// <summary>
    /// The characters allowed inside a name besides lower case letters and digits.
    /// </summary>
    private const string Separators = "-";

    /// <summary>
    /// Tells whether a name is acceptable.
    /// </summary>
    /// <param name="name">The name the host chose, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the name follows the rule.</returns>
    public static bool IsValid(string? name)
    {
        if (name is null || name.Length is < MinLength or > MaxLength)
        {
            return false;
        }

        if (!IsLetter(name[0]) || !IsAlphanumeric(name[^1]))
        {
            return false;
        }

        for (var index = 1; index < name.Length; index++)
        {
            var character = name[index];
            if (!IsAlphanumeric(character) && !IsSeparator(character))
            {
                return false;
            }

            if (IsSeparator(character) && IsSeparator(name[index - 1]))
            {
                return false;
            }
        }

        return true;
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

    /// <summary>
    /// Tells whether a character is a lower case letter or a digit.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a to z and 0 to 9.</returns>
    private static bool IsAlphanumeric(char character)
    {
        return IsLetter(character) || character is >= '0' and <= '9';
    }

    /// <summary>
    /// Tells whether a character is one of the separators a name may hold inside.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a hyphen.</returns>
    private static bool IsSeparator(char character)
    {
        return Separators.Contains(character, StringComparison.Ordinal);
    }
}
