using System.Buffers.Binary;
using System.Net.Sockets;
using FluentModbus;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Modbus;

internal sealed class FluentModbusConnection : IModbusConnection
{
    private readonly TcpClient _tcp;
    private readonly ModbusTcpClient _modbus = new();

    public FluentModbusConnection(TcpClient tcp)
    {
        _tcp = tcp;
        _modbus.Initialize(tcp, ModbusEndianness.BigEndian);
    }

    public async Task<ReadOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        try
        {
            var data = await RequestAsync((byte)unit.Value, range, cancellationToken).ConfigureAwait(false);
            return new ReadOutcome.Values(Decode(data.Span, range));
        }
        catch (Exception error) when (error is ModbusException or IOException or InvalidOperationException)
        {
            return new ReadOutcome.Failed(ConnectionFailure.Other);
        }
    }

    public void Dispose()
    {
        _modbus.Dispose();
        _tcp.Dispose();
    }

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
