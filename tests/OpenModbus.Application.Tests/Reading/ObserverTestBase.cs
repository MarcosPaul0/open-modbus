using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Application.Tests.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

/// <summary>An observation over a device that the test answers and a clock that the test moves.</summary>
public abstract class ObserverTestBase : IAsyncLifetime
{
    private readonly FakeConnector _connector;
    private readonly SemaphoreSlim _changed = new(0);

    protected ObserverTestBase()
    {
        _connector = new() { Time = Time };
        Device = new(_connector);
        Session = new DeviceSession(_connector);
        Observer = new(Session, Time, Log);
        Observer.Changed += (_, _) => _changed.Release();
        Log.Written += (_, _) => _changed.Release();
    }

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected static TimeSpan Second { get; } = TimeSpan.FromSeconds(1);

    private protected ObservedTime Time { get; } = new();

    private protected RecordingLog Log { get; } = new();

    private protected ScriptedDevice Device { get; }

    private protected FakeConnection Connection => _connector.Connections[^1];

    /// <summary>Why no connection opens, or null while they do.</summary>
    protected ConnectionFailure? OpeningFailure
    {
        set => _connector.ConnectFailure = value;
    }

    protected DeviceSession Session { get; }

    protected VariableObserver Observer { get; }

    protected static TcpSettings Settings { get; } = new(
        new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!),
        UnitId.Create(1).Value!,
        ResponseTimeout.Create(1000).Value!);

    protected static Grouping Ungrouped { get; } = Grouping.Create(isOn: false, 0, ReadRange.MaxRegisters, ReadRange.MaxBits).Value!;

    public async ValueTask InitializeAsync() => await Session.ConnectAsync(Settings, Token);

    public async ValueTask DisposeAsync()
    {
        await Observer.StopAsync();
        Observer.Dispose();
        Session.Dispose();
        GC.SuppressFinalize(this);
    }

    protected static ConnectionProfile Of(Grouping grouping, params Variable[] variables) =>
        new(ProfileId.New(), ProfileName.Create("Boiler").Value!, Settings) { Reading = new(ReadInterval.Default, grouping), Variables = variables };

    protected static VariableReading Value(decimal number, bool isStale = false) => new VariableReading.Value(new VariableValue.Exact(number), isStale);

    protected static Variable Variable(string name, int address, bool isObserved = true, ModbusArea area = ModbusArea.HoldingRegisters, AddressBase addressBase = AddressBase.Zero, VariableId? id = null, Interpretation? interpretation = null, int? interval = null) => Domain.Variables.Variable.Create(
        id ?? VariableId.New(),
        VariableName.Create(name).Value!,
        VariableDescription.Create("").Value!,
        area,
        ModbusAddress.Create(address, AddressBase.Zero).Value!,
        addressBase,
        interpretation ?? new Interpretation.Number(NumberType.UInt16),
        interval is { } own ? ReadInterval.Create(own).Value! : null,
        isObserved).Value!;

    /// <summary>Waits until a variable gives that reading.</summary>
    protected async Task ShowsAsync(Variable variable, VariableReading? expected)
    {
        while (Observer.ReadingOf(variable.Id) != expected)
        {
            await _changed.WaitAsync(Token);
        }
    }

    /// <summary>Answers the next request, which must be that one.</summary>
    protected Task ReplyAsync((ModbusArea Area, int First, int Quantity) expected, params ushort[] values) => ReplyAsync(expected, new ReadOutcome.Values(values));

    protected async Task ReplyAsync((ModbusArea Area, int First, int Quantity) expected, ReadOutcome outcome)
    {
        var request = await Device.NextAsync();
        Assert.Equal(expected, (request.Range.Area, request.Range.Start.Value, request.Range.Quantity));
        request.Reply(outcome);
    }

    /// <summary>Waits until something that the observation tells is true.</summary>
    protected async Task UntilAsync(Func<bool> isTrue)
    {
        while (!isTrue())
        {
            await _changed.WaitAsync(Token);
        }
    }
}
