using OpenModbus.Application.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class VariableSelectionTests
{
    private static readonly VariableReading _fresh = new VariableReading.Value(new VariableValue.Exact(1), IsStale: false);
    private static readonly VariableReading _stale = new VariableReading.Value(new VariableValue.Exact(1), IsStale: true);
    private static readonly VariableReading _refused = new VariableReading.Refused(2);

    [Theory(DisplayName = "LIVE-40 the search finds the name, the description and the address, ignoring case, accents and the spaces around it")]
    [InlineData("", "Nível,Pressão,Pump")]
    [InlineData("   ", "Nível,Pressão,Pump")]
    [InlineData("nivel", "Nível")]
    [InlineData("  PRESSAO ", "Pressão")]
    [InlineData("níVEL", "Nível")]
    [InlineData("caldeira", "Pressão")]
    [InlineData("p", "Pressão,Pump")]
    [InlineData("1", "Nível,Pump")]
    [InlineData("101", "Nível")]
    [InlineData("100", "")]
    public void Searches(string search, string expected)
    {
        Variable[] variables =
        [
            Of("Nível", 100, addressBase: AddressBase.One),
            Of("Pressão", 7, description: "Saída da Cáldeira"),
            Of("Pump", 41),
        ];

        Assert.Equal(expected, Names(variables, search: search));
    }

    [Fact(DisplayName = "LIVE-40 a search with half of a character finds nothing, and does not fail")]
    public void AcceptsBrokenText() => Assert.Equal("", Names([Of("Level", 1)], search: new string('\ud83d', 1)));

    [Theory(DisplayName = "LIVE-41 each state shows its own variables, and a problem is an exception or an old value of what is being read")]
    [InlineData(VariableState.All, "fresh,off,off paused,paused,paused refused,refused,stale,waiting")]
    [InlineData(VariableState.Observed, "fresh,paused,paused refused,refused,stale,waiting")]
    [InlineData(VariableState.WithProblem, "refused,stale")]
    [InlineData(VariableState.Paused, "paused,paused refused")]
    public void FollowsState(VariableState state, string expected)
    {
        (Variable Variable, VariableStatus Status)[] known =
        [
            (Of("fresh", 1), new(_fresh, null, IsPaused: false)),
            (Of("stale", 2), new(_stale, null, IsPaused: false)),
            (Of("refused", 3), new(_refused, null, IsPaused: false)),
            (Of("waiting", 4), VariableStatus.Unknown),
            (Of("paused", 5), new(_stale, null, IsPaused: true)),
            (Of("paused refused", 6), new(_refused, null, IsPaused: true)),
            (Of("off", 7, isObserved: false), new(_stale, null, IsPaused: false)),
            (Of("off paused", 8, isObserved: false), new(null, null, IsPaused: true)),
        ];
        var statuses = known.ToDictionary(one => one.Variable.Id, one => one.Status);

        Assert.Equal(expected, Names(known.Select(one => one.Variable), state: state, statusOf: id => statuses[id]));
    }

    [Fact(DisplayName = "LIVE-41 the state and the search work together")]
    public void Combines()
    {
        Variable[] variables = [Of("Pump 1", 1), Of("Pump 2", 2, isObserved: false), Of("Valve", 3)];

        Assert.Equal("Pump 1", Names(variables, search: "pump", state: VariableState.Observed));
    }

    [Fact(DisplayName = "LIVE-43 the names are sorted without telling capitals apart, and the inverse order is the same one backwards")]
    public void SortsByName()
    {
        Variable[] variables = [Of("pump", 1), Of("Boiler", 2), Of("Zone", 3), Of("mill", 4)];

        Assert.Equal("Boiler,mill,pump,Zone", Names(variables));
        Assert.Equal("Zone,pump,mill,Boiler", Names(variables, isDescending: true));
    }

    [Fact(DisplayName = "LIVE-44 the addresses are sorted by type of data, then by the address sent, whatever its base, and then by name")]
    public void SortsByAddress()
    {
        Variable[] variables =
        [
            Of("input", 0, ModbusArea.InputRegisters),
            Of("holding 10", 10),
            Of("holding 9 in base 1", 9, addressBase: AddressBase.One),
            Of("b", 9),
            Of("discrete", 1, ModbusArea.DiscreteInputs),
            Of("coil", 500, ModbusArea.Coils),
            Of("A", 9),
        ];
        const string Ascending = "coil,discrete,A,b,holding 9 in base 1,holding 10,input";

        Assert.Equal(Ascending, Names(variables, order: VariableOrder.Address));
        Assert.Equal(string.Join(',', Ascending.Split(',').Reverse()), Names(variables, order: VariableOrder.Address, isDescending: true));
    }

    private static string Names(
        IEnumerable<Variable> variables,
        string search = "",
        VariableState state = VariableState.All,
        VariableOrder order = VariableOrder.Name,
        bool isDescending = false,
        Func<VariableId, VariableStatus>? statusOf = null) =>
        string.Join(',', VariableSelection.Select(variables, statusOf ?? (_ => VariableStatus.Unknown), new(search, state, order, isDescending)).Select(variable => variable.Name.Value));

    /// <param name="sent">The address as the protocol carries it.</param>
    private static Variable Of(
        string name,
        int sent,
        ModbusArea area = ModbusArea.HoldingRegisters,
        AddressBase addressBase = AddressBase.Zero,
        string description = "",
        bool isObserved = true) => Variable.Create(
        VariableId.New(),
        VariableName.Create(name).Value!,
        VariableDescription.Create(description).Value!,
        area,
        ModbusAddress.Create(sent, AddressBase.Zero).Value!,
        addressBase,
        area is ModbusArea.Coils or ModbusArea.DiscreteInputs ? new Interpretation.State() : new Interpretation.Number(NumberType.UInt16),
        null,
        isObserved).Value!;
}
