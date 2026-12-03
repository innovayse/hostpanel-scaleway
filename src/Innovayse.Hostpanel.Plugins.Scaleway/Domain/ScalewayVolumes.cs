using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// Reads the <c>volume_type</c> words of a server volume and writes the list of volumes a terminate still has to
/// delete as one text for the plugin store: <c>kind:id</c> entries joined by <c>;</c>, where the kind is <c>i</c> for
/// an Instance API volume and <c>b</c> for a Block Storage volume. Only canonical UUIDs are written or read back.
/// </summary>
public static class ScalewayVolumes
{
    /// <summary>
    /// The word of a local SSD volume.
    /// </summary>
    public const string LocalSsd = "l_ssd";

    /// <summary>
    /// The word of a scratch volume.
    /// </summary>
    public const string Scratch = "scratch";

    /// <summary>
    /// The word of an older block volume of the Instance API.
    /// </summary>
    public const string BlockSsd = "b_ssd";

    /// <summary>
    /// The word of a Block Storage volume.
    /// </summary>
    public const string SbsVolume = "sbs_volume";

    /// <summary>
    /// The separator between two entries of the stored list.
    /// </summary>
    private const char EntrySeparator = ';';

    /// <summary>
    /// The separator between the kind and the id of an entry.
    /// </summary>
    private const char KindSeparator = ':';

    /// <summary>
    /// The letter of an Instance API volume in the stored list.
    /// </summary>
    private const string InstanceLetter = "i";

    /// <summary>
    /// The letter of a Block Storage volume in the stored list.
    /// </summary>
    private const string BlockLetter = "b";

    /// <summary>
    /// Reads a volume type word.
    /// </summary>
    /// <param name="word">The word the platform answered.</param>
    /// <returns>The kind, or <see langword="null"/> for a word the plugin does not know how to delete.</returns>
    public static ScalewayVolumeKind? KindOf(string? word)
    {
        return word switch
        {
            LocalSsd or Scratch or BlockSsd => ScalewayVolumeKind.Instance,
            SbsVolume => ScalewayVolumeKind.Block,
            _ => null,
        };
    }

    /// <summary>
    /// Writes a list of volumes as the text the plugin store keeps.
    /// </summary>
    /// <param name="volumes">The volumes.</param>
    /// <returns>The text; empty for no volume.</returns>
    public static string Format(IEnumerable<ScalewayVolume> volumes)
    {
        return string.Join(
            EntrySeparator,
            volumes.Select(volume => LetterOf(volume.Kind) + KindSeparator + volume.Id));
    }

    /// <summary>
    /// Reads a list the plugin wrote with <see cref="Format"/>.
    /// </summary>
    /// <param name="text">The stored text, or <see langword="null"/> when nothing is stored.</param>
    /// <returns>The volumes; an entry that is not one the plugin writes is left out.</returns>
    public static IReadOnlyList<ScalewayVolume> Parse(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var volumes = new List<ScalewayVolume>();
        foreach (var entry in text.Split(EntrySeparator))
        {
            var parts = entry.Split(KindSeparator);
            if (parts.Length != 2 || !ScalewayIds.IsValid(parts[1]))
            {
                continue;
            }

            if (parts[0] == InstanceLetter)
            {
                volumes.Add(new ScalewayVolume(parts[1], ScalewayVolumeKind.Instance));
            }
            else if (parts[0] == BlockLetter)
            {
                volumes.Add(new ScalewayVolume(parts[1], ScalewayVolumeKind.Block));
            }
        }

        return volumes;
    }

    /// <summary>
    /// Names the letter of a kind in the stored list.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The letter.</returns>
    /// <exception cref="InvalidOperationException">The kind is a value this code does not handle.</exception>
    private static string LetterOf(ScalewayVolumeKind kind)
    {
        return kind switch
        {
            ScalewayVolumeKind.Instance => InstanceLetter,
            ScalewayVolumeKind.Block => BlockLetter,
            _ => throw new InvalidOperationException("The volume kind is a value this code does not handle."),
        };
    }
}
