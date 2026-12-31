using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Application.Alerts;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>Something that triggered, as the list of the session shows it.</summary>
/// <param name="at">The moment in the zone of the user.</param>
internal sealed class EventRow(AlertEvent alert, DateTimeOffset at, Localizer localizer) : ObservableObject
{
    public AlertEvent Event => alert;

    /// <summary>With the date, because the list may be of more than one day.</summary>
    public string Time => Texts.Moment(at, isToday: false);

    public string Name => alert.Alert ?? Texts.CommunicationAlert;

    public string Connection => alert.Connection;

    /// <summary>Why the user was not called, or null when it was notified.</summary>
    public string? Delivery => Texts.NotDelivered(alert.Delivery);

    /// <summary>What caused it, one line for each condition or fact.</summary>
    public IReadOnlyList<string> Details => alert.Cause switch
    {
        AlertCause.Conditions(_, var groups) => [.. groups.SelectMany(group => group.Conditions).Select(Texts.ConditionFound)],
        AlertCause.Loss(var reason, var settings, var gone) => [Texts.Dropped(Texts.Failure(reason, settings)), Texts.GoneFor(gone)],
        AlertCause.Return(var reason, var settings, var gone) => [Texts.Answering, Texts.GoneFor(gone), Texts.Dropped(Texts.Failure(reason, settings))],
        _ => throw new InvalidOperationException($"Unknown cause: {alert.Cause}"),
    };

    private Texts Texts => localizer.Texts;

    /// <summary>Shows everything again, as after a change of language.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}
