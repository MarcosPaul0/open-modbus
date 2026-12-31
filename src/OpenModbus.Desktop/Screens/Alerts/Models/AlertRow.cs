using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>One alert of the list. The row stays the same while the alert changes, so that the focus stays on it.</summary>
internal sealed class AlertRow(AlertRule alert, IReadOnlyList<Variable> variables, AlertsViewModel list) : ObservableObject
{
    private IReadOnlyList<Variable> _variables = variables;

    public AlertsViewModel List => list;

    public AlertRule Alert { get; private set; } = alert;

    public string Name => Alert.Name.Value;

    /// <summary>What makes it trigger, in one text.</summary>
    public string Conditions => Texts.Joined(
        Alert.Joined,
        [.. Alert.Groups.Select(group => (group.Joined, (IReadOnlyList<string>)[.. group.Conditions.Select(condition => Text(condition))]))]);

    private Texts Texts => list.Texts;

    public void Show(AlertRule alert, IReadOnlyList<Variable> variables)
    {
        (Alert, _variables) = (alert, variables);
        Refresh();
    }

    /// <summary>Shows everything again, as after a change of language.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    private string Text(AlertCondition condition)
    {
        var variable = _variables.Single(variable => variable.Id == condition.Variable);
        return Texts.Condition(variable.Name.Value, condition.Comparison, (variable.Interpretation as Interpretation.Number)?.Display.Unit);
    }
}
