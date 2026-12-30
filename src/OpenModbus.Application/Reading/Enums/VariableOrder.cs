namespace OpenModbus.Application.Reading;

public enum VariableOrder
{
    Name,

    /// <summary>By area, then by the address sent, then by name.</summary>
    Address,
}
