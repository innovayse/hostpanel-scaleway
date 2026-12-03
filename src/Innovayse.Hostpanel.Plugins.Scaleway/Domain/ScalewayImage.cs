namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// An image a server can be created from.
/// </summary>
/// <param name="Id">The platform's id of the image in its zone, a canonical UUID.</param>
/// <param name="Name">The name the platform gives the image.</param>
/// <param name="Arch">The processor architecture, such as <c>x86_64</c> or <c>arm64</c>.</param>
/// <param name="RootVolumeType">
/// The type of the root volume the image installs, such as <c>l_ssd</c> or <c>sbs_snapshot</c>; Scaleway lists one
/// image per storage under the same name, and a server type accepts only the storage it supports.
/// </param>
/// <param name="IsAvailable">Whether the image is in the <c>available</c> state.</param>
public sealed record ScalewayImage(string Id, string Name, string Arch, string RootVolumeType, bool IsAvailable)
{
    /// <summary>
    /// Gets the name the host lists: the platform's name with the architecture and the storage, so two images of the
    /// same name can be told apart.
    /// </summary>
    public string DisplayName => Name + " (" + Arch + ", " + RootVolumeType + ")";
}
