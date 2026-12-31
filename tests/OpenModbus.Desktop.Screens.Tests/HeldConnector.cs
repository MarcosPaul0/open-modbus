using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>The real connector, which a test can hold as a server that does not answer would.</summary>
internal sealed class HeldConnector(IModbusConnector connector) : IModbusConnector
{
    public Task Opening { get; set; } = Task.CompletedTask;

    /// <summary>How many connections were asked for.</summary>
    public int Attempts { get; private set; }

    public async Task<ConnectOutcome> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        Attempts++;
        await Opening.WaitAsync(cancellationToken).ContinueWith(_ => { }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        return cancellationToken.IsCancellationRequested
            ? new ConnectOutcome.Failed(ConnectionFailure.Cancelled)
            : await connector.ConnectAsync(settings, cancellationToken);
    }
}
