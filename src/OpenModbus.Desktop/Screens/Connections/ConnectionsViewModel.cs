using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Connections;

internal sealed partial class ConnectionsViewModel : ObservableObject
{
    private readonly DeviceSession _session;
    private readonly Localizer _localizer;

    public ConnectionsViewModel(DeviceSession session, Localizer localizer)
    {
        (_session, _localizer) = (session, localizer);
        Areas =
        [
            new(ModbusArea.Coils, localizer, texts => texts.Coils),
            new(ModbusArea.DiscreteInputs, localizer, texts => texts.DiscreteInputs),
            new(ModbusArea.HoldingRegisters, localizer, texts => texts.HoldingRegisters),
            new(ModbusArea.InputRegisters, localizer, texts => texts.InputRegisters),
        ];
        SelectedArea = Areas[2];
        AddressBases =
        [
            new(AddressBase.Zero, localizer, texts => texts.BaseZero),
            new(AddressBase.One, localizer, texts => texts.BaseOne),
        ];
        SelectedBase = AddressBases[0];
    }

    public Texts Texts => _localizer.Texts;

    public IReadOnlyList<LocalizedOption<ModbusArea>> Areas { get; }

    public IReadOnlyList<LocalizedOption<AddressBase>> AddressBases { get; }

    [ObservableProperty]
    public partial string Host { get; set; } = "";

    [ObservableProperty]
    public partial string Port { get; set; } = "502";

    [ObservableProperty]
    public partial string Unit { get; set; } = "1";

    [ObservableProperty]
    public partial string Timeout { get; set; } = "1000";

    [ObservableProperty]
    public partial LocalizedOption<ModbusArea> SelectedArea { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SentAddress))]
    public partial LocalizedOption<AddressBase> SelectedBase { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SentAddress))]
    public partial string Address { get; set; } = "0";

    /// <summary>The address that goes to the device for what is typed now.</summary>
    public string? SentAddress => EnteredAddress().Value is { } address ? Texts.WillSendAddress(address.Value) : null;

    [ObservableProperty]
    public partial string Quantity { get; set; } = "10";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBits), nameof(ShowsRegisters))]
    public partial IReadOnlyList<ReadRow> Rows { get; private set; } = [];

    public bool ShowsBits => Rows is [BitReadRow, ..];

    public bool ShowsRegisters => Rows is [RegisterReadRow, ..];

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [RelayCommand]
    private async Task ReadAsync(CancellationToken cancellationToken)
    {
        if (CreateSettings() is not { } settings || CreateRange() is not { } range)
        {
            Message = Texts.ReadFailed;
            return;
        }

        var addressBase = SelectedBase.Value;
        switch (await _session.ReadAsync(settings, range, cancellationToken))
        {
            case ReadOutcome.Values(var values):
                Message = null;
                Rows = CreateRows(values, range, addressBase);
                break;
            case ReadOutcome.Failed:
                Rows = [];
                Message = Texts.ReadFailed;
                break;
        }
    }

    private static IReadOnlyList<ReadRow> CreateRows(IReadOnlyList<ushort> values, ReadRange range, AddressBase addressBase)
    {
        var entered = range.Start.ToEntered(addressBase);
        var sent = range.Start.Value;
        return range.Area.IsBits()
            ? [.. values.Select((value, index) => new BitReadRow(entered + index, sent + index, value))]
            : [.. values.Select((value, index) => new RegisterReadRow(entered + index, sent + index, new RegisterValue(value)))];
    }

    private Result<ModbusAddress> EnteredAddress() => ModbusAddress.Create(Parse(Address), SelectedBase.Value);

    private TcpSettings? CreateSettings() =>
        ServerHost.Create(Host).Value is { } host
        && TcpPort.Create(Parse(Port)).Value is { } port
        && UnitId.Create(Parse(Unit)).Value is { } unit
        && ResponseTimeout.Create(Parse(Timeout)).Value is { } timeout
            ? new TcpSettings(new TcpEndpoint(host, port), unit, timeout)
            : null;

    private ReadRange? CreateRange() =>
        EnteredAddress().Value is { } start
            ? ReadRange.Create(SelectedArea.Value, start, Parse(Quantity)).Value
            : null;

    // No field accepts a negative number, so -1 is refused by every rule of the domain.
    private static int Parse(string entered) =>
        int.TryParse(entered.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
