using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// Decides what an error answer of Scaleway means. Scaleway answers an error with a JSON object whose <c>type</c> names
/// the kind of error, and that member is what tells an answer of Scaleway from an answer of a proxy in front of it. The
/// decision uses the HTTP status and the type only; the <c>message</c> is never read, because it can echo what the
/// caller sent. An answer that is not one of the clear, final refusals below is not classified, and the caller throws,
/// so the host retries.
/// </summary>
public static class ScalewayErrors
{
    /// <summary>
    /// The standard error type of a resource that does not exist.
    /// </summary>
    public const string NotFoundType = "not_found";

    /// <summary>
    /// The error type the Instance API gives a resource that does not exist.
    /// </summary>
    public const string UnknownResourceType = "unknown_resource";

    /// <summary>
    /// The error type of a secret key that is not accepted.
    /// </summary>
    public const string DeniedAuthenticationType = "denied_authentication";

    /// <summary>
    /// The error type of a key that may not do what was asked.
    /// </summary>
    public const string PermissionsDeniedType = "permissions_denied";

    /// <summary>
    /// The error type of a project that has reached a quota.
    /// </summary>
    public const string QuotasExceededType = "quotas_exceeded";

    /// <summary>
    /// The error type of a zone that has no capacity left for a resource.
    /// </summary>
    public const string OutOfStockType = "out_of_stock";

    /// <summary>
    /// Decides whether an error answer is one of the clear, final refusals.
    /// </summary>
    /// <param name="httpStatus">The HTTP status of the answer.</param>
    /// <param name="type">
    /// The <c>type</c> of the error body, or <see langword="null"/> when the body is not Scaleway's error shape.
    /// </param>
    /// <returns>
    /// The failure, or <see langword="null"/> when the answer is transient or unknown and the caller must throw.
    /// </returns>
    public static ScalewayFailure? Classify(HttpStatusCode httpStatus, string? type)
    {
        var isClientError = httpStatus is >= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError;
        if (string.IsNullOrEmpty(type) || !isClientError)
        {
            return null;
        }

        return (httpStatus, type) switch
        {
            (HttpStatusCode.NotFound, NotFoundType or UnknownResourceType) => ScalewayFailure.NotFound,
            (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, DeniedAuthenticationType or PermissionsDeniedType)
                => ScalewayFailure.AccessDenied,
            (not HttpStatusCode.TooManyRequests, QuotasExceededType or OutOfStockType) => ScalewayFailure.LimitReached,
            _ => null,
        };
    }

    /// <summary>
    /// Turns a failure into the reason the host shows.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The refusal reason.</returns>
    /// <exception cref="ScalewayApiException">
    /// <paramref name="failure"/> is <see cref="ScalewayFailure.NotFound"/>: a missing resource is an outcome of its
    /// own where it is expected, and anywhere else it is an answer the plugin cannot act on.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="failure"/> is a value this code does not handle.
    /// </exception>
    public static PanelRefusalReason ToRefusal(ScalewayFailure failure)
    {
        return failure switch
        {
            ScalewayFailure.AccessDenied => PanelRefusalReason.AccessDenied,
            ScalewayFailure.LimitReached => PanelRefusalReason.LimitReached,
            ScalewayFailure.NotFound => throw new ScalewayApiException(
                ScalewayApiFailureKind.Unexpected,
                "the platform answered that a resource does not exist where it was expected"),
            _ => throw new InvalidOperationException("The failure is a value this code does not handle."),
        };
    }

    /// <summary>
    /// Decides why an error answer that is not a clear refusal leaves the outcome unknown.
    /// </summary>
    /// <param name="httpStatus">The HTTP status of the answer.</param>
    /// <returns>
    /// <see cref="ScalewayApiFailureKind.RateLimited"/> for 429, <see cref="ScalewayApiFailureKind.ServerError"/> for
    /// 500 and above, otherwise <see cref="ScalewayApiFailureKind.Unexpected"/>.
    /// </returns>
    public static ScalewayApiFailureKind KindOf(HttpStatusCode httpStatus)
    {
        return httpStatus switch
        {
            HttpStatusCode.TooManyRequests => ScalewayApiFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => ScalewayApiFailureKind.ServerError,
            _ => ScalewayApiFailureKind.Unexpected,
        };
    }
}
