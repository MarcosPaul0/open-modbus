using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>What is typed about a variable.</summary>
internal sealed partial class VariableForm : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly Variable? _stored;
    private readonly Choices _initial;

    /// <param name="stored">The variable that it starts from, or null for a new one.</param>
    public VariableForm(Localizer localizer, Variable? stored)
    {
        (_localizer, _stored) = (localizer, stored);
        var number = stored?.Interpretation as Interpretation.Number;
        var text = stored?.Interpretation as Interpretation.Text;
        var bit = stored?.Interpretation as Interpretation.Bit;
        _initial = new(
            stored?.Range.Area ?? ModbusArea.HoldingRegisters,
            stored?.Base ?? AddressBase.Zero,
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
        Scale = new(localizer, Typed((number?.Conversion ?? Conversion.None).Scale));
        Offset = new(localizer, Typed((number?.Conversion ?? Conversion.None).Offset));
        Unit = new(localizer, number?.Display.Unit ?? "");
        Decimals = new(localizer, $"{number?.Display.Decimals}");
        Registers = new(localizer, $"{text?.Length.Value ?? 1}");
        Name = new(localizer, stored?.Name.Value ?? "");
        Description = new(localizer, stored?.Description.Value ?? "");
        Address = new(localizer, $"{stored?.Range.Start.ToEntered(stored.Base) ?? 0}");
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SentAddress));
        };
        Registers.PropertyChanged += (_, change) =>
        {
            // Where the last address of the text is depends on it.
            if (change.PropertyName == nameof(InputField.Text))
            {
                Address.Accept();
            }
        };
        Address.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(InputField.Text))
            {
                OnPropertyChanged(nameof(SentAddress));
            }
        };
    }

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

    [ObservableProperty]
    public partial bool SwapsBytes { get; set; }

    [ObservableProperty]
    public partial bool IsObserved { get; set; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged =>
        new[] { Name, Description, Address, Scale, Offset, Unit, Decimals, Bit, Registers }.Any(typed => typed.IsChanged)
        || new Choices(SelectedArea.Value, SelectedBase.Value, SelectedInterpretation.Value, Order, SwapsBytes, IsObserved) != _initial;

    private RegisterOrder Order => Orders.Single(option => option.IsSelected).Order;

    /// <summary>The variable as it is typed, or null after marking every wrong field.</summary>
    public Variable? Create()
    {
        var name = Name.Check(VariableName.Create(Name.Text), texts => texts.NameLength(VariableName.MaxLength));
        var description = Description.Check(VariableDescription.Create(Description.Text), texts => texts.TextLength(VariableDescription.MaxLength));
        var interpretation = CheckInterpretation();
        var address = CheckAddress(interpretation?.Quantity ?? 1);
        return name is null || description is null || interpretation is null || address is null
            ? null
            : Variable.Create(_stored?.Id ?? VariableId.New(), name, description, SelectedArea.Value, address, SelectedBase.Value, interpretation, IsObserved).Value;
    }

    private Interpretation? CheckInterpretation()
    {
        if (IsState)
        {
            return new Interpretation.State();
        }

        if (TypeOf(SelectedInterpretation.Value) is { } type)
        {
            return CheckNumber(type);
        }

        if (IsText)
        {
            return Registers.Check(TextLength.Create(Registers.Number), texts => texts.AcceptedRange(1, TextLength.Max)) is { } length
                ? new Interpretation.Text(length, SwapsBytes)
                : null;
        }

        return Bit.Check(BitNumber.Create(Bit.Number), texts => texts.AcceptedRange(0, BitNumber.Max)) is { } position ? new Interpretation.Bit(position) : null;
    }

    private Interpretation.Number? CheckNumber(NumberType type)
    {
        // Each field is checked with the others neutral, so that every wrong one is marked at once.
        var scale = Scale.Check(Conversion.Create(DecimalInput.Parse(Scale.Text), 0), texts => texts.ScaleAccepted);
        var offset = Offset.Check(Conversion.Create(1, DecimalInput.Parse(Offset.Text)), texts => texts.OffsetAccepted);
        var unit = Unit.Check(NumberDisplay.Create(null, Unit.Text), texts => texts.TextLength(NumberDisplay.MaxUnitLength));
        var decimals = Decimals.Check(NumberDisplay.Create(string.IsNullOrWhiteSpace(Decimals.Text) ? null : Decimals.Number, ""), texts => texts.AcceptedRange(0, NumberDisplay.MaxDecimals));
        return scale is null || offset is null || unit is null || decimals is null
            ? null
            : new(type, Order, Conversion.Create(scale.Scale, offset.Offset).Value, NumberDisplay.Create(decimals.Decimals, unit.Unit).Value);
    }

    /// <summary>A stored number as the user would type it in the language in use.</summary>
    private string Typed(decimal number) => number.ToString("0.##########", Texts.Numbers);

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

    /// <param name="quantity">How many addresses the value takes, all of which must exist.</param>
    private ModbusAddress? CheckAddress(int quantity)
    {
        var first = (int)SelectedBase.Value;
        var last = ModbusAddress.Max + 1 - quantity;
        var entered = EnteredAddress();
        return Address.Check(entered.Value?.Value > last ? InputError.AddressOutOfRange : entered, texts => texts.AcceptedRange(first, last + first));
    }

    partial void OnSelectedAreaChanged(LocalizedOption<ModbusArea> value) => Address?.Accept();

    partial void OnSelectedBaseChanged(LocalizedOption<AddressBase> value) => Address?.Accept();

    // Where the last address of the value is depends on it.
    partial void OnSelectedInterpretationChanged(LocalizedOption<InterpretationKind> value) => Address?.Accept();

    /// <summary>Everything that is chosen and not typed.</summary>
    private sealed record Choices(ModbusArea Area, AddressBase Base, InterpretationKind Kind, RegisterOrder Order, bool SwapsBytes, bool IsObserved);
}
