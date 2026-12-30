namespace OpenModbus.Domain.Variables;

/// <summary>
/// How a device sends a number that takes several registers, where A is the most significant byte.
/// With four registers the same names hold.
/// </summary>
public enum RegisterOrder
{
    /// <summary>As the protocol does it: the most significant register and byte first.</summary>
    Abcd,

    /// <summary>The least significant register first.</summary>
    Cdab,

    /// <summary>The two bytes of each register swapped.</summary>
    Badc,

    /// <summary>Both of the changes above.</summary>
    Dcba,
}
