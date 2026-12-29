using System.Diagnostics;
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
    private Func<Texts, string>? _message;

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
        Host = new(localizer, "");
        Port = new(localizer, "502");
        Unit = new(localizer, "1");
        Timeout = new(localizer, "1000");
        Address = new(localizer, "0");
        Quantity = new(localizer, "10");
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SentAddress));
            OnPropertyChanged(nameof(ConnectionState));
            OnPropertyChanged(nameof(Message));
        };
        Address.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(InputField.Text))
            {
                AcceptRange();
            }
        };
    }

    public Texts Texts => _localizer.Texts;

    public IReadOnlyList<LocalizedOption<ModbusArea>> Areas { get; }

    public IReadOnlyList<LocalizedOption<AddressBase>> AddressBases { get; }

    public InputField Host { get; }

    public InputField Port { get; }

    public InputField Unit { get; }

    public InputField Timeout { get; }

    public InputField Address { get; }

    public InputField Quantity { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionState))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    public partial bool IsConnected { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadCommand), nameof(TestCommand), nameof(CancelCommand), nameof(DisconnectCommand))]
    public partial bool IsRunning { get; private set; }

    public string ConnectionState => IsConnected ? Texts.Connected : Texts.Disconnected;

    [ObservableProperty]
    public partial LocalizedOption<ModbusArea> SelectedArea { get; set; }

    [ObservableProperty]
    public partial LocalizedOption<AddressBase> SelectedBase { get; set; }

    /// <summary>The address that goes to the device for what is typed now.</summary>
    public string? SentAddress => EnteredAddress().Value is { } address ? Texts.WillSendAddress(address.Value) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBits), nameof(ShowsRegisters))]
    public partial IReadOnlyList<ReadRow> Rows { get; private set; } = [];

    public bool ShowsBits => Rows is [BitReadRow, ..];

    public bool ShowsRegisters => Rows is [RegisterReadRow, ..];

    /// <summary>What happened to the last operation, in the language in use.</summary>
    public string? Message => _message?.Invoke(Texts);

    /// <summary>Whether <see cref="Message"/> tells that the operation worked, and not why it failed.</summary>
    [ObservableProperty]
    public partial bool IsSuccess { get; private set; }

    [ObservableProperty]
    public partial bool ShowsNothingRead { get; private set; } = true;

    private bool IsIdle => !IsRunning;

    private bool CanDisconnect => IsConnected && IsIdle;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ReadAsync(CancellationToken cancellationToken)
    {
        // Both run, so that every wrong field is marked at once.
        var (settings, range) = (CreateSettings(), CreateRange());
        if (settings is null || range is null)
        {
            return;
        }

        var addressBase = SelectedBase.Value;
        (ShowsNothingRead, Rows) = (false, []);
        await RunAsync(async () =>
        {
            switch (await _session.ReadAsync(settings, range, cancellationToken))
            {
                case ReadOutcome.Values(var values):
                    Rows = CreateRows(values, range, addressBase);
                    break;
                case ReadOutcome.DeviceException(var code):
                    Show(texts => texts.DeviceException(code));
                    break;
                case ReadOutcome.Failed(var failure):
                    Show(texts => texts.Failure(failure, settings.Timeout.Value));
                    break;
            }
        });
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task TestAsync(CancellationToken cancellationToken)
    {
        if (CreateSettings() is not { } settings)
        {
            return;
        }

        var (unit, timeout) = (settings.Unit.Value, settings.Timeout.Value);
        await RunAsync(async () =>
        {
            var outcome = await _session.TestAsync(settings, cancellationToken);
            Show(outcome switch
            {
                TestOutcome.Succeeded => texts => texts.TestSucceeded,
                TestOutcome.GatewayFailed(var code) => texts => texts.TestFailed(texts.DeviceException(code)),
                TestOutcome.NoAnswer => texts => texts.TestNoAnswer(unit, timeout),
                TestOutcome.Failed(var failure) => texts => texts.Failure(failure, timeout),
                _ => throw new UnreachableException(),
            }, isSuccess: outcome is TestOutcome.Succeeded);
        });
    }

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Cancel()
    {
        ReadCommand.Cancel();
        TestCommand.Cancel();
    }

    [RelayCommand(CanExecute = nameof(CanDisconnect))]
    private void Disconnect()
    {
        _session.Disconnect();
        IsConnected = _session.IsConnected;
    }

    private async Task RunAsync(Func<Task> operation)
    {
        Show(null);
        IsRunning = true;
        try
        {
            await operation();
        }
        finally
        {
            IsRunning = false;
            IsConnected = _session.IsConnected;
        }
    }

    private void Show(Func<Texts, string>? message, bool isSuccess = false)
    {
        (_message, IsSuccess) = (message, isSuccess);
        OnPropertyChanged(nameof(Message));
    }

    private static IReadOnlyList<ReadRow> CreateRows(IReadOnlyList<ushort> values, ReadRange range, AddressBase addressBase)
    {
        var entered = range.Start.ToEntered(addressBase);
        var sent = range.Start.Value;
        return range.Area.IsBits()
            ? [.. values.Select((value, index) => new BitReadRow(entered + index, sent + index, value))]
            : [.. values.Select((value, index) => new RegisterReadRow(entered + index, sent + index, new RegisterValue(value)))];
    }

    partial void OnSelectedAreaChanged(LocalizedOption<ModbusArea> value) => AcceptRange();

    partial void OnSelectedBaseChanged(LocalizedOption<AddressBase> value) => AcceptRange();

    /// <summary>The accepted range depends on area, base and address together, so changing one clears the old errors.</summary>
    private void AcceptRange()
    {
        // The constructor selects the first options before the fields exist.
        Address?.Accept();
        Quantity?.Accept();
        OnPropertyChanged(nameof(SentAddress));
    }

    private Result<ModbusAddress> EnteredAddress() => ModbusAddress.Create(Address.Number, SelectedBase.Value);

    private TcpSettings? CreateSettings()
    {
        var host = Check(Host, ServerHost.Create(Host.Text), texts => texts.HostRequired);
        var port = Check(Port, TcpPort.Create(Port.Number), texts => texts.AcceptedRange(TcpPort.Min, TcpPort.Max));
        var unit = Check(Unit, UnitId.Create(Unit.Number), texts => texts.AcceptedRange(UnitId.Min, UnitId.Max));
        var timeout = Check(Timeout, ResponseTimeout.Create(Timeout.Number), texts => texts.AcceptedRange(ResponseTimeout.Min, ResponseTimeout.Max));
        return host is null || port is null || unit is null || timeout is null
            ? null
            : new TcpSettings(new TcpEndpoint(host, port), unit, timeout);
    }

    private ReadRange? CreateRange()
    {
        var first = (int)SelectedBase.Value;
        var start = Check(Address, EnteredAddress(), texts => texts.AcceptedRange(first, ModbusAddress.Max + first));

        // Without a valid address, the quantity is still checked against the limit of the area.
        var known = start ?? ModbusAddress.Create(0, AddressBase.Zero).Value!;
        var max = ReadRange.MaxQuantity(SelectedArea.Value, known);
        var range = Check(Quantity, ReadRange.Create(SelectedArea.Value, known, Quantity.Number), texts => texts.AcceptedRange(1, max));
        return start is null ? null : range;
    }

    private static T? Check<T>(InputField field, Result<T> result, Func<Texts, string> error)
        where T : class
    {
        if (result.IsValid)
        {
            field.Accept();
        }
        else
        {
            field.Refuse(error);
        }

        return result.Value;
    }
}
