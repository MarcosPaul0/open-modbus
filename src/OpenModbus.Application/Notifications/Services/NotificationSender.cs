using System.Threading.Channels;
using OpenModbus.Application.Diagnostics;

namespace OpenModbus.Application.Notifications;

/// <summary>
/// Sends notifications in the background, so that a service that is slow, fails or hangs holds nobody. Each one
/// starts without waiting for the answer to the one before it.
/// </summary>
public sealed class NotificationSender : IDisposable
{
    /// <summary>How many may wait for an answer. One more means that the service does not answer, and it is not sent.</summary>
    public const int MostWaiting = 20;

    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(5);
    private readonly INotificationService _service;
    private readonly IErrorLog _log;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private readonly Channel<Sending> _asked = Channel.CreateUnbounded<Sending>(new() { SingleReader = true });
    private int _waiting;
    private long _lastStarted;
    private long _lastEnded;
    private volatile bool _isFailing;

    public NotificationSender(INotificationService service, IErrorLog log, TimeProvider time)
    {
        (_service, _log, _time) = (service, log, time);
        _ = Task.Run(StartAllAsync);
    }

    /// <summary><see cref="IsFailing"/> is another now. It comes from any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Whether the last notification did not reach the user. Answers may come in any order, and the one that counts
    /// is of the notification that was asked last.
    /// </summary>
    public bool IsFailing => _isFailing;

    /// <summary>It returns at once, and never throws.</summary>
    /// <param name="make">Gives the notification. It runs in the background.</param>
    /// <returns>Why the user does not see it, or null when the service accepted it.</returns>
    public Task<NotificationFailure?> SendAsync(Func<Notification> make)
    {
        Sending sending;
        lock (_gate)
        {
            // One that is not started takes the place of the last that was, so that the answer to that one still counts.
            var isStarted = _waiting < MostWaiting;
            _waiting++;
            sending = new(make, isStarted ? ++_lastStarted : _lastStarted);
            if (isStarted && _asked.Writer.TryWrite(sending))
            {
                return sending.Ended.Task;
            }
        }

        // The log uses the disk, which whoever asked must not wait for.
        _ = Task.Run(() => End(sending, NotificationFailure.NoAnswer));
        return sending.Ended.Task;
    }

    /// <summary>Starts no other one. It does not wait for the ones that were started.</summary>
    public void Dispose() => _asked.Writer.TryComplete();

    private async Task StartAllAsync()
    {
        await foreach (var sending in _asked.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            _ = RunAsync(sending);
        }
    }

    private async Task RunAsync(Sending sending)
    {
        NotificationFailure? failure;
        using var limit = new CancellationTokenSource(_patience, _time);
        try
        {
            failure = await _service.SendAsync(sending.Make(), limit.Token).WaitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            failure = NotificationFailure.NoAnswer;
        }
        catch (Exception)
        {
            // Each system fails in its own way, and none of them may reach whoever is reading the device.
            failure = NotificationFailure.Refused;
        }

        End(sending, failure);
    }

    private void End(Sending sending, NotificationFailure? failure)
    {
        var hasChanged = false;
        lock (_gate)
        {
            _waiting--;
            if (sending.Number >= _lastEnded)
            {
                _lastEnded = sending.Number;
                hasChanged = _isFailing != failure is not null;
                _isFailing = failure is not null;
            }
        }

        if (hasChanged && failure is { } reason)
        {
            _log.Write(new LogEntry.NotificationNotSent(reason));
        }

        if (hasChanged)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        sending.Ended.SetResult(failure);
    }

    private sealed record Sending(Func<Notification> Make, long Number)
    {
        public TaskCompletionSource<NotificationFailure?> Ended { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
