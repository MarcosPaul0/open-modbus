using System.Buffers.Binary;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>An open connection of any kind: the time of each request, its values and the meaning of its failure.</summary>
internal sealed class ModbusConnection : IModbusConnection
{
    private readonly IFrameExchange _exchange;
    private readonly CheckedModbusClient _modbus;
    private readonly IChannel _channel;
    private readonly ITransportFactory _transport;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _closing = new();

    public ModbusConnection(IChannel channel, ConnectionSettings settings, ITransportFactory transport, TimeProvider timeProvider)
    {
        (_channel, _transport, _time) = (channel, transport, timeProvider);
        _exchange = transport.CreateExchange(channel, settings);
        _modbus = new(_exchange);
    }

    public bool HasUnexpectedData => _channel.HasUnexpectedData;

    public async Task<TimedOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        if (await SettleAsync(unit, range, timeout, cancellationToken).ConfigureAwait(false) is { } unsettled)
        {
            return new(unsettled, TimeSpan.Zero);
        }

        using var deadline = new Deadline(TimeSpan.FromMilliseconds(timeout.Value) + _exchange.TimeOnLine(range), _time, cancellationToken);
        var sent = _time.GetTimestamp();
        ReadOutcome outcome;
        try
        {
            var data = await RequestAsync((byte)unit.Value, range, deadline.Token).ConfigureAwait(false);
            outcome = data.Length == ExpectedLength(range)
                ? new ReadOutcome.Values(Decode(data.Span, range))
                : new ReadOutcome.Failed(ConnectionFailure.MalformedResponse);
        }
        catch (Exception error) when (FailureMapper.FromRead(error, deadline, _transport) is { } failure)
        {
            outcome = failure;
        }

        return new(outcome, _time.GetElapsedTime(sent));
    }

    public void Dispose()
    {
        _closing.Cancel();
        _channel.Dispose();
    }

    /// <returns>Why nothing can be sent, or null when the line is ready.</returns>
    private async Task<ReadOutcome?> SettleAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        // The exchange limits this wait by itself, so only the user ends it from outside.
        using var unlimited = new Deadline(Timeout.InfiniteTimeSpan, _time, cancellationToken);

        // Nothing is being read yet, so closing the channel would not end the wait.
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(unlimited.Token, _closing.Token);
        try
        {
            await _exchange.SettleAsync(unit, range, timeout, ended.Token).ConfigureAwait(false);
            return null;
        }
        catch (Exception error) when (FailureMapper.FromRead(error, unlimited, _transport) is { } failure)
        {
            return failure;
        }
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
