namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

/// <summary>
/// The final answers of Scaleway that the plugin turns into an outcome instead of an exception. Every other answer (a
/// rate limit, a server error, any other client error, an answer that is not Scaleway's own) leaves the result unknown
/// and is thrown. The values start at 1.
/// </summary>
public enum ScalewayFailure
{
    /// <summary>
    /// The platform has no such resource: HTTP 404 with the error type <c>not_found</c> or <c>unknown_resource</c>.
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// The secret key is invalid or may not do this: HTTP 401 or 403 with the error type
    /// <c>denied_authentication</c> or <c>permissions_denied</c>.
    /// </summary>
    AccessDenied = 2,

    /// <summary>
    /// The project has reached a quota, or the zone has no capacity left for the server type: a client error with the
    /// error type <c>quotas_exceeded</c> or <c>out_of_stock</c>.
    /// </summary>
    LimitReached = 3,
}
