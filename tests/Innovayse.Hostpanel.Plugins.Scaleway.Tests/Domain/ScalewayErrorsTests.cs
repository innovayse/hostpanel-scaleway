using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Domain;

/// <summary>
/// The classification of Scaleway's error answers by status and error type.
/// </summary>
public sealed class ScalewayErrorsTests
{
    /// <summary>
    /// The documented refusals are classified.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="type">The error type.</param>
    /// <param name="expected">The failure.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "not_found", ScalewayFailure.NotFound)]
    [InlineData(HttpStatusCode.NotFound, "unknown_resource", ScalewayFailure.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized, "denied_authentication", ScalewayFailure.AccessDenied)]
    [InlineData(HttpStatusCode.Forbidden, "permissions_denied", ScalewayFailure.AccessDenied)]
    [InlineData(HttpStatusCode.Forbidden, "quotas_exceeded", ScalewayFailure.LimitReached)]
    [InlineData(HttpStatusCode.Conflict, "out_of_stock", ScalewayFailure.LimitReached)]
    public void Classify_DocumentedRefusal_IsClassified(HttpStatusCode status, string type, ScalewayFailure expected)
    {
        Assert.Equal(expected, ScalewayErrors.Classify(status, type));
    }

    /// <summary>
    /// Everything else is not classified, so the caller throws.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="type">The error type, or <see langword="null"/> for a body that is not Scaleway's.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, null)]
    [InlineData(HttpStatusCode.NotFound, "")]
    [InlineData(HttpStatusCode.NotFound, "Not_Found")]
    [InlineData(HttpStatusCode.NotFound, "invalid_arguments")]
    [InlineData(HttpStatusCode.OK, "not_found")]
    [InlineData(HttpStatusCode.BadRequest, "invalid_arguments")]
    [InlineData(HttpStatusCode.BadRequest, "invalid_request_error")]
    [InlineData(HttpStatusCode.Conflict, "transient_state")]
    [InlineData(HttpStatusCode.TooManyRequests, "quotas_exceeded")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "out_of_stock")]
    [InlineData(HttpStatusCode.InternalServerError, "permissions_denied")]
    [InlineData(HttpStatusCode.BadRequest, "denied_authentication")]
    public void Classify_AnythingElse_IsNotClassified(HttpStatusCode status, string? type)
    {
        Assert.Null(ScalewayErrors.Classify(status, type));
    }

    /// <summary>
    /// Refusals map to the host's reasons, and a missing resource where none was expected is thrown.
    /// </summary>
    [Fact]
    public void ToRefusal_MapsTheReasons()
    {
        Assert.Equal(PanelRefusalReason.AccessDenied, ScalewayErrors.ToRefusal(ScalewayFailure.AccessDenied));
        Assert.Equal(PanelRefusalReason.LimitReached, ScalewayErrors.ToRefusal(ScalewayFailure.LimitReached));
        Assert.Throws<ScalewayApiException>(() => ScalewayErrors.ToRefusal(ScalewayFailure.NotFound));
    }

    /// <summary>
    /// The kind of an unknown answer follows its status.
    /// </summary>
    [Fact]
    public void KindOf_FollowsTheStatus()
    {
        Assert.Equal(ScalewayApiFailureKind.RateLimited, ScalewayErrors.KindOf(HttpStatusCode.TooManyRequests));
        Assert.Equal(ScalewayApiFailureKind.ServerError, ScalewayErrors.KindOf(HttpStatusCode.BadGateway));
        Assert.Equal(ScalewayApiFailureKind.Unexpected, ScalewayErrors.KindOf(HttpStatusCode.BadRequest));
    }
}
