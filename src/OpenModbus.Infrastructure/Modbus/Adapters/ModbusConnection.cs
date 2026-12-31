using System.Buffers.Binary;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>An open connection of any kind: the time of each request, its values and the meaning of its failure.</summary>
internal sealed class ModbusConnection(IChannel channel, ConnectionSettings settings, ITransportFactory transport, TimeProvider timeProvider) : IModbusConnection
{
    private readonly CheckedModbusClient _modbus = new(transport.CreateExchange(channel, settings));

    public bool HasUnexpectedData => channel.HasUnexpectedData;

    public async Task<TimedOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        using var deadline = new Deadline(timeout, timeProvider, cancellationToken);
        var sent = timeProvider.GetTimestamp();
        ReadOutcome outcome;
        try
        {
            var data = await RequestAsync((byte)unit.Value, range, deadline.Token).ConfigureAwait(false);
            outcome = data.Length == ExpectedLength(range)
                ? new ReadOutcome.Values(Decode(data.Span, range))
                : new ReadOutcome.Failed(ConnectionFailure.MalformedResponse);
        }
        catch (Exception error) when (FailureMapper.FromRead(error, deadline, transport) is { } failure)
        {
            outcome = failure;
        }

        return new(outcome, timeProvider.GetElapsedTime(sent));
    }

    public void Dispose() => channel.Dispose();

    private Task<Memory<byte>> RequestAsync(byte unit, ReadRange range, CancellationToken cancellationToken)
    {
        var start = (ushort)range.Start.Value;
        var quantity = (ushort)range.Quantity;
        return range.Area switch
        {
            ModbusArea.Coils => _modbus.ReadCoilsAsync(unit, start, quantity, cancellationToken),
            ModbusArea.DiscreteInputs => _modbus.ReadDiscreteInputsAsync(unit, start, quantity, cancellationToken),
            ModbusArea.HoldingRegisters => _modbus.ReadHoldingRegistersAsync(unit, start, quantity, cancellationToken),
            ModbusArea.InputRegisters => _modbus.ReadInputRegistersAsync(unit, start, quantity, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(range)),
        };
    }

    // The answer may be complete in itself and still hold another quantity.
    private static int ExpectedLength(ReadRange range) => range.Area.IsBits() ? (range.Quantity + 7) / 8 : range.Quantity * 2;

    private static ushort[] Decode(ReadOnlySpan<byte> data, ReadRange range)
    {
        var values = new ushort[range.Quantity];
        for (var i = 0; i < values.Length; i++)
        {
            // The first bit is the least significant one of the first byte. Registers are big-endian.
            values[i] = range.Area.IsBits()
                ? (ushort)((data[i / 8] >> (i % 8)) & 1)
                : BinaryPrimitives.ReadUInt16BigEndian(data[(i * 2)..]);
        }

        return values;
    }
}
