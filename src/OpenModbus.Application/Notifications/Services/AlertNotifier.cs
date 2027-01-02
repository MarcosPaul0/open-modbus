using OpenModbus.Application.Alerts;

namespace OpenModbus.Application.Notifications;

/// <summary>
/// Delivers what triggers as notifications. It is the first channel of the alerts, which do not know it. When many
/// trigger together, the first ones go alone and the others in a single notification.
/// </summary>
public sealed class AlertNotifier : IDisposable
{
    /// <summary>How many go alone in each period.</summary>
    public const int MostAlone = 3;

    private static readonly TimeSpan _period = TimeSpan.FromSeconds(1);
    private readonly SessionAlerts _session;
    private readonly NotificationSender _sender;
    private readonly NotificationTexts _texts;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();

    // The period starts with its first event, so there is none before that.
    private long? _start;
    private int _count;
    private AlertEvent? _last;
    private ITimer? _end;

    public AlertNotifier(SessionAlerts session, NotificationSender sender, NotificationTexts texts, TimeProvider time)
    {
        (_session, _sender, _texts, _time) = (session, sender, texts, time);
        session.Added += OnAdded;
    }

    /// <summary>What still waits for the end of its period is not sent, but stays in the list of the session.</summary>
    public void Dispose()
    {
        _session.Added -= OnAdded;
        lock (_gate)
        {
            _end?.Dispose();
        }
    }

    // It runs in the loop that reads the device, so it must only count and ask.
    private void OnAdded(object? sender, AlertEvent alert)
    {
        if (alert.Delivery != Delivery.Notified)
        {
            return;
        }

        lock (_gate)
        {
            if (_start is not { } start || _time.GetElapsedTime(start) >= _period)
            {
                // The timer may be late.
                End();
                _start = _time.GetTimestamp();
            }

            _count++;
            if (_count <= MostAlone)
            {
                Send(alert);
                return;
            }

            _last = alert;
            _end ??= StartEnd(_start.Value);
        }
    }

    private ITimer StartEnd(long start)
    {
        var left = _period - _time.GetElapsedTime(start);
        return _time.CreateTimer(_ => OnEnd(start), null, left > TimeSpan.Zero ? left : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }

    private void OnEnd(long start)
    {
        lock (_gate)
        {
            // An event may have ended this period and started another one while this waited.
            if (_start == start)
            {
                End();
            }
        }
    }

    /// <summary>Tells the events that did not go alone. A single one is told as it is.</summary>
    private void End()
    {
        var others = _count - MostAlone;
        if (others == 1)
        {
            Send(_last!);
        }
        else if (others > 1)
        {
            _ = _sender.SendAsync(() => _texts.Others(others));
        }

        _end?.Dispose();
        (_start, _count, _last, _end) = (null, 0, null, null);
    }

    private void Send(AlertEvent alert) => _ = _sender.SendAsync(() => _texts.Alert(alert));
}
