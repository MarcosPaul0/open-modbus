using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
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

    private readonly RangeReader _reader;
    private readonly Localizer _localizer;
    private ConnectionProfile? _connection;
    private ModbusArea _shownArea;
    private ReadInterval _interval = ReadInterval.Default;

    public ReadingViewModel(RangeReader reader, OperationMessage message, Localizer localizer)
    {
        (_reader, Message, _localizer) = (reader, message, localizer);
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
            OnPropertyChanged(nameof(Progress));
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

    /// <summary>Whether a reading goes on, also between two requests.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Progress), nameof(IsWaiting))]
    [NotifyCanExecuteChangedFor(nameof(ReadCommand), nameof(StopCommand))]
    public partial bool IsRunning { get; private set; }

    /// <summary>Whether the reading that goes on has nothing to show yet.</summary>
    public bool IsWaiting => IsRunning && Rows.Count == 0;

    public string Progress => IsWaiting ? Texts.Running : Texts.Updating(_interval.Value);

    /// <summary>Whether the last read closed the connection, which <see cref="Message"/> tells already.</summary>
    public bool HasDropped { get; private set; }

    [ObservableProperty]
    public partial LocalizedOption<ModbusArea> SelectedArea { get; set; }

    [ObservableProperty]
    public partial LocalizedOption<AddressBase> SelectedBase { get; set; }

    /// <summary>The address that goes to the device for what is typed now.</summary>
    public string? SentAddress => EnteredAddress().Value is { } address ? Texts.WillSendAddress(address.Value) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBits), nameof(ShowsRegisters), nameof(Progress), nameof(IsWaiting))]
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

    /// <summary>Stops reading, if something is read. The last values stay, and so does the connection.</summary>
    public void Pause() => ReadCommand.Cancel();

    /// <summary>Ends the running read, and lets no other one start until the next connection.</summary>
    public async Task StopAsync()
    {
        IsStopped = true;
        Pause();
        await (ReadCommand.ExecutionTask ?? Task.CompletedTask);
    }

    /// <summary>Reads what is typed now, again and again, until the user stops it or it fails.</summary>
    [RelayCommand(CanExecute = nameof(CanRead))]
    private async Task ReadAsync(CancellationToken cancellationToken)
    {
        if (CreateRange() is not { } range)
        {
            return;
        }

        var (connection, addressBase) = (_connection!, SelectedBase.Value);
        (ShowsNothingRead, Rows, _interval) = (false, [], connection.Reading.Interval);
        Message.Clear();
        IsRunning = true;
        try
        {
            await foreach (var outcome in _reader.ReadAsync(connection, range, cancellationToken))
            {
                // An answer may arrive together with the click that stops it.
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                if (Show(outcome, connection, range, addressBase))
                {
                    return;
                }
            }

            Message.ShowNote(Rows.Count > 0 ? texts => texts.ReadingPaused : texts => texts.Cancelled);
        }
        finally
        {
            IsRunning = false;
        }
    }

    /// <returns>Whether it was the last one, and the message tells why.</returns>
    private bool Show(ReadOutcome outcome, ConnectionProfile connection, ReadRange range, AddressBase addressBase)
    {
        switch (outcome)
        {
            case ReadOutcome.Values(var values) when Rows.Count > 0:
                foreach (var (row, value) in Rows.Zip(values))
                {
                    row.Receive(value);
                }

                return false;
            case ReadOutcome.Values(var values):
                _shownArea = range.Area;
                Rows = CreateRows(values, range, addressBase);
                ShowObserved();
                return false;
            case ReadOutcome.DeviceException(var code):
                Message.ShowFailure(texts => texts.DeviceException(code));
                return true;
            case ReadOutcome.Failed(var failure):
                HasDropped = true;
                Message.ShowFailure(texts => texts.Failure(failure, connection.Settings));
                return true;
            default:
                throw new UnreachableException();
        }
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
    private void Stop() => Pause();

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
