namespace OpenModbus.Domain.Variables;

/// <summary>How the bits of one or more registers make a number.</summary>
public enum NumberType
{
    UInt16,
    Int16,
    UInt32,
    Int32,
    UInt64,
    Int64,
    Float32,
    Float64,
}
