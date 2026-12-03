namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls, used in log lines and exception messages in place of an address, which could hold an id.
/// </summary>
public static class ScalewayOperations
{
    /// <summary>
    /// Reads one server.
    /// </summary>
    public const string GetServer = "get server";

    /// <summary>
    /// Lists the servers that carry a name.
    /// </summary>
    public const string FindServers = "find servers";

    /// <summary>
    /// Lists one page of servers.
    /// </summary>
    public const string ListServers = "list servers";

    /// <summary>
    /// Lists the server types of a zone.
    /// </summary>
    public const string ListServerTypes = "list server types";

    /// <summary>
    /// Reads the capacity of the server types of a zone.
    /// </summary>
    public const string ListAvailability = "list availability";

    /// <summary>
    /// Lists the images of a zone.
    /// </summary>
    public const string ListImages = "list images";

    /// <summary>
    /// Reads one image.
    /// </summary>
    public const string GetImage = "get image";

    /// <summary>
    /// Lists the types a server can be moved to.
    /// </summary>
    public const string ListCompatibleTypes = "list compatible types";

    /// <summary>
    /// Creates a server.
    /// </summary>
    public const string CreateServer = "create server";

    /// <summary>
    /// Powers a server on.
    /// </summary>
    public const string PowerOn = "power on";

    /// <summary>
    /// Powers a server off.
    /// </summary>
    public const string PowerOff = "power off";

    /// <summary>
    /// Restarts a server.
    /// </summary>
    public const string Reboot = "reboot";

    /// <summary>
    /// Moves a server to another type.
    /// </summary>
    public const string ChangeType = "change type";

    /// <summary>
    /// Deletes a server.
    /// </summary>
    public const string DeleteServer = "delete server";

    /// <summary>
    /// Deletes a volume.
    /// </summary>
    public const string DeleteVolume = "delete volume";
}
