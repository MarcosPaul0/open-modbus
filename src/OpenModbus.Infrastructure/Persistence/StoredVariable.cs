using OpenModbus.Domain;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>
/// A variable as the values that go to the disk, whatever the format of the file. A value that does
/// not apply to the interpretation is null.
/// </summary>
/// <param name="Address">The one sent to the device, whatever the base.</param>
internal sealed record StoredVariable(
    string? Name,
    string? Description,
    string? Area,
    int? Address,
    int? AddressBase,
    string? Interpretation,
    string? Order,
    int? Bit,
    int? Registers,
    bool? SwapsBytes,
    string? Scale,
    string? Offset,
    int? Decimals,
    string? Unit,
    bool? IsObserved)
{
    private const string UInt16 = "uint16";

    private static readonly IReadOnlyDictionary<ModbusArea, string> _areas = new Dictionary<ModbusArea, string>
    {
        [ModbusArea.Coils] = "coils",
        [ModbusArea.DiscreteInputs] = "discrete-inputs",
        [ModbusArea.HoldingRegisters] = "holding-registers",
        [ModbusArea.InputRegisters] = "input-registers",
    };

    public static StoredVariable Of(Variable variable) => new(
        variable.Name.Value,
        variable.Description.Value,
        _areas[variable.Range.Area],
        variable.Range.Start.Value,
        (int)variable.Base,
        UInt16,
        Order: "ABCD",
        Bit: null,
        Registers: null,
        SwapsBytes: null,
        Scale: "1",
        Offset: "0",
        Decimals: null,
        Unit: "",
        variable.IsObserved);

    /// <summary>The variable, or null when some value of it makes no sense.</summary>
    public Variable? ToVariable(VariableId id) =>
        VariableName.Create(Name).Value is { } name
        && VariableDescription.Create(Description).Value is { } description
        && _areas.Where(area => area.Value == Area).Select(area => (ModbusArea?)area.Key).SingleOrDefault() is { } area
        && ModbusAddress.Create(Address ?? -1, Domain.Variables.AddressBase.Zero).Value is { } address
        && AddressBase is 0 or 1
        && Interpretation == UInt16
        && IsObserved is { } isObserved
            ? Variable.Create(id, name, description, area, address, (AddressBase)AddressBase, new Interpretation.Number(NumberType.UInt16), isObserved).Value
            : null;
}
