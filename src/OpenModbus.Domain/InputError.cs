namespace OpenModbus.Domain;

/// <summary>Why a value entered by the user was refused.</summary>
public enum InputError
{
    NameRequired,
    NameTooLong,
    HostRequired,
    PortOutOfRange,
    UnitIdOutOfRange,
    TimeoutOutOfRange,
    AddressOutOfRange,
    QuantityOutOfRange,
    DescriptionTooLong,
    NameInUse,
    BitOutOfRange,
    TextLengthOutOfRange,
    ScaleInvalid,
    OffsetInvalid,
    DecimalsOutOfRange,
    UnitTooLong,
    IntervalOutOfRange,
    LargestGapOutOfRange,
    MaxRegistersOutOfRange,
    MaxBitsOutOfRange,

    /// <summary>A bit area has nothing to interpret, and a register always has.</summary>
    InterpretationMismatch,
}
