using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Connections;

public sealed class DeviceSessionTests
{
    private readonly FakeConnector _connector = new();
    private readonly DeviceSession _session;

    public DeviceSessionTests() => _session = new DeviceSession(_connector);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "TCP-08 a read sends one request to the entered server, Unit ID and range")]
    public async Task ReadsOnce()
    {
        _connector.Answer = _ => Task.FromResult<ReadOutcome>(new ReadOutcome.Values([7, 8]));

        var outcome = await _session.ReadAsync(Settings("plc", 5020, 9), Range(3, 2), Token);

        var connection = Assert.Single(_connector.Connections);
        Assert.Equal(("plc", 5020), (connection.Endpoint.Host.Value, connection.Endpoint.Port.Value));
        var (unit, range) = Assert.Single(connection.Reads);
        Assert.Equal((9, 3, 2), (unit.Value, range.Start.Value, range.Quantity));
        Assert.Equal<ushort>([7, 8], Assert.IsType<ReadOutcome.Values>(outcome).Items);
    }

    private static TcpSettings Settings(string host = "plc", int port = 502, int unit = 1) => new(
        new TcpEndpoint(ServerHost.Create(host).Value!, TcpPort.Create(port).Value!),
        UnitId.Create(unit).Value!,
        ResponseTimeout.Create(1000).Value!);

    private static ReadRange Range(int start = 0, int quantity = 1) =>
        ReadRange.Create(ModbusArea.HoldingRegisters, ModbusAddress.Create(start, AddressBase.Zero).Value!, quantity).Value!;
}
