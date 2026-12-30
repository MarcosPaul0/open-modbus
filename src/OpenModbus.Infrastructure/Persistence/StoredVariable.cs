using System.Globalization;
using OpenModbus.Domain;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using Kind = OpenModbus.Domain.Variables.Interpretation;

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
    int? IntervalMs,
    bool? IsObserved)
{
    private const string State = "state";
    private const string SingleBit = "bit";
    private const string Characters = "text";

    private static readonly IReadOnlyDictionary<NumberType, string> _types = new Dictionary<NumberType, string>
    {
        [NumberType.UInt16] = "uint16",
        [NumberType.Int16] = "int16",
        [NumberType.UInt32] = "uint32",
        [NumberType.Int32] = "int32",
        [NumberType.UInt64] = "uint64",
        [NumberType.Int64] = "int64",
        [NumberType.Float32] = "float32",
        [NumberType.Float64] = "float64",
    };

    private static readonly IReadOnlyDictionary<RegisterOrder, string> _orders = new Dictionary<RegisterOrder, string>
    {
        [RegisterOrder.Abcd] = "ABCD",
        [RegisterOrder.Cdab] = "CDAB",
        [RegisterOrder.Badc] = "BADC",
        [RegisterOrder.Dcba] = "DCBA",
    };

    private static readonly IReadOnlyDictionary<ModbusArea, string> _areas = new Dictionary<ModbusArea, string>
    {
        [ModbusArea.Coils] = "coils",
        [ModbusArea.DiscreteInputs] = "discrete-inputs",
        [ModbusArea.HoldingRegisters] = "holding-registers",
        [ModbusArea.InputRegisters] = "input-registers",
    };

    public static StoredVariable Of(Variable variable)
    {
        var stored = new StoredVariable(
            variable.Name.Value,
            variable.Description.Value,
            _areas[variable.Range.Area],
            variable.Range.Start.Value,
            (int)variable.Base,
            State,
            Order: null,
            Bit: null,
            Registers: null,
            SwapsBytes: null,
            Scale: null,
            Offset: null,
            Decimals: null,
            Unit: null,
            variable.Interval?.Value,
            variable.IsObserved);
        return variable.Interpretation switch
        {
            Kind.State => stored,
            Kind.Bit(var number) => stored with { Interpretation = SingleBit, Bit = number.Value },
            Kind.Text(var length, var swaps) => stored with { Interpretation = Characters, Registers = length.Value, SwapsBytes = swaps },
            Kind.Number number => stored with
            {
                Interpretation = _types[number.Type],
                Order = _orders[number.Order],
                Scale = Text(number.Conversion.Scale),
                Offset = Text(number.Conversion.Offset),
                Decimals = number.Display.Decimals,
                Unit = number.Display.Unit,
            },
            _ => throw new ArgumentOutOfRangeException(nameof(variable)),
        };
    }

    /// <summary>The variable, or null when some value of it makes no sense.</summary>
    public Variable? ToVariable(VariableId id) =>
        VariableName.Create(Name).Value is { } name
        && VariableDescription.Create(Description).Value is { } description
        && KeyOf(_areas, Area) is { } area
        && ModbusAddress.Create(Address ?? -1, Domain.Variables.AddressBase.Zero).Value is { } address
        && AddressBase is 0 or 1
        && ToInterpretation() is { } interpretation
        && (IntervalMs is null || ReadInterval.Create(IntervalMs.Value).IsValid)
        && IsObserved is { } isObserved
            ? Variable.Create(id, name, description, area, address, (AddressBase)AddressBase, interpretation, IntervalMs is { } interval ? ReadInterval.Create(interval).Value : null, isObserved).Value
            : null;

    private Kind? ToInterpretation() => Interpretation switch
    {
        State => new Kind.State(),
        SingleBit when BitNumber.Create(Bit ?? -1).Value is { } number => new Kind.Bit(number),
        Characters when TextLength.Create(Registers ?? -1).Value is { } length && SwapsBytes is { } swaps => new Kind.Text(length, swaps),
        _ when KeyOf(_types, Interpretation) is { } type
            && KeyOf(_orders, Order) is { } order
            && Conversion.Create(DecimalInput.Parse(Scale), DecimalInput.Parse(Offset)).Value is { } conversion
            && Unit is not null
            && NumberDisplay.Create(Decimals, Unit).Value is { } display => new Kind.Number(type, order, conversion, display),
        _ => null,
    };

    // As text, no digit is lost on the way to the disk and back.
    private static string Text(decimal number) => number.ToString(CultureInfo.InvariantCulture);

    private static T? KeyOf<T>(IReadOnlyDictionary<T, string> names, string? name)
        where T : struct => names.Where(known => known.Value == name).Select(known => (T?)known.Key).SingleOrDefault();
}
