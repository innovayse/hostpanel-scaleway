using Innovayse.Hostpanel.Plugins.Scaleway.Domain;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Domain;

/// <summary>
/// The rules for the values that reach a path or a request: ids, zones, names and references.
/// </summary>
public sealed class ScalewayValueRulesTests
{
    /// <summary>
    /// Only a canonical lower case UUID is an id.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">Whether it is an id.</param>
    [Theory]
    [InlineData("11111111-2222-4333-8444-555555555555", true)]
    [InlineData("abcdef01-2345-6789-abcd-ef0123456789", true)]
    [InlineData("ABCDEF01-2345-6789-ABCD-EF0123456789", false)]
    [InlineData("11111111222243338444555555555555", false)]
    [InlineData("11111111-2222-4333-8444-55555555555", false)]
    [InlineData("11111111-2222-4333-8444-5555555555/5", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Ids_AcceptOnlyCanonicalUuids(string? text, bool expected)
    {
        Assert.Equal(expected, ScalewayIds.IsValid(text));
    }

    /// <summary>
    /// Only the form of a zone id is a zone.
    /// </summary>
    /// <param name="zone">The text.</param>
    /// <param name="expected">Whether it is a zone.</param>
    [Theory]
    [InlineData("fr-par-1", true)]
    [InlineData("nl-ams-3", true)]
    [InlineData("pl-waw-2", true)]
    [InlineData("fr-par", false)]
    [InlineData("FR-PAR-1", false)]
    [InlineData("fr-par-0", false)]
    [InlineData("fr-par-10", false)]
    [InlineData("fr/par-1", false)]
    [InlineData(null, false)]
    public void Zones_AcceptOnlyTheZoneForm(string? zone, bool expected)
    {
        Assert.Equal(expected, ScalewayZones.IsValid(zone));
    }

    /// <summary>
    /// A name is a lower case host name label of 3 to 63 characters.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="expected">Whether it is accepted.</param>
    [Theory]
    [InlineData("web-0142", true)]
    [InlineData("abc", true)]
    [InlineData("ab", false)]
    [InlineData("Web-1", false)]
    [InlineData("web_1", false)]
    [InlineData("web.1", false)]
    [InlineData("web--1", false)]
    [InlineData("1web", false)]
    [InlineData("web-", false)]
    [InlineData(null, false)]
    public void Names_AcceptHostNameLabels(string? name, bool expected)
    {
        Assert.Equal(expected, ScalewayNames.IsValid(name));
    }

    /// <summary>
    /// A name of exactly 63 characters is accepted and one of 64 is not.
    /// </summary>
    [Fact]
    public void Names_LongestIs63()
    {
        Assert.True(ScalewayNames.IsValid("a" + new string('b', 62)));
        Assert.False(ScalewayNames.IsValid("a" + new string('b', 63)));
    }

    /// <summary>
    /// A reference is a zone, a slash and an id, and reads back as written.
    /// </summary>
    [Fact]
    public void References_RoundTrip()
    {
        var server = new ScalewayServerRef("fr-par-1", "11111111-2222-4333-8444-555555555555");

        var text = ScalewayReferences.Format(server);

        Assert.Equal("fr-par-1/11111111-2222-4333-8444-555555555555", text);
        Assert.True(ScalewayReferences.TryParse(text, out var read));
        Assert.Equal(server, read);
    }

    /// <summary>
    /// Anything else is not a reference the plugin issued.
    /// </summary>
    /// <param name="reference">The reference.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("11111111-2222-4333-8444-555555555555")]
    [InlineData("fr-par-1/")]
    [InlineData("fr-par-1/11111111-2222-4333-8444-555555555555/x")]
    [InlineData("../11111111-2222-4333-8444-555555555555")]
    [InlineData("fr-par-1/11111111-2222-4333-8444-55555555555X")]
    public void References_RejectAnythingElse(string? reference)
    {
        Assert.False(ScalewayReferences.TryParse(reference, out _));
    }
}
