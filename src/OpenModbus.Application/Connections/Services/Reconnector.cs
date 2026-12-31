using OpenModbus.Application.Diagnostics;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Connections;

/// <summary>
/// Opens the connection on screen again whenever it drops, in the background, until
/// the attempts are over. Then it waits for the user.
/// </summary>
public sealed class Reconnector : IDisposable
{
    private readonly DeviceSession _session;
    private readonly TimeProvider _time;
    private readonly IErrorLog _log;
    private readonly WakeSignal _signal;
    private readonly Lock _gate = new();
    private ReconnectionSeries? _series;
    private ConnectionJournal? _journal;
    private TaskCompletionSource? _asked;
    private CancellationTokenSource? _stop;
    private Task _loop = Task.CompletedTask;

    public Reconnector(DeviceSession session, TimeProvider time, IErrorLog log)
    {
        (_session, _time, _log, _signal) = (session, time, log, new(time));
        session.ConnectionChanged += OnConnectionChanged;
    }

    /// <summary><see cref="Status"/> is another one now. It may come from any thread.</summary>
    public event EventHandler? Changed;

    public ConnectionStatus Status { get; private set; } = new ConnectionStatus.Connected();

    /// <summary>Starts to look after a connection that was just opened. The previous one must have been stopped.</summary>
    public void Start(ConnectionProfile connection)
    {
        if (!_loop.IsCompleted)
        {
            throw new InvalidOperationException("The previous connection was not stopped.");
        }

        lock (_gate)
        {
            (_series, _journal) = (new(_session, _time), new(connection));
        }

        Look();
        _stop = new();
        var token = _stop.Token;
        _loop = Task.Run(() => RunAsync(connection.Settings, token), CancellationToken.None);
    }

    /// <summary>Tries now, instead of waiting for the next attempt.</summary>
    /// <returns>Ends with the attempt, or at once when there is nothing to open.</returns>
    public Task ReconnectNowAsync()
    {
        Task asked;
        lock (_gate)
        {
            if (_series is not { IsTrying: false } || _session.IsConnected)
            {
                return Task.CompletedTask;
            }

            asked = (_asked ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }

        _signal.Wake();
        return asked;
    }

    /// <summary>Ends the wait or the attempt, and makes no other.</summary>
    public async Task StopAsync()
    {
        _stop?.Cancel();
        await _loop.ConfigureAwait(false);
        _stop?.Dispose();
        _stop = null;
    }

    public void Dispose()
    {
        _session.ConnectionChanged -= OnConnectionChanged;
        _stop?.Cancel();
    }

    private async Task RunAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                // Taken before the look, so that what happens between the two still wakes the wait.
                var woken = _signal.Next();
                var left = Look();
                WriteLog();
                if (left == TimeSpan.Zero || IsAsked())
                {
                    await TryAsync(settings, cancellationToken).ConfigureAwait(false);
                }
                else if (left is { } time)
                {
                    await _signal.WaitAsync(woken, time, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await woken.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The user left the connection.
        }
        finally
        {
            lock (_gate)
            {
                _journal!.Leave();
                _series = null;
                Answer();
            }

            WriteLog();
        }
    }

    private async Task TryAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        bool isUser;
        lock (_gate)
        {
            isUser = _asked is not null;
            _series!.BeginAttempt();
        }

        Look();
        ConnectionFailure? failure;
        try
        {
            failure = await _session.OpenIfClosedAsync(settings, isUser, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Whatever it is, one attempt that ends in a way that nobody foresaw must not be the last one.
            failure = ConnectionFailure.Other;
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _series!.EndAttempt(failure);
        }

        Look();
        lock (_gate)
        {
            Answer();
        }
    }

    private bool IsAsked()
    {
        lock (_gate)
        {
            if (_session.IsConnected)
            {
                Answer();
            }

            return _asked is not null;
        }
    }

    private void Answer()
    {
        _asked?.TrySetResult();
        _asked = null;
    }

    // Only the loop writes, because whoever drops or opens the connection may be the thread of the interface.
    private void WriteLog()
    {
        IReadOnlyList<LogEntry> entries;
        lock (_gate)
        {
            entries = _journal!.Take();
        }

        foreach (var entry in entries)
        {
            _log.Write(entry);
        }
    }

    private TimeSpan? Look()
    {
        TimeSpan? left;
        lock (_gate)
        {
            if (_series is null)
            {
                return null;
            }

            left = _series.Look();
            if (_series.Status == Status)
            {
                return left;
            }

            Status = _series.Status;
            _journal!.Follow(Status);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return left;
    }

    // Looks here too, so that whoever hears of the change finds the new status.
    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        Look();
        _signal.Wake();
    }
}
