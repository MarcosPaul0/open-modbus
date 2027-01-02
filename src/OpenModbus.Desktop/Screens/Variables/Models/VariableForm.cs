using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>What is typed about a variable.</summary>
internal sealed partial class VariableForm : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly Variable? _stored;
    private readonly ReadingOptions _reading;
    private readonly Choices _initial;
    private Func<Texts, string>? _interpretationError;

    /// <param name="reading">How the connection reads its variables.</param>
    /// <param name="stored">The variable that it starts from, or null for a new one.</param>
    /// <param name="start">Where a new variable starts, or null for the first address.</param>
    public VariableForm(Localizer localizer, ReadingOptions reading, Variable? stored, (ModbusArea Area, ModbusAddress Address, AddressBase Base)? start)
    {
        (_localizer, _reading, _stored) = (localizer, reading, stored);
        var number = stored?.Interpretation as Interpretation.Number;
        var text = stored?.Interpretation as Interpretation.Text;
        var bit = stored?.Interpretation as Interpretation.Bit;
        _initial = new(
            stored?.Range.Area ?? start?.Area ?? ModbusArea.HoldingRegisters,
            stored?.Base ?? start?.Base ?? AddressBase.Zero,
            text is not null ? InterpretationKind.Text : bit is not null ? InterpretationKind.Bit : KindOf(number?.Type ?? NumberType.UInt16),
            number?.Order ?? RegisterOrder.Abcd,
            text?.SwapsBytes ?? false,
            stored?.IsObserved ?? true);
        Areas = ModbusOptions.Areas(localizer);
        AddressBases = ModbusOptions.Bases(localizer);
        SelectedArea = Areas.Single(option => option.Value == _initial.Area);
        SelectedBase = AddressBases.Single(option => option.Value == _initial.Base);
        Interpretations = [.. Enum.GetValues<InterpretationKind>().Select(kind => new LocalizedOption<InterpretationKind>(kind, localizer, texts => NameOf(kind, texts)))];
        SelectedInterpretation = Interpretations.Single(option => option.Value == _initial.Kind);
        Orders = [.. Enum.GetValues<RegisterOrder>().Select(order => new OrderOption(order, order == _initial.Order, localizer))];
        SwapsBytes = _initial.SwapsBytes;
        IsObserved = _initial.IsObserved;
        Bit = new(localizer, $"{bit?.Position.Value ?? 0}");
        Scale = new(localizer, localizer.Texts.Typed((number?.Conversion ?? Conversion.None).Scale));
        Offset = new(localizer, localizer.Texts.Typed((number?.Conversion ?? Conversion.None).Offset));
        Unit = new(localizer, number?.Display.Unit ?? "");
        Decimals = new(localizer, $"{number?.Display.Decimals}");
        Registers = new(localizer, $"{text?.Length.Value ?? 1}");
        Interval = new(localizer, $"{stored?.Interval?.Value}");
        Name = new(localizer, stored?.Name.Value ?? "");
        Description = new(localizer, stored?.Description.Value ?? "");
        Address = new(localizer, $"{(stored?.Range.Start ?? start?.Address)?.ToEntered(_initial.Base) ?? 0}");
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SentAddress));
            OnPropertyChanged(nameof(IntervalHint));
            OnPropertyChanged(nameof(InterpretationError));
        };
        foreach (var field in Fields)
        {
            field.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(InputField.Text))
                {
                    OnTyped(field);
                }
            };
        }

        foreach (var order in Orders)
        {
            order.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(OrderOption.IsSelected) && order.IsSelected)
                {
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            };
        }
    }

    /// <summary>Something that may change the value of the variable, or how it is written, is another one now.</summary>
    public event EventHandler? Changed;

    public Texts Texts => _localizer.Texts;

    public InputField Name { get; }

    public InputField Description { get; }

    public IReadOnlyList<LocalizedOption<ModbusArea>> Areas { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsState), nameof(IsRegisters), nameof(IsNumber), nameof(HasOrder), nameof(IsText), nameof(IsBit))]
    public partial LocalizedOption<ModbusArea> SelectedArea { get; set; }

    public IReadOnlyList<LocalizedOption<AddressBase>> AddressBases { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SentAddress))]
    public partial LocalizedOption<AddressBase> SelectedBase { get; set; }

    public InputField Address { get; }

    /// <summary>The address that goes to the device for what is typed now.</summary>
    public string? SentAddress => EnteredAddress().Value is { } address ? Texts.WillSendAddress(address.Value) : null;

    public IReadOnlyList<LocalizedOption<InterpretationKind>> Interpretations { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNumber), nameof(HasOrder), nameof(IsText), nameof(IsBit))]
    public partial LocalizedOption<InterpretationKind> SelectedInterpretation { get; set; }

    /// <summary>Why the type of number was refused, or null.</summary>
    public string? InterpretationError => _interpretationError?.Invoke(Texts);

    /// <summary>Whether the area has bits, which leave nothing to interpret.</summary>
    public bool IsState => SelectedArea.Value.IsBits();

    public bool IsRegisters => !IsState;

    public bool IsNumber => IsRegisters && TypeOf(SelectedInterpretation.Value) is not null;

    public bool HasOrder => IsRegisters && TypeOf(SelectedInterpretation.Value)?.Registers() > 1;

    public bool IsText => IsRegisters && SelectedInterpretation.Value == InterpretationKind.Text;

    public bool IsBit => IsRegisters && SelectedInterpretation.Value == InterpretationKind.Bit;

    public IReadOnlyList<OrderOption> Orders { get; }

    /// <summary>What multiplies the number of the device.</summary>
    public InputField Scale { get; }

    /// <summary>What is added after the scale.</summary>
    public InputField Offset { get; }

    public InputField Unit { get; }

    /// <summary>How many decimals are always shown. Blank shows the ones that the number has.</summary>
    public InputField Decimals { get; }

    /// <summary>Which bit of the register it is.</summary>
    public InputField Bit { get; }

    /// <summary>How many registers the text takes.</summary>
    public InputField Registers { get; }

    /// <summary>How often it is read. Blank follows the connection.</summary>
    public InputField Interval { get; }

    public string IntervalHint => Texts.BlankInterval(_reading.Interval.Value);

    [ObservableProperty]
    public partial bool SwapsBytes { get; set; }

    [ObservableProperty]
    public partial bool IsObserved { get; set; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged =>
        Fields.Any(typed => typed.IsChanged)
        || new Choices(SelectedArea.Value, SelectedBase.Value, SelectedInterpretation.Value, Order, SwapsBytes, IsObserved) != _initial;

    /// <summary>What decides which addresses are read. A value read for another one says nothing about this one.</summary>
    public object Asked => (SelectedArea.Value, SelectedBase.Value, SelectedInterpretation.Value, Address.Text.Trim(), IsText ? Registers.Text.Trim() : "");

    private InputField[] Fields => [Name, Description, Address, Scale, Offset, Unit, Decimals, Bit, Registers, Interval];

    private RegisterOrder Order => Orders.Single(option => option.IsSelected).Order;

    /// <summary>The variable as it is typed, or null after marking every wrong field.</summary>
    public Variable? Create()
    {
        var name = Name.Check(VariableName.Create(Name.Text), texts => texts.NameLength(VariableName.MaxLength));
        var description = Description.Check(VariableDescription.Create(Description.Text), texts => texts.TextLength(VariableDescription.MaxLength));
        var interpretation = CreateInterpretation(marks: true);
        var address = CheckAddress(interpretation?.Quantity ?? 1);
        var interval = CheckInterval();
        return name is null || description is null || interpretation is null || address is null || !interval.IsAccepted
            ? null
            : Variable.Create(_stored?.Id ?? VariableId.New(), name, description, SelectedArea.Value, address, SelectedBase.Value, interpretation, interval.Value, IsObserved).Value;
    }

    /// <summary>What to read for a test, which needs no name. Null after marking every wrong field.</summary>
    public ReadRange? CreateRange()
    {
        var interpretation = CreateInterpretation(marks: true);
        var address = CheckAddress(interpretation?.Quantity ?? 1);
        return interpretation is null || address is null ? null : ReadRange.Create(SelectedArea.Value, address, interpretation.Quantity).Value;
    }

    /// <summary>The interpretation as it is typed, or null while a field is wrong.</summary>
    /// <param name="marks">Whether to mark the wrong fields.</param>
    /// <param name="order">An order to try, in place of the selected one.</param>
    public Interpretation? CreateInterpretation(bool marks, RegisterOrder? order = null)
    {
        if (IsState)
        {
            return new Interpretation.State();
        }

        if (TypeOf(SelectedInterpretation.Value) is { } type)
        {
            // Everything is checked, so that every wrong field is marked at once.
            var number = CreateNumber(type, order ?? Order, marks);
            return Fits(type.Registers(), marks) ? number : null;
        }

        if (IsText)
        {
            return Take(Registers, TextLength.Create(Registers.Number), marks, texts => texts.AcceptedRange(1, TextLength.Max)) is { } length && Fits(length.Value, marks)
                ? new Interpretation.Text(length, SwapsBytes)
                : null;
        }

        return Take(Bit, BitNumber.Create(Bit.Number), marks, texts => texts.AcceptedRange(0, BitNumber.Max)) is { } position ? new Interpretation.Bit(position) : null;
    }

    /// <summary>Marks what defines the size of the value, which does not fit in the largest request of the connection.</summary>
    public void RefuseSize(int registers)
    {
        var limit = _reading.Grouping.MaxRegisters;
        if (IsText)
        {
            Registers.Refuse(texts => texts.LargerThanLimit(registers, limit));
        }
        else
        {
            SetInterpretationError(texts => texts.LargerThanLimit(registers, limit));
        }
    }

    /// <summary>Marks what gives the kind of the value, which some alerts compare.</summary>
    /// <returns>Whether that field is on the form.</returns>
    public bool RefuseKind(IReadOnlyList<AlertRule> alerts)
    {
        SetInterpretationError(texts => texts.UsedByAlerts(alerts));
        return IsRegisters;
    }

    private bool Fits(int registers, bool marks)
    {
        var fits = registers <= _reading.Grouping.MaxRegisters;
        if (!fits && marks)
        {
            RefuseSize(registers);
        }

        return fits;
    }

    private void SetInterpretationError(Func<Texts, string>? error)
    {
        _interpretationError = error;
        OnPropertyChanged(nameof(InterpretationError));
    }

    private static T? Take<T>(InputField field, Result<T> result, bool marks, Func<Texts, string> error)
        where T : class => marks ? field.Check(result, error) : result.Value;

    private Interpretation.Number? CreateNumber(NumberType type, RegisterOrder order, bool marks)
    {
        // Each field is checked with the others neutral, so that every wrong one is marked at once.
        var scale = Take(Scale, Conversion.Create(DecimalInput.Parse(Scale.Text), 0), marks, texts => texts.ScaleAccepted);
        var offset = Take(Offset, Conversion.Create(1, DecimalInput.Parse(Offset.Text)), marks, texts => texts.OffsetAccepted);
        var unit = Take(Unit, NumberDisplay.Create(null, Unit.Text), marks, texts => texts.TextLength(NumberDisplay.MaxUnitLength));
        var decimals = Take(Decimals, NumberDisplay.Create(string.IsNullOrWhiteSpace(Decimals.Text) ? null : Decimals.Number, ""), marks, texts => texts.AcceptedRange(0, NumberDisplay.MaxDecimals));
        return scale is null || offset is null || unit is null || decimals is null
            ? null
            : new(type, order, Conversion.Create(scale.Scale, offset.Offset).Value, NumberDisplay.Create(decimals.Decimals, unit.Unit).Value);
    }

    private static NumberType? TypeOf(InterpretationKind kind) => kind switch
    {
        InterpretationKind.Text or InterpretationKind.Bit => null,
        _ => Enum.Parse<NumberType>($"{kind}"),
    };

    private static InterpretationKind KindOf(NumberType type) => Enum.Parse<InterpretationKind>($"{type}");

    private static string NameOf(InterpretationKind kind, Texts texts) => kind switch
    {
        InterpretationKind.Text => texts.AsciiText,
        InterpretationKind.Bit => texts.SingleBit,
        _ => texts.NumberName(TypeOf(kind)!.Value),
    };

    private Result<ModbusAddress> EnteredAddress() => ModbusAddress.Create(Address.Number, SelectedBase.Value);

    private (bool IsAccepted, ReadInterval? Value) CheckInterval()
    {
        if (string.IsNullOrWhiteSpace(Interval.Text))
        {
            return (true, null);
        }

        var interval = Interval.Check(ReadInterval.Create(Interval.Number), texts => texts.BlankOrRange(ReadInterval.Min, ReadInterval.Max));
        return (interval is not null, interval);
    }

    /// <param name="quantity">How many addresses the value takes, all of which must exist.</param>
    private ModbusAddress? CheckAddress(int quantity)
    {
        var first = (int)SelectedBase.Value;
        var last = ModbusAddress.Max + 1 - quantity;
        var entered = EnteredAddress();
        return Address.Check(entered.Value?.Value > last ? InputError.AddressOutOfRange : entered, texts => texts.AcceptedRange(first, last + first));
    }

    partial void OnSelectedAreaChanged(LocalizedOption<ModbusArea> value) => OnRangeChanged();

    partial void OnSelectedBaseChanged(LocalizedOption<AddressBase> value) => OnRangeChanged();

    partial void OnSelectedInterpretationChanged(LocalizedOption<InterpretationKind> value)
    {
        SetInterpretationError(null);
        OnRangeChanged();
    }

    partial void OnSwapsBytesChanged(bool value) => Changed?.Invoke(this, EventArgs.Empty);

    private void OnTyped(InputField field)
    {
        if (field == Address)
        {
            OnPropertyChanged(nameof(SentAddress));
        }

        if (field == Registers)
        {
            OnRangeChanged();
        }
        else
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Which addresses are accepted depends on all of them, so changing one clears the old error.</summary>
    private void OnRangeChanged()
    {
        // The constructor selects the first options before the fields exist.
        Address?.Accept();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Everything that is chosen and not typed.</summary>
    private sealed record Choices(ModbusArea Area, AddressBase Base, InterpretationKind Kind, RegisterOrder Order, bool SwapsBytes, bool IsObserved);
}
