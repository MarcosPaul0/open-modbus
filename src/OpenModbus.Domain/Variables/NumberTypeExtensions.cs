namespace OpenModbus.Domain.Variables;

public static class NumberTypeExtensions
{
    /// <summary>How many registers a number of this type takes.</summary>
    public static int Registers(this NumberType type) => type switch
    {
        NumberType.UInt16 or NumberType.Int16 => 1,
        NumberType.UInt32 or NumberType.Int32 or NumberType.Float32 => 2,
        NumberType.UInt64 or NumberType.Int64 or NumberType.Float64 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
