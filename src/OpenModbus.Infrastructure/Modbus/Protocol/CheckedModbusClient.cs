using FluentModbus;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>Lets FluentModbus build the requests, and leaves to the exchange what depends on the kind of connection.</summary>
internal sealed class CheckedModbusClient(IFrameExchange exchange) : ModbusClient
{
    public override bool IsConnected => true;

    protected override async Task<Memory<byte>> TransceiveFrameAsync(
        byte unitIdentifier,
        ModbusFunctionCode functionCode,
        Action<ExtendedBinaryWriter> extendFrame,
        CancellationToken cancellationToken = default)
    {
        using var frame = new MemoryStream();
        using var writer = new ExtendedBinaryWriter(frame);
        extendFrame(writer);
        writer.Flush();
        return await exchange.ExchangeAsync(unitIdentifier, frame.ToArray(), cancellationToken).ConfigureAwait(false);
    }

    protected override Span<byte> TransceiveFrame(byte unitIdentifier, ModbusFunctionCode functionCode, Action<ExtendedBinaryWriter> extendFrame) =>
        throw new NotSupportedException("Every request is asynchronous.");
}
