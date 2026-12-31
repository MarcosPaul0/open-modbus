namespace OpenModbus.Infrastructure.Modbus;

/// <summary>How a request becomes bytes, and how its own answer is told from any other.</summary>
internal interface IFrameExchange
{
    /// <param name="request">The function code and its data.</param>
    /// <returns>The function code, the count of bytes and the data.</returns>
    /// <exception cref="DeviceRefusedException">The device answered with a Modbus exception.</exception>
    /// <exception cref="MalformedResponseException">What arrived is not the answer to this request.</exception>
    Task<byte[]> ExchangeAsync(byte unit, ReadOnlyMemory<byte> request, CancellationToken cancellationToken);
}
