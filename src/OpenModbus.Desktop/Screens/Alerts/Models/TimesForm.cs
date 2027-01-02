using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>The two times of an alert, as they are typed.</summary>
internal sealed class TimesForm : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly bool _isCommunication;

    /// <param name="isCommunication">Whether the first time is the one without communication.</param>
    public TimesForm(Localizer localizer, AlertTiming stored, bool isCommunication)
    {
        (_localizer, _isCommunication) = (localizer, isCommunication);
        InCondition = new(localizer, $"{stored.SecondsInCondition}");
        Between = new(localizer, $"{stored.SecondsBetween}");
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(string.Empty);
    }

    public Texts Texts => _localizer.Texts;

    /// <summary>For how many seconds the alert must be true before it triggers.</summary>
    public InputField InCondition { get; }

    public string InConditionLabel => _isCommunication ? Texts.TimeGone : Texts.TimeInCondition;

    public string InConditionHint => _isCommunication ? Texts.TimeGoneHint : Texts.TimeInConditionHint;

    /// <summary>How many seconds there are at least from one notification to the next.</summary>
    public InputField Between { get; }

    /// <summary>What tells whether something changed.</summary>
    public string Typed => $"{InCondition.Text.Trim()}|{Between.Text.Trim()}";

    /// <summary>The times, or null after marking every wrong one.</summary>
    public AlertTiming? Create()
    {
        // Each one is checked alone first, so that both are marked at once.
        var inCondition = InCondition.Check(AlertTiming.Create(InCondition.Number, 0), Accepted);
        var between = Between.Check(AlertTiming.Create(0, Between.Number), Accepted);
        return inCondition is null || between is null ? null : AlertTiming.Create(inCondition.SecondsInCondition, between.SecondsBetween).Value;

        static string Accepted(Texts texts) => texts.AcceptedRange(0, AlertTiming.MaxSeconds);
    }
}
