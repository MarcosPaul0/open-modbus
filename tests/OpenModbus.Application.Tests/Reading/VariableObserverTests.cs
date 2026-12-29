using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Application.Tests.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class VariableObserverTests : IAsyncLifetime
{
    private static readonly TimeSpan _second = TimeSpan.FromSeconds(1);

    private readonly FakeConnector _connector = new();
    private readonly ObservedTime _time = new();
    private readonly ScriptedDevice _device;
    private readonly DeviceSession _session;
    private readonly VariableObserver _observer;
    private readonly SemaphoreSlim _changed = new(0);

    public VariableObserverTests()
    {
        _device = new(_connector);
        _session = new(_connector);
        _observer = new(_session, _time);
        _observer.Changed += (_, _) => _changed.Release();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _session.ConnectAsync(Settings, Token);

    public async ValueTask DisposeAsync()
    {
        await _observer.StopAsync();
        _observer.Dispose();
        _session.Dispose();
    }

    [Fact(DisplayName = "VAR-40 each observed variable is read with one request per second, by name, and keeps its last value")]
    public async Task ReadsEverySecond()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 3));
        _observer.Start([level, pump, Variable("Quiet", 9, isObserved: false)]);

        Assert.Equal(7, await _device.AnswerAsync(70));
        Assert.Equal(3, await _device.AnswerAsync(30));
        await ShowsAsync(level, Value(70));
        await ShowsAsync(pump, Value(30));

        await _time.PassAsync(_second - TimeSpan.FromMilliseconds(1));
        Assert.False(_device.HasRequest);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(7, await _device.AnswerAsync(71));
        Assert.Equal(3, await _device.AnswerAsync(31));
        await ShowsAsync(level, Value(71));
        await ShowsAsync(pump, Value(31));
    }

    [Fact(DisplayName = "VAR-40 the second counts from the start of the cycle, not from its last answer")]
    public async Task CountsFromStart()
    {
        _observer.Start([Variable("Level", 7)]);
        var request = await _device.NextAsync();
        _time.Advance(TimeSpan.FromMilliseconds(400));
        request.Reply(new ReadOutcome.Values([1]));

        await _time.PassAsync(TimeSpan.FromMilliseconds(600));

        Assert.Equal(7, await _device.AnswerAsync(2));
    }

    [Fact(DisplayName = "VAR-46 a cycle that takes longer than its second reads everything, and the missed ones are discarded")]
    public async Task DiscardsMissedCycles()
    {
        _observer.Start([Variable("A", 1), Variable("B", 2)]);
        var slow = await _device.NextAsync();
        _time.Advance(TimeSpan.FromMilliseconds(3_400));
        slow.Reply(new ReadOutcome.Values([1]));
        Assert.Equal(2, await _device.AnswerAsync(2));

        await _time.PassAsync(TimeSpan.FromMilliseconds(599));
        Assert.False(_device.HasRequest);
        _time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(1, await _device.AnswerAsync(1));
        Assert.Equal(2, await _device.AnswerAsync(2));
        await _time.PassAsync(TimeSpan.FromMilliseconds(999));
        Assert.False(_device.HasRequest);
    }

    [Fact(DisplayName = "VAR-40 a variable that is saved while nothing is observed starts to be read")]
    public async Task StartsWithFirstVariable()
    {
        _observer.Start([]);
        var level = Variable("Level", 7);

        _observer.Update([level]);

        Assert.Equal(7, await _device.AnswerAsync(5));
        await ShowsAsync(level, Value(5));
    }

    [Fact(DisplayName = "VAR-06 VAR-07 a variable that is no longer observed is not read and has no value, and waits for a new one when it is observed again")]
    public async Task StopsAndStartsOne()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 3));
        _observer.Start([level, pump]);
        await _device.AnswerAsync(70);
        await _device.AnswerAsync(30);
        await ShowsAsync(pump, Value(30));

        _observer.Update([level.WithObserved(false), pump]);
        Assert.Null(_observer.ReadingOf(level.Id));
        Assert.Equal(Value(30), _observer.ReadingOf(pump.Id));
        await _time.PassAsync(_second);
        Assert.Equal(3, await _device.AnswerAsync(31));

        _observer.Update([level, pump]);
        Assert.Null(_observer.ReadingOf(level.Id));
        await _time.PassAsync(_second);
        Assert.Equal(7, await _device.AnswerAsync(71));
        await ShowsAsync(level, Value(71));
    }

    [Theory(DisplayName = "VAR-43 a change of the address, the type of data, the interpretation or the scale removes the value, and the answer to an earlier request is ignored, also when the change was undone")]
    [InlineData(8, ModbusArea.HoldingRegisters, false)]
    [InlineData(7, ModbusArea.InputRegisters, false)]
    [InlineData(8, ModbusArea.HoldingRegisters, true)]
    [InlineData(7, ModbusArea.HoldingRegisters, false, NumberType.Int16)]
    [InlineData(7, ModbusArea.HoldingRegisters, false, NumberType.UInt16, 2)]
    public async Task IgnoresEarlierAnswer(int address, ModbusArea area, bool isUndone, NumberType type = NumberType.UInt16, int scale = 1)
    {
        var level = Variable("Level", 7);
        var changed = Variable("Level", address, area: area, id: level.Id, interpretation: new Interpretation.Number(type, Conversion: Conversion.Create(scale, 0).Value));
        _observer.Start([level]);
        await _device.AnswerAsync(70);
        await ShowsAsync(level, Value(70));
        await _time.PassAsync(_second);
        var earlier = await _device.NextAsync();

        _observer.Update([changed]);
        Assert.Null(_observer.ReadingOf(level.Id));
        if (isUndone)
        {
            _observer.Update([level]);
        }

        earlier.Reply(new ReadOutcome.Values([71]));
        await _time.PassAsync(_second);
        var next = await _device.NextAsync();
        Assert.Null(_observer.ReadingOf(level.Id));
        Assert.Equal(isUndone ? level.Range : changed.Range, next.Range);
        next.Reply(new ReadOutcome.Values([80]));
        await ShowsAsync(level, Value(80 * scale));
    }

    [Fact(DisplayName = "VAR-43 another name, base, unit or number of decimals keeps the value")]
    public async Task KeepsValue()
    {
        var level = Variable("Level", 7);
        _observer.Start([level]);
        await _device.AnswerAsync(70);
        await ShowsAsync(level, Value(70));

        _observer.Update([Variable("Height", 7, id: level.Id, addressBase: AddressBase.One, interpretation: new Interpretation.Number(NumberType.UInt16, Display: NumberDisplay.Create(2, "m").Value))]);

        Assert.Equal(Value(70), _observer.ReadingOf(level.Id));
    }

    [Fact(DisplayName = "VAR-45 an exception stays on its own variable, the connection stays open, and every variable is read again in the next cycle")]
    public async Task IsolatesException()
    {
        var (bad, good) = (Variable("Bad", 7), Variable("Good", 3));
        _observer.Start([bad, good]);
        (await _device.NextAsync()).Reply(new ReadOutcome.DeviceException(2));
        await _device.AnswerAsync(30);

        await ShowsAsync(bad, new VariableReading.Refused(2));
        await ShowsAsync(good, Value(30));
        Assert.True(_session.IsConnected);
        await _time.PassAsync(_second);
        Assert.Equal(7, await _device.AnswerAsync(70));
        Assert.Equal(3, await _device.AnswerAsync(31));
        await ShowsAsync(bad, Value(70));
        await ShowsAsync(good, Value(31));
    }

    [Fact(DisplayName = "VAR-47 VAR-48 a drop marks the last values, names the variable and stops the reading, which resumes when the connection opens again")]
    public async Task SurvivesDrop()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 3));
        _observer.Start([level, pump]);
        await _device.AnswerAsync(70);
        await _device.AnswerAsync(30);
        await ShowsAsync(pump, Value(30));
        await _time.PassAsync(_second);
        await _device.AnswerAsync(71);

        (await _device.NextAsync()).Reply(new ReadOutcome.Failed(ConnectionFailure.ResponseTimeout));
        await ShowsAsync(level, Value(71, isStale: true));
        await ShowsAsync(pump, Value(30, isStale: true));
        while (_observer.DroppedBy is null)
        {
            await _changed.WaitAsync(Token);
        }

        Assert.Equal((pump, ConnectionFailure.ResponseTimeout), (_observer.DroppedBy, _session.Drop));
        _time.Advance(10 * _second);
        Assert.False(_device.HasRequest);

        await _session.ConnectAsync(Settings, Token);
        Assert.Null(_observer.DroppedBy);
        Assert.Equal(7, await _device.AnswerAsync(72));
        await ShowsAsync(level, Value(72));
        Assert.Equal(Value(30, isStale: true), _observer.ReadingOf(pump.Id));
        Assert.Equal(3, await _device.AnswerAsync(32));
        await ShowsAsync(pump, Value(32));
    }

    [Fact(DisplayName = "VAR-44 stopping ends the pending request, forgets every value and sends nothing more")]
    public async Task Stops()
    {
        var level = Variable("Level", 7);
        _observer.Start([level]);
        await _device.AnswerAsync(5);
        await ShowsAsync(level, Value(5));
        await _time.PassAsync(_second);
        await _device.NextAsync();

        await _observer.StopAsync();

        Assert.Null(_observer.ReadingOf(level.Id));
        await _session.ConnectAsync(Settings, Token);
        _time.Advance(_second);
        Assert.False(_device.HasRequest);

        _observer.Start([level]);
        Assert.Null(_observer.ReadingOf(level.Id));
    }

    private static TcpSettings Settings { get; } = new(
        new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!),
        UnitId.Create(1).Value!,
        ResponseTimeout.Create(1000).Value!);

    private static VariableReading Value(decimal number, bool isStale = false) => new VariableReading.Value(new VariableValue.Exact(number), isStale);

    private static Variable Variable(string name, int address, bool isObserved = true, ModbusArea area = ModbusArea.HoldingRegisters, AddressBase addressBase = AddressBase.Zero, VariableId? id = null, Interpretation? interpretation = null) => Domain.Variables.Variable.Create(
        id ?? VariableId.New(),
        VariableName.Create(name).Value!,
        VariableDescription.Create("").Value!,
        area,
        ModbusAddress.Create(address, AddressBase.Zero).Value!,
        addressBase,
        interpretation ?? new Interpretation.Number(NumberType.UInt16),
        isObserved).Value!;

    /// <summary>Waits until a variable gives that reading.</summary>
    private async Task ShowsAsync(Variable variable, VariableReading? expected)
    {
        while (_observer.ReadingOf(variable.Id) != expected)
        {
            await _changed.WaitAsync(Token);
        }
    }
}
