using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Tests.Connections;

/// <summary>A device in memory. A test sets what it answers and then looks at the connections it received.</summary>
internal sealed class FakeConnector : IModbusConnector
{
    public List<FakeConnection> Connections { get; } = [];

    public ConnectionFailure? ConnectFailure { get; set; }

    public Func<ReadRange, Task<ReadOutcome>> Answer { get; set; } =
        range => Task.FromResult<ReadOutcome>(new ReadOutcome.Values(new ushort[range.Quantity]));

    public Task<ConnectOutcome> ConnectAsync(TcpEndpoint endpoint, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        if (ConnectFailure is { } failure)
        {
            return Task.FromResult<ConnectOutcome>(new ConnectOutcome.Failed(failure));
        }

        var connection = new FakeConnection(this, endpoint);
        Connections.Add(connection);
        return Task.FromResult<ConnectOutcome>(new ConnectOutcome.Opened(connection));
    }
}

internal sealed class FakeConnection(FakeConnector connector, TcpEndpoint endpoint) : IModbusConnection
{
    public TcpEndpoint Endpoint { get; } = endpoint;

    public List<(UnitId Unit, ReadRange Range)> Reads { get; } = [];

    public bool HasUnexpectedData { get; set; }

    public bool IsClosed { get; private set; }

    public Task<ReadOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        Reads.Add((unit, range));
        return connector.Answer(range);
    }

    public void Dispose() => IsClosed = true;
}
