using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>Opens a connection of any kind. Nothing else chooses by the kind.</summary>
internal sealed class ModbusConnector(IEnumerable<ITransportFactory> transports, TimeProvider timeProvider) : IModbusConnector
{
    private readonly Dictionary<Type, ITransportFactory> _transports = transports.ToDictionary(transport => transport.SettingsType);

    public async Task<ConnectOutcome> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        var transport = _transports[settings.GetType()];
        using var deadline = new Deadline(settings.Timeout, timeProvider, cancellationToken);
        try
        {
            var channel = await transport.OpenChannelAsync(settings, deadline.Token).ConfigureAwait(false);
            return new ConnectOutcome.Opened(new ModbusConnection(channel, settings, transport, timeProvider));
        }
        catch (Exception error) when (FailureMapper.FromConnect(error, deadline, transport) is { } failure)
        {
            return new ConnectOutcome.Failed(failure);
        }
    }
}
