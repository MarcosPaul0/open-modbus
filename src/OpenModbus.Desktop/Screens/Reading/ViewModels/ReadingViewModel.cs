using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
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
    private readonly Localizer _localizer;
    private ConnectionProfile? _connection;
    private ModbusArea _shownArea;

    public ReadingViewModel(DeviceSession session, OperationMessage message, Localizer localizer)
    {
        (_session, Message, _localizer) = (session, message, localizer);
        Areas = ModbusOptions.Areas(localizer);
        SelectedArea = Areas[2];
        AddressBases = ModbusOptions.Bases(localizer);
        SelectedBase = AddressBases[0];
        Address = new(localizer, InitialAddress);
        Quantity = new(localizer, InitialQuantity);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SentAddress));
            foreach (var row in Rows)
            {
                row.Refresh();
            }
        };
        Address.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(InputField.Text))
            {
                AcceptRange();
            }
        };
    }

    /// <summary>The user wants a variable at the address of a row, in the base of that read.</summary>
    public event EventHandler<(ModbusArea Area, ModbusAddress Address, AddressBase Base)>? ObserveRequested;

    /// <summary>The user wants to see the observed variables that take the address of a row.</summary>
    public event EventHandler<IReadOnlyList<Variable>>? ObservedRequested;

    public Texts Texts => _localizer.Texts;

    public OperationMessage Message { get; }

    public IReadOnlyList<LocalizedOption<ModbusArea>> Areas { get; }

    public IReadOnlyList<LocalizedOption<AddressBase>> AddressBases { get; }

    public InputField Address { get; }

    public InputField Quantity { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadCommand), nameof(CancelCommand))]
    public partial bool IsRunning { get; private set; }

    /// <summary>Whether the last read closed the connection, which <see cref="Message"/> tells already.</summary>
    public bool HasDropped { get; private set; }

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

    /// <summary>Whether the user is on the way out, after which no read may start.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReadCommand))]
    private partial bool IsStopped { get; set; }

    private bool CanRead => !IsRunning && !IsStopped;

    /// <summary>Starts over with a connection that was just opened. Nothing of the previous one may stay on screen.</summary>
    public void Open(ConnectionProfile connection)
    {
        _connection = connection;
        (SelectedArea, SelectedBase) = (Areas[2], AddressBases[0]);
        (Address.Text, Quantity.Text) = (InitialAddress, InitialQuantity);
        AcceptRange();
        (Rows, ShowsNothingRead) = ([], true);
        Message.Clear();
        ForgetDrop();
        IsStopped = false;
    }

    /// <summary>Marks the rows whose address is observed, after the variables of the connection changed.</summary>
    public void Update(ConnectionProfile connection)
    {
        _connection = connection;
        ShowObserved();
    }

    /// <summary>The connection is open, so whatever closes it from now on is something else.</summary>
    public void ForgetDrop() => HasDropped = false;

    /// <summary>Cancels the running read, if there is one. The connection stays open.</summary>
    public void GiveUp() => ReadCommand.Cancel();

    /// <summary>Ends the running read, and lets no other one start until the next connection.</summary>
    public async Task StopAsync()
    {
        IsStopped = true;
        GiveUp();
        await (ReadCommand.ExecutionTask ?? Task.CompletedTask);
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
                    _shownArea = range.Area;
                    Rows = CreateRows(values, range, addressBase);
                    ShowObserved();
                    break;
                case ReadOutcome.DeviceException(var code):
                    Message.ShowFailure(texts => texts.DeviceException(code));
                    break;
                case ReadOutcome.Failed(var failure):

                    // Giving up a read leaves the connection as it was.
                    HasDropped = failure != ConnectionFailure.Cancelled;
                    Message.ShowFailure(texts => texts.Failure(failure, settings));
                    break;
            }
        });
    }

    /// <summary>Starts a variable at the address of a row, or shows the ones that already observe it.</summary>
    [RelayCommand]
    private void Observe(ReadRow row)
    {
        if (row.IsObserved)
        {
            ObservedRequested?.Invoke(this, row.ObservedBy);
        }
        else
        {
            ObserveRequested?.Invoke(this, (_shownArea, AddressOf(row), (AddressBase)(row.Address - row.SentAddress)));
        }
    }

    private void ShowObserved()
    {
        foreach (var row in Rows)
        {
            row.Show(_connection!.ObservedAt(_shownArea, AddressOf(row)));
        }
    }

    private static ModbusAddress AddressOf(ReadRow row) => ModbusAddress.Create(row.SentAddress, AddressBase.Zero).Value!;

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Cancel() => GiveUp();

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
        }
    }

    private IReadOnlyList<ReadRow> CreateRows(IReadOnlyList<ushort> values, ReadRange range, AddressBase addressBase)
    {
        var entered = range.Start.ToEntered(addressBase);
        var sent = range.Start.Value;
        return range.Area.IsBits()
            ? [.. values.Select((value, index) => new BitReadRow(entered + index, sent + index, value, this))]
            : [.. values.Select((value, index) => new RegisterReadRow(entered + index, sent + index, new RegisterValue(value), this))];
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
