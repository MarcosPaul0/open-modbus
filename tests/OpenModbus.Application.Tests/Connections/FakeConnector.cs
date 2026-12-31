using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Tests.Connections;

/// <summary>A device in memory. A test sets what it answers and then looks at the connections it received.</summary>
internal sealed class FakeConnector : IModbusConnector
{
    public List<FakeConnection> Connections { get; } = [];

    public ConnectionFailure? ConnectFailure { get; set; }

    /// <summary>When set, a connection opens only after it completes.</summary>
    public Task Opening { get; set; } = Task.CompletedTask;

    /// <summary>Measures how long each answer takes.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    public Func<ReadRange, Task<ReadOutcome>> Answer { get; set; } =
        range => Task.FromResult<ReadOutcome>(new ReadOutcome.Values(new ushort[range.Quantity]));

    public async Task<ConnectOutcome> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        await Opening;
        if (ConnectFailure is { } failure)
        {
            return new ConnectOutcome.Failed(failure);
        }

        var connection = new FakeConnection(this, settings);
        Connections.Add(connection);
        return new ConnectOutcome.Opened(connection);
    }
}

internal sealed class FakeConnection(FakeConnector connector, ConnectionSettings settings) : IModbusConnection
{
    private readonly CancellationTokenSource _closing = new();

    public TcpEndpoint Endpoint => ((TcpSettings)settings).Endpoint;

    public List<(UnitId Unit, ReadRange Range)> Reads { get; } = [];

    public bool HasUnexpectedData { get; set; }

    public bool IsClosed { get; private set; }

    /// <summary>Ends like a real one when it is cancelled, or closed, before the answer.</summary>
    public async Task<TimedOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        Reads.Add((unit, range));
        var sent = connector.Time.GetTimestamp();
        var answer = connector.Answer(range);
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closing.Token);
        try
        {
            return new(await answer.WaitAsync(ended.Token), connector.Time.GetElapsedTime(sent));
        }
        catch (OperationCanceledException)
        {
            return new(new ReadOutcome.Failed(cancellationToken.IsCancellationRequested ? ConnectionFailure.Cancelled : ConnectionFailure.Other), TimeSpan.Zero);
        }
    }

    public void Dispose()
    {
        IsClosed = true;
        _closing.Cancel();
    }
}
