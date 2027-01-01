using System.Runtime.CompilerServices;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Reading;

/// <summary>Reads a range for the user again and again, without making it a variable.</summary>
public sealed class RangeReader(DeviceSession session, TimeProvider time)
{
    /// <summary>
    /// Reads at once and then at each interval of the connection. Cycles that a slow device made impossible are skipped.
    /// </summary>
    /// <returns>
    /// Every answer. It ends after the first one without values, when it is cancelled, and when something else closed
    /// the connection: only the first read opens one, because the next ones would not respect the waits between attempts.
    /// </returns>
    public async IAsyncEnumerable<ReadOutcome> ReadAsync(ConnectionProfile connection, ReadRange range, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var start = time.GetTimestamp();
        var outcome = await session.ReadAsync(connection.Settings, range, cancellationToken).ConfigureAwait(false);
        while (outcome is not null)
        {
            yield return outcome;
            if (outcome is not ReadOutcome.Values)
            {
                yield break;
            }

            // There is always a wait, and the observation takes its turn in it.
            var elapsed = time.GetElapsedTime(start);
            await Task.Delay(connection.Reading.Interval.NextAfter(elapsed) - elapsed, time, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (cancellationToken.IsCancellationRequested)
            {
                yield break;
            }

            outcome = await session.ReadIfOpenAsync(range, cancellationToken).ConfigureAwait(false);
        }
    }
}
