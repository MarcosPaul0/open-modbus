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
    SerialPortRequired,
    SpeedNotAccepted,

    /// <summary>The value does not fit in the largest request of its connection.</summary>
    LargerThanLimit,

    /// <summary>Another variable of the connection gives the same value.</summary>
    SameVariable,

    /// <summary>A bit area has nothing to interpret, and a register always has.</summary>
    InterpretationMismatch,

    /// <summary>An alert has from 1 to 20 conditions, and no empty group.</summary>
    ConditionsOutOfRange,
    AlertTimeOutOfRange,

    /// <summary>A condition is about a variable that the connection does not have, or that has another kind of value.</summary>
    ConditionMismatch,
}
