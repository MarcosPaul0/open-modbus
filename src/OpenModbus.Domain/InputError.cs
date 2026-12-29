namespace OpenModbus.Domain;

/// <summary>Why a value entered by the user was refused.</summary>
public enum InputError
{
    HostRequired,
    PortOutOfRange,
    UnitIdOutOfRange,
    TimeoutOutOfRange,
    AddressOutOfRange,
    QuantityOutOfRange,
}
