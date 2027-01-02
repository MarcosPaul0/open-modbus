using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Reading;

/// <summary>Variables for the tests of the plan, and the requests in a short form.</summary>
internal static class PlanSamples
{
    public static Variable Holding(int address, NumberType type = NumberType.UInt16) => Of(ModbusArea.HoldingRegisters, address, new Interpretation.Number(type));

    public static Variable Text(int address, int registers) => Of(ModbusArea.HoldingRegisters, address, new Interpretation.Text(TextLength.Create(registers).Value!, SwapsBytes: false));

    public static Variable Coil(int address) => Of(ModbusArea.Coils, address, new Interpretation.State());

    public static Variable Of(ModbusArea area, int address, Interpretation interpretation) => Variable.Create(
        VariableId.New(),
        VariableName.Create($"{area} {address}").Value!,
        VariableDescription.Create("").Value!,
        area,
        ModbusAddress.Create(address, AddressBase.Zero).Value!,
        AddressBase.Zero,
        interpretation,
        interval: null,
        isObserved: true).Value!;

    /// <summary>A grouping that is on, with the default of each value that is left out.</summary>
    public static Grouping Within(int gap = 50, int registers = 125, int bits = 2000) => Grouping.Create(isOn: true, gap, registers, bits).Value!;

    /// <summary>Area, first and last address of each request.</summary>
    public static IEnumerable<(ModbusArea Area, int First, int Last)> Ranges(this IEnumerable<PlannedRequest> requests) => requests.Select(request => Shape(request.Range));

    public static (ModbusArea Area, int First, int Last) Shape(ReadRange range) => (range.Area, range.Start.Value, range.Start.Value + range.Quantity - 1);

    /// <summary>Any mix of areas, types, repeated and overlapping addresses that fits in the limit, always the same for a seed.</summary>
    public static IReadOnlyList<Variable> Random(Random random, int registerLimit)
    {
        var spread = random.Next(1, 1_500);
        return [.. Enumerable.Range(0, random.Next(1, 60)).Select(_ => random.Next(6) switch
        {
            0 => Coil(random.Next(spread * 3)),
            1 => Of(ModbusArea.DiscreteInputs, random.Next(spread * 3), new Interpretation.State()),
            2 => Text(random.Next(spread), random.Next(1, registerLimit + 1)),
            3 => Of(ModbusArea.InputRegisters, random.Next(spread), new Interpretation.Number(registerLimit < 4 ? NumberType.Int16 : NumberType.Float64)),
            _ => Holding(random.Next(spread), registerLimit < 2 ? NumberType.Int16 : NumberType.Float32),
        })];
    }
}
