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
    private readonly (ModbusArea Area, AddressBase Base, bool IsObserved) _initial;

    /// <param name="stored">The variable that it starts from, or null for a new one.</param>
    public VariableForm(Localizer localizer, Variable? stored)
    {
        (_localizer, _stored) = (localizer, stored);
        _initial = (stored?.Range.Area ?? ModbusArea.HoldingRegisters, stored?.Base ?? AddressBase.Zero, stored?.IsObserved ?? true);
        Areas = ModbusOptions.Areas(localizer);
        AddressBases = ModbusOptions.Bases(localizer);
        SelectedArea = Areas.Single(option => option.Value == _initial.Area);
        SelectedBase = AddressBases.Single(option => option.Value == _initial.Base);
        IsObserved = _initial.IsObserved;
        Name = new(localizer, stored?.Name.Value ?? "");
        Description = new(localizer, stored?.Description.Value ?? "");
        Address = new(localizer, $"{stored?.Range.Start.ToEntered(stored.Base) ?? 0}");
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SentAddress));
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
    public partial LocalizedOption<ModbusArea> SelectedArea { get; set; }

    public IReadOnlyList<LocalizedOption<AddressBase>> AddressBases { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SentAddress))]
    public partial LocalizedOption<AddressBase> SelectedBase { get; set; }

    public InputField Address { get; }

    /// <summary>The address that goes to the device for what is typed now.</summary>
    public string? SentAddress => EnteredAddress().Value is { } address ? Texts.WillSendAddress(address.Value) : null;

    [ObservableProperty]
    public partial bool IsObserved { get; set; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged =>
        new[] { Name, Description, Address }.Any(typed => typed.IsChanged)
        || (SelectedArea.Value, SelectedBase.Value, IsObserved) != _initial;

    /// <summary>The variable as it is typed, or null after marking every wrong field.</summary>
    public Variable? Create()
    {
        var name = Name.Check(VariableName.Create(Name.Text), texts => texts.NameLength(VariableName.MaxLength));
        var description = Description.Check(VariableDescription.Create(Description.Text), texts => texts.TextLength(VariableDescription.MaxLength));
        var interpretation = new Interpretation.Number(NumberType.UInt16);
        var address = CheckAddress(interpretation.Quantity);
        return name is null || description is null || address is null
            ? null
            : Variable.Create(_stored?.Id ?? VariableId.New(), name, description, SelectedArea.Value, address, SelectedBase.Value, interpretation, IsObserved).Value;
    }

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
}
