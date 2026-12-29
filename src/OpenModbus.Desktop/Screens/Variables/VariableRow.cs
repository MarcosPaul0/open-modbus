using System.Globalization;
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
    private VariableReading? _reading;

    public VariablesViewModel Table => table;

    public Variable Variable { get; private set; } = variable;

    public string Name => Variable.Name.Value;

    public string? Description => Variable.Description.Value is { Length: > 0 } text ? text : null;

    public bool IsObserved => Variable.IsObserved;

    public string Area => Texts.AreaName(Variable.Range.Area);

    /// <summary>In the base that the user chose for this variable.</summary>
    public string Address => $"{Variable.Range.Start.ToEntered(Variable.Base)}";

    public string SentAddress => Texts.WillSendAddress(Variable.Range.Start.Value);

    public string Interpretation => Texts.Interpretation(Variable.Interpretation);

    public string? Value => _reading is VariableReading.Value(VariableValue.Exact(var number), _) ? number.ToString(CultureInfo.InvariantCulture) : null;

    /// <summary>What the user should know about the value. A good one needs no words.</summary>
    public string? State => (IsObserved, _reading) switch
    {
        (false, _) => Texts.NotObserved,
        (_, null) => Texts.WaitingForValue,
        (_, VariableReading.Refused(var code)) => Texts.DeviceException(code),
        (_, VariableReading.Value { IsStale: true }) => Texts.OutOfDate,
        _ => null,
    };

    public bool IsRefused => _reading is VariableReading.Refused;

    private Texts Texts => table.Texts;

    public void Show(Variable variable, VariableReading? reading)
    {
        if (variable == Variable && reading == _reading)
        {
            return;
        }

        (Variable, _reading) = (variable, reading);
        Refresh();
    }

    /// <summary>Shows everything again, as after a change of language.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}
