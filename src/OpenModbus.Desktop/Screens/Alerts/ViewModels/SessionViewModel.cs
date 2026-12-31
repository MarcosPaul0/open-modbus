using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Application.Alerts;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What triggered since the application was opened, over every connection.</summary>
internal sealed class SessionViewModel : ObservableObject
{
    private readonly SessionAlerts _session;
    private readonly TimeProvider _time;
    private readonly Localizer _localizer;

    public SessionViewModel(SessionAlerts session, TimeProvider time, Localizer localizer)
    {
        (_session, _time, _localizer) = (session, time, localizer);
        var refresh = new PostedRefresh(Show);
        session.Changed += (_, _) => refresh.Request();
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            foreach (var row in Rows)
            {
                row.Refresh();
            }
        };
    }

    public Texts Texts => _localizer.Texts;

    /// <summary>The newest first.</summary>
    public ObservableCollection<EventRow> Rows { get; } = [];

    public bool HasRows => Rows.Count > 0;

    public bool IsEmpty => !HasRows;

    /// <summary>A moment with its date, as the clock of the user showed it.</summary>
    public string Moment(DateTimeOffset at) => Texts.Moment(TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone), isToday: false);

    /// <summary>Adds what is new, and leaves the other rows where they are.</summary>
    private void Show()
    {
        var events = _session.Events;
        var known = Rows.Select(row => row.Event).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var added in events.TakeWhile(alert => !known.Contains(alert)).Reverse())
        {
            Rows.Insert(0, new(added, TimeZoneInfo.ConvertTime(added.At, _time.LocalTimeZone), _localizer));
        }

        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
