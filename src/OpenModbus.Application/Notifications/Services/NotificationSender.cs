using System.Threading.Channels;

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
    private readonly TimeProvider _time;
    private readonly Channel<Sending> _asked = Channel.CreateUnbounded<Sending>(new() { SingleReader = true });
    private int _waiting;

    public NotificationSender(INotificationService service, TimeProvider time)
    {
        (_service, _time) = (service, time);
        _ = Task.Run(StartAllAsync);
    }

    /// <summary>It returns at once, and never throws.</summary>
    /// <param name="make">Gives the notification. It runs in the background.</param>
    /// <returns>Why the user does not see it, or null when the service accepted it.</returns>
    public Task<NotificationFailure?> SendAsync(Func<Notification> make)
    {
        var sending = new Sending(make);
        if (Interlocked.Increment(ref _waiting) > MostWaiting || !_asked.Writer.TryWrite(sending))
        {
            End(sending, NotificationFailure.NoAnswer);
        }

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
        Interlocked.Decrement(ref _waiting);
        sending.Ended.SetResult(failure);
    }

    private sealed record Sending(Func<Notification> Make)
    {
        public TaskCompletionSource<NotificationFailure?> Ended { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
