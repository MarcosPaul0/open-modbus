using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Reading;

/// <summary>One-off readings of the connection that is open.</summary>
internal sealed partial class ReadingViewModel : ObservableObject
{
    private const string InitialAddress = "0";
    private const string InitialQuantity = "10";

    private readonly DeviceSession _session;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private ConnectionProfile? _connection;

    public ReadingViewModel(DeviceSession session, Questions questions, OperationMessage message, Localizer localizer)
    {
        (_session, _questions, Message, _localizer) = (session, questions, message, localizer);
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
        Address = new(localizer, InitialAddress);
        Quantity = new(localizer, InitialQuantity);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SentAddress));
            OnPropertyChanged(nameof(ConnectionState));
            OnPropertyChanged(nameof(Server));
        };
        Address.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(InputField.Text))
            {
                AcceptRange();
            }
        };
    }

    /// <summary>The user is done with this connection, which is closed now.</summary>
    public event EventHandler? Left;

    public Texts Texts => _localizer.Texts;

    public OperationMessage Message { get; }

    public string? Name => _connection?.Name.Value;

    /// <summary>Where the values come from.</summary>
    public string? Server => _connection is { } connection ? Texts.Server(connection.Settings) : null;

    public IReadOnlyList<LocalizedOption<ModbusArea>> Areas { get; }

    public IReadOnlyList<LocalizedOption<AddressBase>> AddressBases { get; }

    public InputField Address { get; }

    public InputField Quantity { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionState))]
    public partial bool IsConnected { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadCommand), nameof(CancelCommand))]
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

    [ObservableProperty]
    public partial bool ShowsNothingRead { get; private set; } = true;

    /// <summary>Whether the user confirmed the way out, after which no read may start.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadCommand), nameof(BackCommand))]
    private partial bool IsLeaving { get; set; }

    private bool IsStaying => !IsLeaving;

    private bool CanRead => !IsRunning && !IsLeaving;

    /// <summary>Starts over with a connection that was just opened. Nothing of the previous one may stay on screen.</summary>
    public void Open(ConnectionProfile connection)
    {
        _connection = connection;
        (SelectedArea, SelectedBase) = (Areas[2], AddressBases[0]);
        (Address.Text, Quantity.Text) = (InitialAddress, InitialQuantity);
        AcceptRange();
        (Rows, ShowsNothingRead) = ([], true);
        Message.Clear();
        IsConnected = _session.IsConnected;
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Server));
    }

    [RelayCommand(CanExecute = nameof(CanRead))]
    private async Task ReadAsync(CancellationToken cancellationToken)
    {
        if (CreateRange() is not { } range)
        {
            return;
        }

        var settings = _connection!.Settings;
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
                    Message.ShowFailure(texts => texts.DeviceException(code));
                    break;
                case ReadOutcome.Failed(var failure):
                    Message.ShowFailure(texts => texts.Failure(failure, settings.Timeout.Value));
                    break;
            }
        });
    }

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Cancel() => ReadCommand.Cancel();

    /// <summary>Returns to the list. An open connection ends with it, so the user is asked first.</summary>
    // It stays enabled under the warning, which covers it, so that the focus can return to it.
    [RelayCommand(CanExecute = nameof(IsStaying), AllowConcurrentExecutions = true)]
    private async Task BackAsync()
    {
        if ((IsConnected || IsRunning) && !await MayDisconnectAsync())
        {
            return;
        }

        IsLeaving = true;
        try
        {
            ReadCommand.Cancel();
            await (ReadCommand.ExecutionTask ?? Task.CompletedTask);
            _session.Disconnect();
            IsConnected = _session.IsConnected;
        }
        finally
        {
            IsLeaving = false;
        }

        Left?.Invoke(this, EventArgs.Empty);
    }

    private async Task<bool> MayDisconnectAsync()
    {
        var name = _connection!.Name.Value;
        return await _questions.AskAsync(new(
            _localizer,
            texts => texts.DisconnectTitle,
            texts => texts.DisconnectWarning(name),
            texts => texts.Disconnect,
            texts => texts.Cancel)) == Answer.Confirm;
    }

    private async Task RunAsync(Func<Task> operation)
    {
        Message.Clear();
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

    private ReadRange? CreateRange()
    {
        var first = (int)SelectedBase.Value;
        var start = Address.Check(EnteredAddress(), texts => texts.AcceptedRange(first, ModbusAddress.Max + first));

        // Without a valid address, the quantity is still checked against the limit of the area.
        var known = start ?? ModbusAddress.Create(0, AddressBase.Zero).Value!;
        var max = ReadRange.MaxQuantity(SelectedArea.Value, known);
        var range = Quantity.Check(ReadRange.Create(SelectedArea.Value, known, Quantity.Number), texts => texts.AcceptedRange(1, max));
        return start is null ? null : range;
    }
}
