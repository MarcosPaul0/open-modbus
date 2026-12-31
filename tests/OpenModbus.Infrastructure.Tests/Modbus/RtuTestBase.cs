using Microsoft.Extensions.Time.Testing;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

/// <summary>The frames of the product against a simulated device, over a line in memory and a clock that the test moves.</summary>
public abstract class RtuTestBase : IDisposable
{
    protected RtuTestBase()
    {
        Device = SimulatedSerialDevice.Start(Line.Device);
        Factory = new(Time);
    }

    protected FakeTimeProvider Time { get; } = new();

    protected SimulatedSerialDevice Device { get; }

    private protected MemoryLine Line { get; } = new();

    private protected SerialTransportFactory Factory { get; }

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        Device.Dispose();
        Line.Dispose();
        GC.SuppressFinalize(this);
    }

    private protected ModbusConnection Open(RtuSettings? settings = null) => new(Line, settings ?? SerialSamples.Settings(), Factory, Time);

    /// <summary>Starts a read on a line that has been silent for long enough.</summary>
    private protected async Task<ReadOutcome> ReadAsync(IModbusConnection connection, ModbusArea area, int start, int quantity, int unit = 1, int timeout = 1000, CancellationToken? token = null)
    {
        Time.Advance(TimeSpan.FromMilliseconds(100));
        return await SendAsync(connection, SerialSamples.Range(area, start, quantity), unit, timeout, token);
    }

    private protected static async Task<ReadOutcome> SendAsync(IModbusConnection connection, ReadRange range, int unit = 1, int timeout = 1000, CancellationToken? token = null) =>
        (await connection.ReadAsync(UnitId.Create(unit).Value!, range, ResponseTimeout.Create(timeout).Value!, token ?? Token)).Outcome;

    private protected static ReadOutcome Failed(ConnectionFailure failure) => new ReadOutcome.Failed(failure);
}
