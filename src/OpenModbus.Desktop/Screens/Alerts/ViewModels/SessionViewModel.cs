using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Alerts;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What triggered since the application was opened, over every connection.</summary>
internal sealed partial class SessionViewModel : ObservableObject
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
            OnPropertyChanged(nameof(TabName));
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

    /// <summary>How many events called the user while the list was not on screen, or null when there is none.</summary>
    public string? Unseen => _session.Unseen is > 0 and var count ? Texts.Unseen(count) : null;

    public bool HasUnseen => Unseen is not null;

    /// <summary>The name of the screen of the alerts for a screen reader, which also needs the number.</summary>
    public string TabName => Unseen is { } count ? Texts.AlertsNotSeen(count) : Texts.Alerts;

    /// <summary>A moment with its date, as the clock of the user showed it.</summary>
    public string Moment(DateTimeOffset at) => Texts.Moment(TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone), isToday: false);

    /// <summary>Tells whether the list is on screen.</summary>
    public void Watch(bool isWatched) => _session.Watch(isWatched);

    [RelayCommand(CanExecute = nameof(HasRows))]
    private void Clear() => _session.Clear();

    /// <summary>Adds what is new, removes what is gone and leaves the other rows where they are.</summary>
    private void Show()
    {
        var events = _session.Events;
        var known = Rows.Select(row => row.Event).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var added in events.TakeWhile(alert => !known.Contains(alert)).Reverse())
        {
            Rows.Insert(0, new(added, TimeZoneInfo.ConvertTime(added.At, _time.LocalTimeZone), _localizer));
        }

        // Only the oldest leave, or all of them.
        while (Rows.Count > events.Count)
        {
            Rows.RemoveAt(Rows.Count - 1);
        }

        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(Unseen));
        OnPropertyChanged(nameof(HasUnseen));
        OnPropertyChanged(nameof(TabName));
        ClearCommand.NotifyCanExecuteChanged();
    }
}
