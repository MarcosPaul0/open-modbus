using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>
/// One variable of the table and what it gave last. The row stays the same while the variable
/// changes, so that a new value does not take the focus from it.
/// </summary>
internal sealed class VariableRow(Variable variable, VariablesViewModel table) : ObservableObject
{
    private bool? _asked;

    public VariablesViewModel Table => table;

    public Variable Variable { get; private set; } = variable;

    /// <summary>What the row shows, all of the same moment.</summary>
    public VariableStatus Status { get; private set; } = VariableStatus.Unknown;

    /// <summary>The alerts that use it.</summary>
    public VariableAlerts Alerts { get; private set; } = VariableAlerts.None;

    public bool HasBell => Alerts.Bell != BellState.None;

    public bool IsBellActive => Alerts.Bell == BellState.Active;

    public bool IsBellDimmed => Alerts.Bell == BellState.Dimmed;

    public string? BellText => HasBell ? Texts.InAlerts(Alerts.Names, Alerts.Active) : null;

    public string Name => Variable.Name.Value;

    public string? Description => Variable.Description.Value is { Length: > 0 } text ? text : null;

    /// <summary>Whether it is read. A change by the user shows at once, and is undone if it cannot be stored.</summary>
    public bool IsObserved
    {
        get => _asked ?? Variable.IsObserved;
        set
        {
            if (value != IsObserved)
            {
                _asked = value;
                OnPropertyChanged();
                table.Observe(this, value);
            }
        }
    }

    /// <summary>Whether it is the one that the user came to see.</summary>
    public bool IsHighlighted
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Names the checkbox for a screen reader, which does not see the row around it.</summary>
    public string ObservedLabel => $"{Texts.Observed}: {Name}";

    public string Area => Texts.AreaName(Variable.Range.Area);

    /// <summary>In the base that the user chose for this variable.</summary>
    public string Address => $"{Variable.Range.Start.ToEntered(Variable.Base)}";

    public string SentAddress => Texts.WillSendAddress(Variable.Range.Start.Value);

    public string? Interpretation => Texts.Interpretation(Variable.Interpretation);

    /// <summary>How often it is read, and whether that comes from the connection.</summary>
    public string Interval => Variable.Interval is { } own ? Texts.EveryInterval(own.Value) : Texts.EveryIntervalOfConnection(table.Interval.Value);

    private VariableReading? Reading => Status.Reading;

    public string? Value => Reading is VariableReading.Value(var value, _) ? ValueFormat.Show(value, Display, Texts.Numbers) : null;

    public string? Unit => Value is not null && Display?.Unit is { Length: > 0 } unit ? unit : null;

    public string? ValueWithUnit => Unit is null ? Value : $"{Value} {Unit}";

    /// <summary>Whether the value needs smaller letters to show every digit of the largest numbers.</summary>
    public bool IsLong => Value?.Length > 14;

    /// <summary>What the user should know about the value. A good one needs no words.</summary>
    public string? State => (Variable.IsObserved, Reading) switch
    {
        (false, _) => Texts.NotObserved,
        _ when IsPaused => Texts.Paused,
        (_, null) => Texts.WaitingForValue,
        (_, VariableReading.Refused(var code)) => Texts.DeviceException(code),
        (_, VariableReading.Value { IsStale: true }) => Texts.OutOfDate,
        _ => null,
    };

    public bool IsRefused => Reading is VariableReading.Refused;

    public bool IsPaused => Status.IsPaused;

    public bool CanPause => Variable.IsObserved;

    public bool IsRunning => !IsPaused;

    /// <summary>Whether the state is a problem, which one that nobody reads now is not.</summary>
    public bool IsFailing => IsRefused && !IsPaused;

    public string PauseText => IsPaused ? Texts.Resume : Texts.Pause;

    /// <summary>Names the button for a screen reader, which does not see the row around it.</summary>
    public string PauseLabel => $"{PauseText}: {Name}";

    /// <summary>When the value was read or, while the device refuses the variable, when the last one was.</summary>
    public string? Time => Status.ReadAt is not { } at ? null : IsRefused ? Texts.LastValueAt(table.Moment(at)) : table.Moment(at);

    private NumberDisplay? Display => (Variable.Interpretation as Domain.Variables.Interpretation.Number)?.Display;

    private Texts Texts => table.Texts;

    public void Show(Variable variable, VariableStatus status, VariableAlerts alerts)
    {
        if (variable == Variable && status == Status && alerts == Alerts)
        {
            return;
        }

        (Variable, Status, Alerts) = (variable, status, alerts);
        Refresh();
    }

    /// <summary>Shows what is stored, whether or not it is what the user asked for.</summary>
    public void Settle()
    {
        _asked = null;
        Refresh();
    }

    /// <summary>Shows everything again, as after a change of language.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}
