using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Alerts;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>One alert of the list, of any kind. The row stays the same while the alert changes, so that the focus stays on it.</summary>
internal abstract partial class AlertItem(AlertsViewModel list) : ObservableObject
{
    public AlertsViewModel List => list;

    /// <summary>Null for the alert about the communication.</summary>
    public abstract AlertId? Id { get; }

    public abstract string Name { get; }

    /// <summary>What makes it trigger, in one text.</summary>
    public abstract string Conditions { get; }

    public abstract bool IsEnabled { get; }

    public abstract bool CanRemove { get; }

    protected abstract DateTimeOffset? SilencedUntil { get; }

    /// <summary>What the row shows, all of the same moment.</summary>
    public AlertStatus Status { get; private set; } = new(AlertState.Disabled, []);

    public string State => Texts.AlertStateName(Status.State);

    public BadgeTone StateTone => Status.State switch
    {
        AlertState.Active => BadgeTone.Alert,
        AlertState.Normal => BadgeTone.Success,
        _ => BadgeTone.Neutral,
    };

    /// <summary>Which variables have no current value and why, or null when all of them have one.</summary>
    public string? Unavailable => Status.Unavailable.Count == 0 ? null : string.Join("; ", Status.Unavailable.Select(variable => Texts.Unavailable(variable)));

    public bool CanObserve => Status.Unavailable.Any(variable => variable.Reason == Unavailability.NotObserved);

    public bool IsSilenced { get; private set; }

    public string? Silence => IsSilenced ? Texts.SilencedUntil(list.Session.Moment(SilencedUntil!.Value)) : null;

    public string ToggleText => IsEnabled ? Texts.Disable : Texts.Enable;

    protected Texts Texts => list.Texts;

    /// <summary>Follows what the alert is doing.</summary>
    /// <returns>When the silence ends, or null when there is none.</returns>
    public DateTimeOffset? Show(AlertStatus status, DateTimeOffset now)
    {
        var isSilenced = SilencedUntil > now;
        if (status != Status || isSilenced != IsSilenced)
        {
            (Status, IsSilenced) = (status, isSilenced);
            Refresh();
        }

        return isSilenced ? SilencedUntil : null;
    }

    /// <summary>Shows everything again, as after a change of language.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private Task SilenceForAsync(SilencePeriod period) => list.SilenceAsync(this, period);
}
