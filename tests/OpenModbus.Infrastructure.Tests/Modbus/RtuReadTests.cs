using OpenModbus.Application.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class RtuReadTests : RtuTestBase
{
    [Theory(DisplayName = "RTU-20 each type of data gives over RTU the values that the memory of the device gives over TCP")]
    [InlineData(ModbusArea.Coils, 1, 7, 2000 - 7)]
    [InlineData(ModbusArea.DiscreteInputs, 2, 9, 4)]
    [InlineData(ModbusArea.HoldingRegisters, 3, 0, 125)]
    [InlineData(ModbusArea.InputRegisters, 4, 7, 2)]
    public async Task ReadsArea(ModbusArea area, byte function, int start, int quantity)
    {
        using var connection = Open();

        var values = Assert.IsType<ReadOutcome.Values>(await ReadAsync(connection, area, start, quantity, unit: 247)).Items;

        Assert.Equal(Enumerable.Range(start, quantity).Select(address => SimulatedMemory.Read(function, address)!.Value), values);
        var request = Assert.Single(Device.Requests);
        Assert.Equal((247, function, start, quantity), (request.Unit, request.Function, request.Address, request.Quantity));
    }

    [Fact(DisplayName = "RTU-21 reading every type of data sends only functions 01 to 04")]
    public async Task OnlyReads()
    {
        using var connection = Open();
        foreach (var area in Enum.GetValues<ModbusArea>())
        {
            await ReadAsync(connection, area, 0, 1);
        }

        Assert.Equal<byte>([1, 2, 3, 4], Device.Requests.Select(request => request.Function));
    }

    [Fact(DisplayName = "RTU-20 a request has the bytes and the CRC of the Modbus specification")]
    public async Task SendsSpecifiedFrame()
    {
        using var line = new MemoryLine();
        using var connection = new ModbusConnection(line, SerialSamples.Settings(), Factory, Time);
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 0, 10);
        var sent = new byte[8];

        await line.Device.ReadExactlyAsync(sent, Token);

        Assert.Equal([0x01, 0x03, 0x00, 0x00, 0x00, 0x0A, 0xC5, 0xCD], sent);
        Assert.False(read.IsCompleted);
    }

    [Fact(DisplayName = "RTU-22 a request waits until the line was silent for 3.5 characters, after the opening and after each answer")]
    public async Task WaitsForSilence()
    {
        using var connection = Open(SerialSamples.Settings(speed: 9600));
        for (var sent = 0; sent < 3; sent++)
        {
            var read = SendAsync(connection, SerialSamples.Range(ModbusArea.HoldingRegisters, sent, 1));

            // 3.5 characters of 11 bits at 9600 bps are 4.0104 ms.
            Time.Advance(TimeSpan.FromMilliseconds(4.01));
            Assert.Equal(sent, Device.Requests.Count);
            Assert.False(read.IsCompleted);
            Time.Advance(TimeSpan.FromMilliseconds(0.99));

            Assert.IsType<ReadOutcome.Values>(await read);
        }
    }

    [Fact(DisplayName = "RTU-22 RTU-30 what is left on the line is thrown away before a request")]
    public async Task DiscardsLeftovers()
    {
        using var connection = Open();
        await Device.SendAsync(SimulatedSerialDevice.Frame(1, 3, 2, 0x11, 0x11));
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 5, 1);
        Assert.Empty(Device.Requests);

        Time.Advance(TimeSpan.FromMilliseconds(10));

        Assert.Equal<ushort>([5], Assert.IsType<ReadOutcome.Values>(await read).Items);
    }

    [Fact(DisplayName = "RTU-22 a line that is never silent ends the wait at the timeout, and nothing is sent")]
    public async Task GivesUpNoisyLine()
    {
        Line.IsNoisy = true;
        using var connection = Open();
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 5, 1);
        Assert.False(read.IsCompleted);

        Time.Advance(TimeSpan.FromMilliseconds(1000));

        Assert.Equal(Failed(ConnectionFailure.MalformedResponse), await read);
        Assert.Empty(Device.Requests);
    }

    [Fact(DisplayName = "RTU-29 an exception keeps its code, and the next read uses the same port")]
    public async Task KeepsException()
    {
        using var connection = Open();

        Assert.Equal(new ReadOutcome.DeviceException(2), await ReadAsync(connection, ModbusArea.HoldingRegisters, 5000, 1));

        Assert.IsType<ReadOutcome.Values>(await ReadAsync(connection, ModbusArea.HoldingRegisters, 5, 1));
        Assert.Equal(2, Device.Requests.Count);
    }

    public static TheoryData<string, byte[]> WrongAnswers => new()
    {
        { "another device", SimulatedSerialDevice.Frame(2, 3, 2, 0, 9) },
        { "another function", SimulatedSerialDevice.Frame(1, 4, 2, 0, 9) },
        { "fewer registers", SimulatedSerialDevice.Frame(1, 3, 0) },
        { "more registers", SimulatedSerialDevice.Frame(1, 3, 4, 0, 9, 0, 9) },
        { "the exception of another function", SimulatedSerialDevice.Frame(1, 0x84, 2) },
        { "a wrong CRC", [1, 3, 2, 0, 9, 0, 0] },
        { "an exception with a wrong CRC", [1, 0x83, 2, 0, 0] },
    };

    [Theory(DisplayName = "RTU-30 an answer that is damaged or not of this request is malformed, whatever is wrong with it")]
    [MemberData(nameof(WrongAnswers))]
    public async Task RefusesWrongAnswer(string wrong, byte[] frame)
    {
        Device.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Noise(frame));
        using var connection = Open();

        Assert.True(Failed(ConnectionFailure.MalformedResponse) == await ReadAsync(connection, ModbusArea.HoldingRegisters, 9, 1), wrong);
    }

    [Fact(DisplayName = "RTU-30 one wrong bit in an answer is enough to refuse it")]
    public async Task RefusesOneBit()
    {
        Device.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Damaged());
        using var connection = Open();

        Assert.Equal(Failed(ConnectionFailure.MalformedResponse), await ReadAsync(connection, ModbusArea.HoldingRegisters, 9, 1));
    }

    [Fact(DisplayName = "RTU-30 half of an answer is no answer")]
    public async Task RefusesHalf()
    {
        var half = new TaskCompletionSource();
        Device.Behavior = async _ =>
        {
            await Device.SendAsync(1, 3, 2, 0);
            half.SetResult();
            return await new TaskCompletionSource<SimulatedReply>().Task;
        };
        using var connection = Open();
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 9, 1);
        await half.Task.WaitAsync(Token);

        Time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(Failed(ConnectionFailure.ResponseTimeout), await read);
    }

    [Fact(DisplayName = "RTU-33 the timeout leaves out the time that the request and the whole answer take on the line")]
    public async Task AddsTimeOnLine()
    {
        Device.StaySilent();
        using var connection = Open(SerialSamples.Settings(speed: 1200));
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 0, 125);
        await Device.WaitForRequestsAsync(1, Token);

        // 8 characters of the request and 255 of the answer, with 11 bits each at 1200 bps, are 2410.8 ms.
        Time.Advance(TimeSpan.FromMilliseconds(3410));
        Assert.False(read.IsCompleted);
        Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(Failed(ConnectionFailure.ResponseTimeout), await read);
    }
}
