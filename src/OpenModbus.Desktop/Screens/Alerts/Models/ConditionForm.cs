using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What is chosen about one condition of an alert.</summary>
internal sealed partial class ConditionForm : ObservableObject
{
    private bool _isVariableMissing;

    /// <param name="stored">The condition that it starts from, or null for a new one.</param>
    public ConditionForm(AlertForm form, AlertCondition? stored)
    {
        Form = form;
        var localizer = form.Localizer;
        var number = stored?.Comparison as Comparison.OfNumber;
        Low = new(localizer, number is null ? "" : Texts.Typed(number.Low));
        High = new(localizer, number?.High is { } high ? Texts.Typed(high) : "");
        Hysteresis = new(localizer, Texts.Typed(number?.Hysteresis ?? 0));
        SelectedVariable = Variables.FirstOrDefault(variable => variable.Id == stored?.Variable);
        SelectedComparison = Comparisons.FirstOrDefault(option => option.Value == stored?.Comparison.Kind) ?? SelectedComparison;
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(VariableError));
            OnPropertyChanged(nameof(LimitLabel));
            OnPropertyChanged(nameof(LimitHint));
        };
    }

    public AlertForm Form { get; }

    public Texts Texts => Form.Texts;

    public IReadOnlyList<Variable> Variables => Form.Variables;

    /// <summary>Whether the user just added it, and goes on in it.</summary>
    public bool IsAdded { get; set; }

    /// <summary>Whether the alert has no other condition.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRemove))]
    public partial bool IsAlone { get; set; } = true;

    public bool CanRemove => !IsAlone;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LimitLabel), nameof(LimitHint))]
    public partial Variable? SelectedVariable { get; set; }

    /// <summary>What can be asked about the values of the variable.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LocalizedOption<ComparisonKind>> Comparisons { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNumber), nameof(HasRange), nameof(LimitLabel), nameof(LimitHint))]
    public partial LocalizedOption<ComparisonKind>? SelectedComparison { get; set; }

    /// <summary>Whether it compares with a limit.</summary>
    public bool IsNumber => SelectedComparison?.Value.IsOfNumber() == true;

    /// <summary>Whether it compares with two limits.</summary>
    public bool HasRange => SelectedComparison?.Value.HasRange() == true;

    public string LimitLabel => Texts.LimitLabel(HasRange, Display?.Unit);

    /// <summary>What is not obvious about the number to type, or null.</summary>
    public string? LimitHint => SelectedComparison?.Value == ComparisonKind.Equal && Display?.Decimals is { } decimals ? Texts.ComparedAsShown(decimals) : null;

    /// <summary>The only limit, or the lower one.</summary>
    public InputField Low { get; }

    public InputField High { get; }

    public InputField Hysteresis { get; }

    /// <summary>Why the variable was refused, or null.</summary>
    public string? VariableError => _isVariableMissing ? Texts.VariableRequired : null;

    /// <summary>What tells whether something changed.</summary>
    public string Typed => $"{SelectedVariable?.Id.Value}|{SelectedComparison?.Value}{(IsNumber ? $"|{Low.Text.Trim()}|{(HasRange ? High.Text.Trim() : "")}|{Hysteresis.Text.Trim()}" : "")}";

    private NumberDisplay? Display => (SelectedVariable?.Interpretation as Interpretation.Number)?.Display;

    /// <summary>The condition as it is chosen, or null after marking every wrong field.</summary>
    public AlertCondition? Create()
    {
        MarkVariable(isMissing: SelectedVariable is null);
        return SelectedVariable is { } variable && SelectedComparison is { } selected && CreateComparison(selected.Value) is { } comparison ? new(variable.Id, comparison) : null;
    }

    private Comparison? CreateComparison(ComparisonKind kind)
    {
        if (!kind.IsOfNumber())
        {
            return kind == ComparisonKind.AnyChange ? new Comparison.OfChange() : new Comparison.OfState(kind);
        }

        // Each field is checked alone first, so that every wrong one is marked at once.
        var low = Check(Low);
        var high = HasRange ? Check(High) : null;
        var hysteresis = Hysteresis.Check(Comparison.Create(ComparisonKind.Equal, 0, null, DecimalInput.Parse(Hysteresis.Text)), texts => texts.HysteresisAccepted);
        if (low is null || hysteresis is null || (HasRange && high is null))
        {
            return null;
        }

        var result = Comparison.Create(kind, low.Low, high?.Low, ((Comparison.OfNumber)hysteresis).Hysteresis);
        switch (result.Error)
        {
            case InputError.LimitsReversed:
                High.Refuse(texts => texts.LimitsReversed);
                break;
            case InputError.HysteresisInvalid:
                Hysteresis.Refuse(texts => texts.HysteresisOutside);
                break;
        }

        return result.Value;

        static Comparison.OfNumber? Check(InputField field) =>
            field.Check(Comparison.Create(ComparisonKind.Equal, DecimalInput.Parse(field.Text), null, 0), texts => texts.LimitAccepted) as Comparison.OfNumber;
    }

    private void MarkVariable(bool isMissing)
    {
        _isVariableMissing = isMissing;
        OnPropertyChanged(nameof(VariableError));
    }

    partial void OnSelectedVariableChanged(Variable? value)
    {
        MarkVariable(isMissing: false);
        Offer();
    }

    partial void OnIsAloneChanged(bool value) => Offer();

    partial void OnSelectedComparisonChanged(LocalizedOption<ComparisonKind>? value) => Form.Arrange();

    /// <summary>Offers what fits the variable, and keeps the choice where it still does.</summary>
    private void Offer()
    {
        // The selector forgets its choice together with the old options.
        var chosen = SelectedComparison?.Value;
        Comparisons = SelectedVariable is not { } variable ? [] : [.. ConditionOptions.For(variable.Interpretation, IsAlone).Select(kind => new LocalizedOption<ComparisonKind>(kind, Form.Localizer, texts => texts.ComparisonName(kind)))];
        SelectedComparison = Comparisons.FirstOrDefault(option => option.Value == chosen) ?? Comparisons.FirstOrDefault();
    }
}
