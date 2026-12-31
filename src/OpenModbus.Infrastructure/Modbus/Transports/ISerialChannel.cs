namespace OpenModbus.Infrastructure.Modbus;

internal interface ISerialChannel : IChannel
{
    /// <summary>Throws away what arrived so far.</summary>
    /// <returns>Whether there was anything.</returns>
    bool DiscardInput();
}
