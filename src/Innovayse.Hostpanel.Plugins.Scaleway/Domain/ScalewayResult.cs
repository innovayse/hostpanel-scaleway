using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// How Scaleway answered a call that returns nothing: it did it, or it gave a clear, final refusal.
/// </summary>
/// <param name="Failure">Why the platform refused, or <see langword="null"/> when the call succeeded.</param>
public sealed record ScalewayResult(ScalewayFailure? Failure)
{
    /// <summary>
    /// Builds the answer for a call that succeeded.
    /// </summary>
    /// <returns>A result without a failure.</returns>
    public static ScalewayResult Accept()
    {
        return new ScalewayResult((ScalewayFailure?)null);
    }

    /// <summary>
    /// Builds the answer for a refused call.
    /// </summary>
    /// <param name="failure">Why the platform refused.</param>
    /// <returns>A result carrying the failure.</returns>
    public static ScalewayResult Fail(ScalewayFailure failure)
    {
        return new ScalewayResult(failure);
    }
}
