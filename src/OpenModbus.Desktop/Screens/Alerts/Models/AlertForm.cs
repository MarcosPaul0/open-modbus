using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What is typed about an alert.</summary>
internal sealed class AlertForm : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly AlertRule? _stored;
    private readonly string _initial;

    /// <param name="variables">Every variable of the connection.</param>
    /// <param name="stored">The alert that it starts from, or null for a new one.</param>
    public AlertForm(Localizer localizer, IReadOnlyList<Variable> variables, AlertRule? stored)
    {
        (_localizer, _stored) = (localizer, stored);
        var comparable = ConditionOptions.Comparable(variables);
        HasNoVariable = comparable.Count == 0;
        Name = new(localizer, stored?.Name.Value ?? "");
        Groups = stored is null
            ? [new(localizer, comparable, null)]
            : [.. stored.Groups.Select(group => new GroupForm(localizer, comparable, group))];
        _initial = Typed;
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Texts));
    }

    public Texts Texts => _localizer.Texts;

    public InputField Name { get; }

    public ObservableCollection<GroupForm> Groups { get; }

    /// <summary>Whether the connection has nothing that a condition can compare.</summary>
    public bool HasNoVariable { get; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged => Typed != _initial;

    private string Typed => $"{Name.Text.Trim()}|{string.Join('|', Groups.Select(group => group.Typed))}";

    /// <summary>The alert as it is typed, or null after marking every wrong field.</summary>
    public AlertRule? Create()
    {
        var name = Name.Check(AlertName.Create(Name.Text), texts => texts.NameLength(AlertName.MaxLength));
        List<ConditionGroup> groups = [.. Groups.Select(group => group.Create()).ToList().OfType<ConditionGroup>()];
        return name is null || groups.Count != Groups.Count
            ? null
            : AlertRule.Create(_stored?.Id ?? AlertId.New(), name, _stored?.Joined ?? Joining.All, groups, _stored?.Timing ?? AlertTiming.None, _stored?.IsEnabled ?? true).Value;
    }
}
