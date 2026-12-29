namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>What the user chooses to make of the registers. The rest of the form follows it.</summary>
internal enum InterpretationKind
{
    UInt16,
    Int16,
    UInt32,
    Int32,
    UInt64,
    Int64,
    Float32,
    Float64,
    Text,
    Bit,
}
