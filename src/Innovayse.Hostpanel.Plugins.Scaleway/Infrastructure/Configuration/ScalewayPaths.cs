using Innovayse.Hostpanel.Plugins.Scaleway.Domain;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Configuration;

/// <summary>
/// The paths of the Scaleway APIs the plugin calls: the Instance API v1 and, to delete a Block Storage volume, the
/// Block Storage API v1. Every path names its zone. A zone and an id reach a path only after they passed
/// <see cref="ScalewayZones.IsValid"/> and <see cref="ScalewayIds.IsValid"/>, so nothing else can enter it.
/// </summary>
public static class ScalewayPaths
{
    /// <summary>
    /// The start of every Instance API path.
    /// </summary>
    private const string InstanceRoot = "/instance/v1/zones/";

    /// <summary>
    /// The start of every Block Storage API path.
    /// </summary>
    private const string BlockRoot = "/block/v1/zones/";

    /// <summary>
    /// Builds the path of the servers of a zone.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <returns>The path.</returns>
    public static string Servers(string zone)
    {
        return InstanceRoot + zone + "/servers";
    }

    /// <summary>
    /// Builds the path of one server.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <returns>The path.</returns>
    public static string Server(ScalewayServerRef server)
    {
        return Servers(server.Zone) + "/" + server.Id;
    }

    /// <summary>
    /// Builds the path that runs an action on a server.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <returns>The path.</returns>
    public static string ServerAction(ScalewayServerRef server)
    {
        return Server(server) + "/action";
    }

    /// <summary>
    /// Builds the path that lists the types a server can be moved to.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <returns>The path.</returns>
    public static string CompatibleTypes(ScalewayServerRef server)
    {
        return Server(server) + "/compatible-types";
    }

    /// <summary>
    /// Builds the path of the server types of a zone.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <returns>The path.</returns>
    public static string ServerTypes(string zone)
    {
        return InstanceRoot + zone + "/products/servers";
    }

    /// <summary>
    /// Builds the path of the capacity of the server types of a zone.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <returns>The path.</returns>
    public static string ServerTypesAvailability(string zone)
    {
        return ServerTypes(zone) + "/availability";
    }

    /// <summary>
    /// Builds the path of the images of a zone.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <returns>The path.</returns>
    public static string Images(string zone)
    {
        return InstanceRoot + zone + "/images";
    }

    /// <summary>
    /// Builds the path of one image.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="imageId">The id of the image.</param>
    /// <returns>The path.</returns>
    public static string Image(string zone, string imageId)
    {
        return Images(zone) + "/" + imageId;
    }

    /// <summary>
    /// Builds the path of one Instance API volume.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="volumeId">The id of the volume.</param>
    /// <returns>The path.</returns>
    public static string InstanceVolume(string zone, string volumeId)
    {
        return InstanceRoot + zone + "/volumes/" + volumeId;
    }

    /// <summary>
    /// Builds the path of one Block Storage volume.
    /// </summary>
    /// <param name="zone">The zone.</param>
    /// <param name="volumeId">The id of the volume.</param>
    /// <returns>The path.</returns>
    public static string BlockVolume(string zone, string volumeId)
    {
        return BlockRoot + zone + "/volumes/" + volumeId;
    }
}
