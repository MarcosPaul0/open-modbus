using OpenModbus.Application.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

/// <summary>A port whose library ignores the token of a read, as on Windows.</summary>
public sealed class PolledStreamTests : RtuTestBase
{
    [Theory(DisplayName = "RTU-24 RTU-27 RTU-31 a silent device ends by the timeout or by the user, and the repetition has its whole answer, where a read cannot be cancelled", Timeout = 20000)]
    [InlineData(false, ConnectionFailure.ResponseTimeout)]
    [InlineData(true, ConnectionFailure.Cancelled)]
    public async Task EndsWithoutAnswer(bool isCancelled, ConnectionFailure failure)
    {
        using var line = new MemoryLine(ignoresTokens: true);
        using var device = SimulatedSerialDevice.Start(line.Device);
        using var connection = new ModbusConnection(line, SerialSamples.Settings(), Factory, Time);
        using var user = new CancellationTokenSource();
        var normal = device.Behavior;
        device.StaySilent();
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 10, 2, token: user.Token);
        await device.WaitForRequestsAsync(1, Token);

        if (isCancelled)
        {
            await user.CancelAsync();
        }
        else
        {
            Time.Advance(TimeSpan.FromSeconds(1.1));
        }

        Assert.Equal(Failed(failure), await read);
        device.Behavior = normal;
        Assert.Equal<ushort>([10, 11], Assert.IsType<ReadOutcome.Values>(await ReadAsync(connection, ModbusArea.HoldingRegisters, 10, 2)).Items);
    }
}
