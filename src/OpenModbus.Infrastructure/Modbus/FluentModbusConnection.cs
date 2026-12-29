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
    private readonly TimeProvider _timeProvider;
    private readonly CheckedModbusClient _modbus;

    public FluentModbusConnection(TcpClient tcp, TimeProvider timeProvider)
    {
        (_tcp, _timeProvider) = (tcp, timeProvider);
        _modbus = new CheckedModbusClient(tcp.GetStream());
    }

    public bool HasUnexpectedData
    {
        get
        {
            try
            {
                return _tcp.Available > 0;
            }
            catch (Exception error) when (error is SocketException or ObjectDisposedException)
            {
                // The connection broke while idle, or is being closed now, so it must not be used either.
                return true;
            }
        }
    }

    public async Task<ReadOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        using var deadline = new Deadline(timeout, _timeProvider, cancellationToken);
        try
        {
            var data = await RequestAsync((byte)unit.Value, range, deadline.Token).ConfigureAwait(false);
            return data.Length == ExpectedLength(range)
                ? new ReadOutcome.Values(Decode(data.Span, range))
                : new ReadOutcome.Failed(ConnectionFailure.MalformedResponse);
        }
        catch (Exception error) when (error is ModbusException or MalformedResponseException or DeviceRefusedException or IOException or SocketException or InvalidOperationException or OperationCanceledException)
        {
            return FailureMapper.FromRead(error, deadline);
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
