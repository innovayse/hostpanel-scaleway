using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Scaleway.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Application;

/// <summary>
/// What every operation on an existing server shares: reading the server the host's reference names, turning a
/// failure into an outcome, and refusing to act on a server that is in the middle of another change.
/// </summary>
internal static class ScalewayServerAccess
{
    /// <summary>
    /// Reads the server a service refers to.
    /// </summary>
    /// <param name="api">The client of the project.</param>
    /// <param name="service">The service; its reference is the zone and the id of the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The server, or <c>NotFound</c> when the reference is not one the plugin issued or the zone holds no such server.
    /// </returns>
    public static Task<ScalewayResult<ScalewayServer>> LoadAsync(
        IScalewayApi api,
        PanelService service,
        CancellationToken ct)
    {
        return ScalewayReferences.TryParse(service.ProvisioningRef, out var server)
            ? api.GetServerAsync(server, ct)
            : Task.FromResult(ScalewayResult<ScalewayServer>.Fail(ScalewayFailure.NotFound));
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns no value.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c> for a missing server, otherwise a refusal.</returns>
    public static PanelActionResult ActionFor(ScalewayFailure failure)
    {
        return failure == ScalewayFailure.NotFound
            ? PanelActionResult.NotFound()
            : PanelActionResult.Refused(ScalewayErrors.ToRefusal(failure));
    }

    /// <summary>
    /// Turns the result of a call that returns no value into the answer of an operation.
    /// </summary>
    /// <param name="result">The result of the call.</param>
    /// <param name="onSuccess">The answer when the call succeeded.</param>
    /// <returns><paramref name="onSuccess"/>, or the answer for the failure.</returns>
    public static PanelActionResult ActionFor(ScalewayResult result, PanelActionResult onSuccess)
    {
        return result.Failure is { } failure ? ActionFor(failure) : onSuccess;
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns a value.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c> for a missing server, otherwise a refusal.</returns>
    public static ValueResult<T, PanelRefusalReason> ValueFor<T>(ScalewayFailure failure)
        where T : class
    {
        return failure == ScalewayFailure.NotFound
            ? ValueResult<T, PanelRefusalReason>.NotFound()
            : ValueResult<T, PanelRefusalReason>.Refused(ScalewayErrors.ToRefusal(failure));
    }

    /// <summary>
    /// Builds the refusal of an operation that returns no value for a server the host has suspended, which the client
    /// may neither start nor change.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    public static PanelActionResult Suspended()
    {
        return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Makes sure a server is in no change of state, the only condition an operation can act on.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <exception cref="ScalewayApiException">
    /// The server is starting, stopping, locked by the platform, or its state is unknown. The host retries the
    /// operation when the platform has finished.
    /// </exception>
    public static void RequireSettled(ScalewayServer server)
    {
        if (!server.IsSettled)
        {
            throw new ScalewayApiException(
                ScalewayApiFailureKind.Unsettled,
                "the server is changing state, locked or its state is unknown");
        }
    }
}
