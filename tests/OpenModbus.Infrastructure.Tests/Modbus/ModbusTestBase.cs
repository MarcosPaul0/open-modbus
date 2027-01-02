using Microsoft.Extensions.Time.Testing;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

/// <summary>The real adapter against a simulated server.</summary>
public abstract class ModbusTestBase : IDisposable
{
    private readonly ModbusConnector _connector;

    protected ModbusTestBase() => _connector = new([new TcpTransportFactory()], Time);

    /// <summary>Stands still until a test advances it.</summary>
    protected FakeTimeProvider Time { get; } = new();

    protected SimulatedServer Server { get; } = SimulatedServer.Start();

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected static ResponseTimeout Timeout { get; } = ResponseTimeout.Create(1000).Value!;

    public void Dispose()
    {
        Server.Dispose();
        GC.SuppressFinalize(this);
    }

    protected Task<ConnectOutcome> ConnectAsync(string host, int port) =>
        _connector.ConnectAsync(Settings(host, port), Token);

    private protected static TcpSettings Settings(string host, int port) =>
        new(new(ServerHost.Create(host).Value!, TcpPort.Create(port).Value!), UnitId.Create(1).Value!, Timeout);

    protected async Task<IModbusConnection> OpenAsync() =>
        Assert.IsType<ConnectOutcome.Opened>(await ConnectAsync(SimulatedServer.Host, Server.Port)).Connection;

    protected static async Task<ReadOutcome> ReadAsync(IModbusConnection connection, ModbusArea area, int start, int quantity, int unit = 1, CancellationToken? token = null) =>
        (await connection.ReadAsync(
            UnitId.Create(unit).Value!,
            ReadRange.Create(area, ModbusAddress.Create(start, AddressBase.Zero).Value!, quantity).Value!,
            Timeout,
            token ?? Token)).Outcome;

    protected async Task<ReadOutcome> ReadAsync(ModbusArea area, int start, int quantity, int unit = 1)
    {
        using var connection = await OpenAsync();
        return await ReadAsync(connection, area, start, quantity, unit);
    }
}
