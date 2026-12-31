using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What is chosen about one group of conditions.</summary>
internal sealed class GroupForm : ObservableObject
{
    private readonly Joining _joined;

    /// <param name="variables">The ones that a condition can compare.</param>
    /// <param name="stored">The group that it starts from, or null for one with a new condition.</param>
    public GroupForm(Localizer localizer, IReadOnlyList<Variable> variables, ConditionGroup? stored)
    {
        _joined = stored?.Joined ?? Joining.All;
        Conditions = stored is null
            ? [new(localizer, variables, null)]
            : [.. stored.Conditions.Select(condition => new ConditionForm(localizer, variables, condition))];
    }

    public ObservableCollection<ConditionForm> Conditions { get; }

    /// <summary>What tells whether something changed.</summary>
    public string Typed => $"{_joined}({string.Join(';', Conditions.Select(condition => condition.Typed))})";

    /// <summary>The group as it is chosen, or null after marking every wrong field.</summary>
    public ConditionGroup? Create()
    {
        List<AlertCondition> conditions = [.. Conditions.Select(condition => condition.Create()).ToList().OfType<AlertCondition>()];
        return conditions.Count == Conditions.Count ? new(_joined, conditions) : null;
    }
}
