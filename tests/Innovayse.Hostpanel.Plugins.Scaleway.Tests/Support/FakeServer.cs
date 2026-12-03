namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

/// <summary>
/// One server the fake Scaleway holds.
/// </summary>
internal sealed class FakeServer
{
    /// <summary>
    /// Gets or sets the id, a canonical UUID.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// Gets or sets the server type.
    /// </summary>
    public required string CommercialType { get; set; }

    /// <summary>
    /// Gets or sets the state word the server ends in.
    /// </summary>
    public required string State { get; set; }

    /// <summary>
    /// Gets or sets the state word shown while a change is under way.
    /// </summary>
    public string? TransitionWord { get; set; }

    /// <summary>
    /// Gets or sets how many more reads show <see cref="TransitionWord"/>.
    /// </summary>
    public int PollsLeft { get; set; }

    /// <summary>
    /// Gets the tags.
    /// </summary>
    public List<string> Tags { get; } = [];

    /// <summary>
    /// Gets or sets the public IPv4 address, assigned when the server is powered on.
    /// </summary>
    public string? Ipv4 { get; set; }

    /// <summary>
    /// Gets or sets the public IPv4 address the server gets once it runs.
    /// </summary>
    public required string Ipv4WhenRunning { get; init; }

    /// <summary>
    /// Gets the attached volumes: id and volume type word.
    /// </summary>
    public List<(string Id, string Type)> Volumes { get; } = [];

    /// <summary>
    /// Gets or sets how many times the server was rebooted.
    /// </summary>
    public int Reboots { get; set; }
}
