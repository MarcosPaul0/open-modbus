using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What is typed about an alert.</summary>
internal sealed partial class AlertForm : ObservableObject
{
    private readonly AlertRule? _stored;
    private readonly string _initial;

    /// <param name="variables">Every variable of the connection.</param>
    /// <param name="stored">The alert that it starts from, or null for a new one.</param>
    public AlertForm(Localizer localizer, IReadOnlyList<Variable> variables, AlertRule? stored)
    {
        (Localizer, _stored) = (localizer, stored);
        Variables = ConditionOptions.Comparable(variables);
        Name = new(localizer, stored?.Name.Value ?? "");
        InCondition = new(localizer, $"{stored?.Timing.SecondsInCondition ?? 0}");
        Between = new(localizer, $"{stored?.Timing.SecondsBetween ?? 0}");
        Joinings = ConditionOptions.Joinings(localizer);
        SelectedJoining = Joinings.Single(option => option.Value == (stored?.Joined ?? Joining.All));
        Groups = stored is null ? [new(this, null)] : [.. stored.Groups.Select(group => new GroupForm(this, group))];
        Arrange();
        _initial = Typed;
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Texts));
    }

    public Localizer Localizer { get; }

    public Texts Texts => Localizer.Texts;

    public InputField Name { get; }

    /// <summary>For how many seconds the alert must be true before it triggers.</summary>
    public InputField InCondition { get; }

    /// <summary>How many seconds there are at least from one notification to the next.</summary>
    public InputField Between { get; }

    /// <summary>The ones that a condition can compare.</summary>
    public IReadOnlyList<Variable> Variables { get; }

    public bool HasNoVariable => Variables.Count == 0;

    public ObservableCollection<GroupForm> Groups { get; }

    /// <summary>Whether there are groups to join.</summary>
    public bool IsJoined => Groups.Count > 1;

    public IReadOnlyList<LocalizedOption<Joining>> Joinings { get; }

    /// <summary>How the groups are joined.</summary>
    [ObservableProperty]
    public partial LocalizedOption<Joining> SelectedJoining { get; set; }

    /// <summary>Whether its only condition is about any change, which no other one can join.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddConditionCommand), nameof(AddGroupCommand))]
    public partial bool IsAnyChange { get; private set; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged => Typed != _initial;

    private IReadOnlyList<ConditionForm> Conditions => [.. Groups.SelectMany(group => group.Conditions)];

    private bool CanAdd => !IsAnyChange && Conditions.Count < AlertRule.MaxConditions;

    private string Typed => $"{Name.Text.Trim()}|{InCondition.Text.Trim()}|{Between.Text.Trim()}|{(IsJoined ? SelectedJoining.Value : null)}|{string.Join('|', Groups.Select(group => group.Typed))}";

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void AddCondition(GroupForm group)
    {
        group.Conditions.Add(new(this, null) { IsAdded = true });
        Arrange();
    }

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void AddGroup()
    {
        var group = new GroupForm(this, null);
        group.Conditions[0].IsAdded = true;
        Groups.Add(group);
        Arrange();
    }

    /// <summary>Takes a condition away, and its group with the last one.</summary>
    [RelayCommand]
    private void RemoveCondition(ConditionForm condition)
    {
        var group = Groups.Single(group => group.Conditions.Contains(condition));
        group.Conditions.Remove(condition);
        if (group.Conditions.Count == 0)
        {
            Groups.Remove(group);
        }

        Arrange();
    }

    /// <summary>Shows what depends on how many conditions there are and on what they compare.</summary>
    public void Arrange()
    {
        // A condition tells what it compares while the first ones are still being made.
        if (Groups is null)
        {
            return;
        }

        var conditions = Conditions;
        foreach (var condition in conditions)
        {
            condition.IsAlone = conditions.Count == 1;
        }

        IsAnyChange = conditions.Any(condition => condition.SelectedComparison?.Value == ComparisonKind.AnyChange);
        OnPropertyChanged(nameof(IsJoined));
        AddConditionCommand.NotifyCanExecuteChanged();
        AddGroupCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The alert as it is typed, or null after marking every wrong field.</summary>
    public AlertRule? Create()
    {
        var name = Name.Check(AlertName.Create(Name.Text), texts => texts.NameLength(AlertName.MaxLength));
        List<ConditionGroup> groups = [.. Groups.Select(group => group.Create()).ToList().OfType<ConditionGroup>()];
        // Each time is checked alone first, so that both are marked at once.
        var inCondition = InCondition.Check(AlertTiming.Create(InCondition.Number, 0), Accepted);
        var between = Between.Check(AlertTiming.Create(0, Between.Number), Accepted);
        return name is null || groups.Count != Groups.Count || inCondition is null || between is null
            ? null
            : AlertRule.Create(_stored?.Id ?? AlertId.New(), name, SelectedJoining.Value, groups, AlertTiming.Create(inCondition.SecondsInCondition, between.SecondsBetween).Value!, _stored?.IsEnabled ?? true).Value;

        static string Accepted(Texts texts) => texts.AcceptedRange(0, AlertTiming.MaxSeconds);
    }
}
