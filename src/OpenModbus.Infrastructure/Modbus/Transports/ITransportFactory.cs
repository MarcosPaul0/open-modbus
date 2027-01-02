using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>
/// Creates everything that depends on the kind of a connection. The parts only work with each other,
/// so whoever uses them never chooses one alone.
/// </summary>
internal interface ITransportFactory
{
    /// <summary>The settings that it accepts.</summary>
    Type SettingsType { get; }

    /// <summary>Ends with the token, also when the system ignores it. A channel that opens later is closed.</summary>
    Task<IChannel> OpenChannelAsync(ConnectionSettings settings, CancellationToken cancellationToken);

    IFrameExchange CreateExchange(IChannel channel, ConnectionSettings settings);

    /// <summary>What an error of the channel means, or null when it is not one that a channel is expected to cause.</summary>
    /// <param name="isOpening">Whether it came from the opening, and not from a request.</param>
    ConnectionFailure? FailureOf(Exception error, bool isOpening);
}
