using System.Buffers.Binary;

namespace OpenModbus.Domain.Variables;

/// <summary>How what is read at the addresses of a variable becomes its value.</summary>
public abstract record Interpretation
{
    private Interpretation()
    {
    }

    /// <summary>How many addresses the value takes.</summary>
    public abstract int Quantity { get; }

    /// <param name="read">One item per address, as the device sent them.</param>
    public abstract VariableValue Decode(IReadOnlyList<ushort> read);

    /// <summary>Whether what one decoded is also the value of the other, whatever the way of writing it.</summary>
    internal virtual bool DecodesTheSameAs(Interpretation other) => Equals(other);

    /// <summary>Whether it makes sense in an area of bits, or in one of registers.</summary>
    internal bool Suits(ModbusArea area) => area.IsBits() == this is State;

    /// <summary>A coil or a discrete input, which has nothing to interpret.</summary>
    public sealed record State : Interpretation
    {
        public override int Quantity => 1;

        public override VariableValue Decode(IReadOnlyList<ushort> read) => new VariableValue.Flag(read[0] != 0);
    }

    /// <summary>One bit of a register.</summary>
    public sealed record Bit(BitNumber Position) : Interpretation
    {
        public override int Quantity => 1;

        public override VariableValue Decode(IReadOnlyList<ushort> read) => new VariableValue.Flag(((read[0] >> Position.Value) & 1) == 1);
    }

    /// <summary>ASCII, with two characters in each register.</summary>
    public sealed record Text(TextLength Length, bool SwapsBytes) : Interpretation
    {
        private const byte Space = 0x20;
        private const byte LastPrintable = 0x7E;
        private const char NotPrintable = '·';

        public override int Quantity => Length.Value;

        public override VariableValue Decode(IReadOnlyList<ushort> read)
        {
            var bytes = BytesOf(read, SwapsBytes).TakeWhile(letter => letter != 0);
            var text = string.Concat(bytes.Select(letter => letter is >= Space and <= LastPrintable ? (char)letter : NotPrintable));
            return new VariableValue.Characters(text.TrimEnd(' '));
        }
    }

    public sealed record Number(NumberType Type, RegisterOrder Order = RegisterOrder.Abcd, Conversion? Conversion = null, NumberDisplay? Display = null) : Interpretation
    {
        public Conversion Conversion { get; } = Conversion ?? Conversion.None;

        public NumberDisplay Display { get; } = Display ?? NumberDisplay.Plain;

        /// <summary>A single register has no order to choose, so it always gives the first one.</summary>
        public RegisterOrder Order { get; } = Type.Registers() == 1 ? RegisterOrder.Abcd : Order;

        public override int Quantity => Type.Registers();

        public override VariableValue Decode(IReadOnlyList<ushort> read)
        {
            var registers = Order is RegisterOrder.Cdab or RegisterOrder.Dcba ? read.Reverse() : read;
            ReadOnlySpan<byte> bytes = BytesOf(registers, Order is RegisterOrder.Badc or RegisterOrder.Dcba).ToArray();
            return Conversion.Apply(Type switch
            {
                NumberType.UInt16 => new VariableValue.Exact(BinaryPrimitives.ReadUInt16BigEndian(bytes)),
                NumberType.Int16 => new VariableValue.Exact(BinaryPrimitives.ReadInt16BigEndian(bytes)),
                NumberType.UInt32 => new VariableValue.Exact(BinaryPrimitives.ReadUInt32BigEndian(bytes)),
                NumberType.Int32 => new VariableValue.Exact(BinaryPrimitives.ReadInt32BigEndian(bytes)),
                NumberType.UInt64 => new VariableValue.Exact(BinaryPrimitives.ReadUInt64BigEndian(bytes)),
                NumberType.Int64 => new VariableValue.Exact(BinaryPrimitives.ReadInt64BigEndian(bytes)),
                NumberType.Float32 => VariableValue.Of(BinaryPrimitives.ReadSingleBigEndian(bytes)),
                NumberType.Float64 => VariableValue.Of(BinaryPrimitives.ReadDoubleBigEndian(bytes)),
                _ => throw new InvalidOperationException($"Unknown type: {Type}"),
            });
        }

        internal override bool DecodesTheSameAs(Interpretation other) =>
            other is Number number && (Type, Order, Conversion) == (number.Type, number.Order, number.Conversion);
    }

    /// <summary>The bytes of each register, the most significant first unless they are swapped.</summary>
    private static IEnumerable<byte> BytesOf(IEnumerable<ushort> registers, bool swaps) =>
        registers.SelectMany(register => swaps ? new[] { (byte)register, (byte)(register >> 8) } : [(byte)(register >> 8), (byte)register]);
}
