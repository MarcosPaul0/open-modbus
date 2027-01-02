using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What is chosen about one group of conditions.</summary>
internal sealed partial class GroupForm : ObservableObject
{
    /// <param name="stored">The group that it starts from, or null for one with a new condition.</param>
    public GroupForm(AlertForm form, ConditionGroup? stored)
    {
        Form = form;
        Joinings = ConditionOptions.Joinings(form.Localizer);
        SelectedJoining = Joinings.Single(option => option.Value == (stored?.Joined ?? Joining.All));
        Conditions = stored is null
            ? [new(form, null)]
            : [.. stored.Conditions.Select(condition => new ConditionForm(form, condition))];
        Conditions.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsJoined));
        form.Localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Texts));
    }

    public AlertForm Form { get; }

    public Texts Texts => Form.Texts;

    public ObservableCollection<ConditionForm> Conditions { get; }

    /// <summary>Whether there is something to join.</summary>
    public bool IsJoined => Conditions.Count > 1;

    public IReadOnlyList<LocalizedOption<Joining>> Joinings { get; }

    [ObservableProperty]
    public partial LocalizedOption<Joining> SelectedJoining { get; set; }

    /// <summary>What tells whether something changed.</summary>
    public string Typed => $"{(IsJoined ? SelectedJoining.Value : null)}({string.Join(';', Conditions.Select(condition => condition.Typed))})";

    /// <summary>The group as it is chosen, or null after marking every wrong field.</summary>
    public ConditionGroup? Create()
    {
        List<AlertCondition> conditions = [.. Conditions.Select(condition => condition.Create()).ToList().OfType<AlertCondition>()];
        return conditions.Count == Conditions.Count ? new(SelectedJoining.Value, conditions) : null;
    }
}
