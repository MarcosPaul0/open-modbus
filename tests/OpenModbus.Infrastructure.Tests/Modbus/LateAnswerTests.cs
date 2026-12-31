using OpenModbus.Application.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

/// <summary>What happens to the answer of a request that nobody waits for any more.</summary>
public sealed class LateAnswerTests : RtuTestBase
{
    private static readonly ReadRange _first = SerialSamples.Range(ModbusArea.HoldingRegisters, 10, 1);
    private static readonly ReadRange _second = SerialSamples.Range(ModbusArea.HoldingRegisters, 20, 1);
    private static readonly byte[] _lateAnswer = SimulatedSerialDevice.Frame(1, 3, 2, 0, 10);

    [Theory(DisplayName = "RTU-34 after a request without its answer, what arrives during one more timeout is not the value of a different one")]
    [InlineData("silent")]
    [InlineData("corrupted")]
    [InlineData("cancelled")]
    public async Task DiscardsLateAnswer(string end)
    {
        using var connection = Open();
        await GiveUpAsync(connection, end);
        var read = SendAsync(connection, _second);

        Time.Advance(TimeSpan.FromMilliseconds(999));
        Assert.Single(Device.Requests);
        Assert.False(read.IsCompleted);
        await Device.SendAsync(_lateAnswer);
        await EndWaitAsync();

        Assert.Equal<ushort>([20], Assert.IsType<ReadOutcome.Values>(await read).Items);
        Assert.Equal(2, Device.Requests.Count);
    }

    [Fact(DisplayName = "RTU-31 RTU-34 the same request goes again at once, and the wait counts from its end, because the device may answer both")]
    public async Task CountsFromLastEnd()
    {
        using var connection = Open();
        await GiveUpAsync(connection, "silent");
        Time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal<ushort>([10], Assert.IsType<ReadOutcome.Values>(await SendAsync(connection, _first)).Items);

        var read = SendAsync(connection, _second);
        Time.Advance(TimeSpan.FromMilliseconds(999));
        Assert.Equal(2, Device.Requests.Count);
        await Device.SendAsync(_lateAnswer);
        await EndWaitAsync();

        Assert.Equal<ushort>([20], Assert.IsType<ReadOutcome.Values>(await read).Items);
    }

    [Fact(DisplayName = "RTU-34 a repetition answered after more than one timeout still makes a different request wait, because its own answer may come")]
    public async Task WaitsAfterSlowRepetition()
    {
        using var connection = Open(SerialSamples.Settings(speed: 9600));
        var (first, second) = (SerialSamples.Range(ModbusArea.HoldingRegisters, 0, 50), SerialSamples.Range(ModbusArea.HoldingRegisters, 100, 50));
        var lateAnswer = SimulatedSerialDevice.Frame(1, [3, 100, .. Enumerable.Range(0, 50).SelectMany(value => new byte[] { 0, (byte)value })]);
        var normal = Device.Behavior;
        Device.StaySilent();
        Time.Advance(TimeSpan.FromMilliseconds(100));
        var lost = SendAsync(connection, first);
        await Device.WaitForRequestsAsync(1, Token);
        Time.Advance(TimeSpan.FromMilliseconds(1200));
        Assert.Equal(Failed(ConnectionFailure.ResponseTimeout), await lost);
        Time.Advance(TimeSpan.FromMilliseconds(10));
        var repetition = SendAsync(connection, first);
        await Device.WaitForRequestsAsync(2, Token);

        // More than the timeout after the first one ended, and less than the timeout and the time on the line.
        Time.Advance(TimeSpan.FromMilliseconds(1050));
        await Device.SendAsync(lateAnswer);
        Assert.IsType<ReadOutcome.Values>(await repetition);
        Device.Behavior = normal;
        var read = SendAsync(connection, second);
        Time.Advance(TimeSpan.FromMilliseconds(999));
        Assert.Equal(2, Device.Requests.Count);
        await Device.SendAsync(lateAnswer);
        await EndWaitAsync();

        Assert.Equal<ushort>(100, Assert.IsType<ReadOutcome.Values>(await read).Items[0]);
    }

    [Fact(DisplayName = "RTU-34 the wait happens once, and the next requests only keep the silence")]
    public async Task WaitsOnce()
    {
        using var connection = Open();
        await GiveUpAsync(connection, "silent");
        var second = SendAsync(connection, _second);
        await EndWaitAsync(1000);
        Assert.IsType<ReadOutcome.Values>(await second);

        Assert.IsType<ReadOutcome.Values>(await ReadAsync(connection, ModbusArea.Coils, 0, 1));
        Assert.Equal(3, Device.Requests.Count);
    }

    [Fact(DisplayName = "RTU-34 closing the port and opening it again does not end the wait, and another port does not have it")]
    public async Task OutlivesConnection()
    {
        using (var connection = Open())
        {
            await GiveUpAsync(connection, "silent");
        }

        using var sameLine = new MemoryLine();
        using var sameDevice = SimulatedSerialDevice.Start(sameLine.Device);
        using var otherLine = new MemoryLine();
        using var otherDevice = SimulatedSerialDevice.Start(otherLine.Device);
        using var same = new ModbusConnection(sameLine, SerialSamples.Settings(), Factory, Time);
        using var other = new ModbusConnection(otherLine, SerialSamples.Settings("COM4"), Factory, Time);
        Time.Advance(TimeSpan.FromMilliseconds(100));

        Assert.IsType<ReadOutcome.Values>(await SendAsync(other, _second));
        var read = SendAsync(same, _second);
        await sameDevice.SendAsync(_lateAnswer);
        Assert.False(read.IsCompleted);
        Assert.Empty(sameDevice.Requests);
        await EndWaitAsync(1000);

        Assert.Equal<ushort>([20], Assert.IsType<ReadOutcome.Values>(await read).Items);
    }

    [Fact(DisplayName = "RTU-27 RTU-34 the user, or the end of the connection, ends the wait at once, and nothing is sent")]
    public async Task EndsWait()
    {
        var connection = Open();
        await GiveUpAsync(connection, "silent");
        using var user = new CancellationTokenSource();
        var cancelled = SendAsync(connection, _second, token: user.Token);
        await user.CancelAsync();
        Assert.Equal(Failed(ConnectionFailure.Cancelled), await cancelled);

        var closed = SendAsync(connection, _second);
        connection.Dispose();

        Assert.IsType<ReadOutcome.Failed>(await closed);
        Assert.Single(Device.Requests);
    }

    /// <summary>Lets the first request end without its answer. From then on the device answers.</summary>
    private async Task GiveUpAsync(IModbusConnection connection, string end)
    {
        var normal = Device.Behavior;
        using var user = new CancellationTokenSource();
        if (end == "corrupted")
        {
            Device.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Damaged());
        }
        else
        {
            Device.StaySilent();
        }

        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 10, 1, token: user.Token);
        await Device.WaitForRequestsAsync(1, Token);
        if (end == "silent")
        {
            Time.Advance(TimeSpan.FromSeconds(1.1));
        }
        else if (end == "cancelled")
        {
            await user.CancelAsync();
        }

        Assert.IsType<ReadOutcome.Failed>(await read);
        Device.Behavior = normal;
    }

    /// <summary>Lets the wait end, and then the silence after what was discarded.</summary>
    private async Task EndWaitAsync(int milliseconds = 1)
    {
        Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        for (var i = 0; i < 20; i++)
        {
            await Task.Yield();
            Time.Advance(TimeSpan.FromMilliseconds(3));
        }
    }
}
