using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>An alert that the user created.</summary>
internal sealed class AlertRow(AlertRule alert, IReadOnlyList<Variable> variables, AlertsViewModel list) : AlertItem(list)
{
    private IReadOnlyList<Variable> _variables = variables;

    public AlertRule Alert { get; private set; } = alert;

    public override AlertId? Id => Alert.Id;

    public override string Name => Alert.Name.Value;

    public override string Conditions => Texts.Joined(
        Alert.Joined,
        [.. Alert.Groups.Select(group => (group.Joined, (IReadOnlyList<string>)[.. group.Conditions.Select(condition => Text(condition))]))]);

    public override bool IsEnabled => Alert.IsEnabled;

    public override bool CanRemove => true;

    protected override DateTimeOffset? SilencedUntil => Alert.SilencedUntil;

    public void Take(AlertRule alert, IReadOnlyList<Variable> variables)
    {
        (Alert, _variables) = (alert, variables);
        Refresh();
    }

    private string Text(AlertCondition condition)
    {
        var variable = _variables.Single(variable => variable.Id == condition.Variable);
        return Texts.Condition(variable.Name.Value, condition.Comparison, (variable.Interpretation as Interpretation.Number)?.Display.Unit);
    }
}
