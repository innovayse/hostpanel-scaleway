namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// What the plugin asks Scaleway to create. Scaleway sets no root password on a Linux server, so none is sent.
/// </summary>
/// <param name="Zone">The zone to create the server in.</param>
/// <param name="Name">The server name the host chose.</param>
/// <param name="CommercialType">The server type, such as <c>DEV1-S</c>.</param>
/// <param name="ImageId">The id of the image to install.</param>
/// <param name="ServiceId">The host's id of the service, recorded in a tag so a retry can recognise the server.</param>
/// <param name="AuthorizedKeyTag">
/// The tag that authorizes the client's SSH public key (<see cref="ScalewayTags.ForAuthorizedKey"/>). A create
/// always has one, because the key is the only way into the new server.
/// </param>
public sealed record ScalewayNewServer(
    string Zone,
    string Name,
    string CommercialType,
    string ImageId,
    int ServiceId,
    string AuthorizedKeyTag);
