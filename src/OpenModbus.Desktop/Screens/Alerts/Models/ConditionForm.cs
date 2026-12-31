using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What is chosen about one condition of an alert.</summary>
internal sealed partial class ConditionForm : ObservableObject
{
    private readonly Localizer _localizer;
    private bool _isVariableMissing;

    /// <param name="variables">The ones that a condition can compare.</param>
    /// <param name="stored">The condition that it starts from, or null for a new one.</param>
    public ConditionForm(Localizer localizer, IReadOnlyList<Variable> variables, AlertCondition? stored)
    {
        (_localizer, Variables) = (localizer, variables);
        SelectedVariable = variables.FirstOrDefault(variable => variable.Id == stored?.Variable);
        SelectedComparison = Comparisons.FirstOrDefault(option => option.Value == stored?.Comparison.Kind) ?? SelectedComparison;
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(VariableError));
        };
    }

    public Texts Texts => _localizer.Texts;

    public IReadOnlyList<Variable> Variables { get; }

    [ObservableProperty]
    public partial Variable? SelectedVariable { get; set; }

    /// <summary>What can be asked about the values of the variable.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LocalizedOption<ComparisonKind>> Comparisons { get; private set; } = [];

    [ObservableProperty]
    public partial LocalizedOption<ComparisonKind>? SelectedComparison { get; set; }

    /// <summary>Why the variable was refused, or null.</summary>
    public string? VariableError => _isVariableMissing ? Texts.VariableRequired : null;

    /// <summary>What tells whether something changed.</summary>
    public string Typed => $"{SelectedVariable?.Id.Value}|{SelectedComparison?.Value}";

    /// <summary>The condition as it is chosen, or null after marking what is missing.</summary>
    public AlertCondition? Create()
    {
        MarkVariable(isMissing: SelectedVariable is null);
        return SelectedVariable is { } variable && SelectedComparison is { } comparison ? new(variable.Id, new Comparison.OfState(comparison.Value)) : null;
    }

    private void MarkVariable(bool isMissing)
    {
        _isVariableMissing = isMissing;
        OnPropertyChanged(nameof(VariableError));
    }

    partial void OnSelectedVariableChanged(Variable? value)
    {
        MarkVariable(isMissing: false);
        Comparisons = value is null ? [] : [.. ConditionOptions.For(value.Interpretation).Select(kind => new LocalizedOption<ComparisonKind>(kind, _localizer, texts => texts.ComparisonName(kind)))];

        // The selector forgets its choice together with the old options.
        SelectedComparison = Comparisons.Count > 0 ? Comparisons[0] : null;
    }
}
