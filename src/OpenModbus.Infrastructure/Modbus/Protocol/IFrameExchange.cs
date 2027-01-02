using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>How a request becomes bytes, and how its own answer is told from any other.</summary>
internal interface IFrameExchange
{
    /// <summary>Waits until this request may be sent. It is not part of the time that the device has to answer.</summary>
    /// <exception cref="MalformedResponseException">The line is never free.</exception>
    Task SettleAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken);

    /// <summary>How long a request and its whole answer take to travel, which is no delay of the device.</summary>
    TimeSpan TimeOnLine(ReadRange range);

    /// <param name="request">The function code and its data.</param>
    /// <returns>The function code, the count of bytes and the data.</returns>
    /// <exception cref="DeviceRefusedException">The device answered with a Modbus exception.</exception>
    /// <exception cref="MalformedResponseException">What arrived is not the answer to this request.</exception>
    Task<byte[]> ExchangeAsync(byte unit, ReadOnlyMemory<byte> request, CancellationToken cancellationToken);
}
