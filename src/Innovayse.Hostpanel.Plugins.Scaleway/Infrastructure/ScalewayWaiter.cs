using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure;

/// <summary>
/// Waits for a server to reach a state. It reads the server, then every <see cref="ScalewayPolling.IntervalSeconds"/>
/// seconds again, until the state is reached or the given time has passed on the clock. A server that has not reached
/// the state by then, or that cannot be read, is thrown, because what the change left behind is not known and the host
/// retries the operation, which is safe because every operation is idempotent.
/// </summary>
internal sealed class ScalewayWaiter
{
    /// <summary>
    /// Reads one server.
    /// </summary>
    private readonly Func<ScalewayServerRef, CancellationToken, Task<ScalewayResult<ScalewayServer>>> _read;

    /// <summary>
    /// The clock the pauses between two reads and the time of the whole wait are measured on, so a test does not wait.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the waiter.
    /// </summary>
    /// <param name="read">Reads one server by its zone and id.</param>
    /// <param name="time">The clock the pauses and the time of the wait are measured on.</param>
    public ScalewayWaiter(
        Func<ScalewayServerRef, CancellationToken, Task<ScalewayResult<ScalewayServer>>> read,
        TimeProvider time)
    {
        _read = read;
        _time = time;
    }

    /// <summary>
    /// Waits until a server is in the wanted state.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="operation">The label of the call that started the change, for the exception.</param>
    /// <param name="wanted">The state the server has to reach.</param>
    /// <param name="patience">The longest the wait lasts on the clock.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server as it was when it reached the state.</returns>
    /// <exception cref="ScalewayApiException">
    /// The server could not be read, or did not reach the state in time.
    /// </exception>
    public async Task<ScalewayServer> WaitForAsync(
        ScalewayServerRef server,
        string operation,
        ScalewayServerState wanted,
        TimeSpan patience,
        CancellationToken ct)
    {
        var start = _time.GetTimestamp();
        while (true)
        {
            var read = await _read(server, ct);
            if (read.Failure is not null)
            {
                throw new ScalewayApiException(
                    ScalewayApiFailureKind.Unexpected,
                    operation,
                    "the server could not be read while waiting");
            }

            if (read.Value.State == wanted)
            {
                return read.Value;
            }

            if (_time.GetElapsedTime(start) >= patience)
            {
                throw new ScalewayApiException(
                    ScalewayApiFailureKind.Unsettled,
                    operation,
                    "the server did not reach the wanted state in time");
            }

            await Task.Delay(ScalewayPolling.Interval, _time, ct);
        }
    }

    /// <summary>
    /// Waits until the platform itself answers that a server does not exist.
    /// </summary>
    /// <param name="server">The zone and the id of the server.</param>
    /// <param name="operation">The label of the call that started the deletion, for the exception.</param>
    /// <param name="patience">The longest the wait lasts on the clock.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the server is gone.</returns>
    /// <exception cref="ScalewayApiException">
    /// The server could not be read, or still exists after the time has passed.
    /// </exception>
    public async Task WaitUntilGoneAsync(
        ScalewayServerRef server,
        string operation,
        TimeSpan patience,
        CancellationToken ct)
    {
        var start = _time.GetTimestamp();
        while (true)
        {
            var read = await _read(server, ct);
            if (read.Failure == ScalewayFailure.NotFound)
            {
                return;
            }

            if (read.Failure is not null)
            {
                throw new ScalewayApiException(
                    ScalewayApiFailureKind.Unexpected,
                    operation,
                    "the server could not be read while waiting");
            }

            if (_time.GetElapsedTime(start) >= patience)
            {
                throw new ScalewayApiException(ScalewayApiFailureKind.Unsettled, operation, "the server still exists");
            }

            await Task.Delay(ScalewayPolling.Interval, _time, ct);
        }
    }
}
