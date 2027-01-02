using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class StoredVariablesTests : StoreTestBase
{
    [Fact(DisplayName = "VAR-60 the variables of each profile are the same when another run of the application opens the database")]
    public async Task KeepsVariables()
    {
        var level = Variable("Nível Nº 1", 65_535, "Tanque de água", ModbusArea.InputRegisters, AddressBase.One, isObserved: false, interval: 3_600_000);
        var pump = Variable("Pump", 3);
        var (boiler, mill) = (Profile("Boiler"), Profile("Mill"));
        Assert.Null(await Open().WriteAsync(new() { Put = [boiler, mill], PutVariables = [new(boiler.Id, pump), new(boiler.Id, level), new(mill.Id, Variable("Pump"))] }, Token));

        var profiles = await ProfilesAsync();

        Assert.Equal([level, pump], profiles.Single(profile => profile.Id == boiler.Id).Variables);
        Assert.Equal("Pump", Assert.Single(profiles.Single(profile => profile.Id == mill.Id).Variables).Name.Value);
    }

    [Fact(DisplayName = "VAR-60 every interpretation is the same after reopening")]
    public async Task KeepsInterpretations()
    {
        var boiler = Profile("Boiler");
        List<Variable> variables =
        [
            Variable("A coil", area: ModbusArea.Coils, interpretation: new Interpretation.State()),
            Variable("A discrete input", area: ModbusArea.DiscreteInputs, interpretation: new Interpretation.State()),
            Variable("B bit", interpretation: new Interpretation.Bit(BitNumber.Create(15).Value!)),
            .. from type in Enum.GetValues<NumberType>() from order in Enum.GetValues<RegisterOrder>() select Variable($"C {type} {order}", interpretation: new Interpretation.Number(type, order)),
            Variable("C scaled", interpretation: new Interpretation.Number(NumberType.Int16, Conversion: Conversion.Create(-0.0000000001m, 999_999_999.9999999999m).Value, Display: NumberDisplay.Create(10, "m³/h").Value)),
            Variable("C rounded", interpretation: new Interpretation.Number(NumberType.UInt16, Conversion: Conversion.Create(1_000_000_000, -0.1m).Value, Display: NumberDisplay.Create(0, "").Value)),
            Variable("D text", interpretation: new Interpretation.Text(TextLength.Create(125).Value!, SwapsBytes: true)),
            Variable("E text", interpretation: new Interpretation.Text(TextLength.Create(1).Value!, SwapsBytes: false)),
        ];
        await Open().WriteAsync(new() { Put = [boiler], PutVariables = [.. variables.Select(variable => new OwnedVariable(boiler.Id, variable))] }, Token);

        Assert.Equal(variables.OrderBy(variable => variable.Name.Key, StringComparer.Ordinal), Assert.Single(await ProfilesAsync()).Variables);
    }

    [Theory(DisplayName = "VAR-60 PROF-26 a stored variable that makes no sense counts as a damaged configuration, which is put aside")]
    [InlineData("interpretation = 'int128'")]
    [InlineData("interpretation = 'state'")]
    [InlineData("interpretation = 'bit', bit = 16")]
    [InlineData("interpretation = 'text', registers = 126, swaps_bytes = 0")]
    [InlineData("interpretation = 'text', registers = 1, swaps_bytes = NULL")]
    [InlineData("register_order = 'DBCA'")]
    [InlineData("register_order = NULL")]
    [InlineData("scale = '0'")]
    [InlineData("scale = NULL")]
    [InlineData("value_offset = 'x'")]
    [InlineData("decimals = 11")]
    [InlineData("unit = 'a unit of 21 characte'")]
    [InlineData("area = 'files'")]
    [InlineData("address = 65536")]
    [InlineData("address = 65535, interpretation = 'int32'")]
    [InlineData("address_base = 2")]
    [InlineData("name = ' '")]
    [InlineData("interval_ms = 99")]
    public async Task RefusesInvalidVariable(string change)
    {
        var boiler = Profile("Boiler");
        await Open().WriteAsync(new() { Put = [boiler], PutVariables = [new(boiler.Id, Variable("Level"))] }, Token);
        Query($"UPDATE variable SET {change}");

        Assert.IsType<LoadOutcome.Replaced>(await Create().LoadAsync(Token));
    }

    [Fact(DisplayName = "PLAN-50 the interval of each variable is the same after reopening, and can become blank again")]
    public async Task KeepsIntervals()
    {
        var (boiler, slow, plain) = (Profile("Boiler"), Variable("Slow", interval: 5000), Variable("Plain"));
        await Open().WriteAsync(new() { Put = [boiler], PutVariables = [new(boiler.Id, slow), new(boiler.Id, plain)] }, Token);
        Assert.Equal([null, 5000], (await ProfilesAsync())[0].Variables.Select(variable => variable.Interval?.Value));

        var blank = Domain.Variables.Variable.Create(slow.Id, slow.Name, slow.Description, slow.Range.Area, slow.Range.Start, slow.Base, slow.Interpretation, null, isObserved: true).Value!;
        await Open().WriteAsync(new() { PutVariables = [new(boiler.Id, blank)] }, Token);

        Assert.All((await ProfilesAsync())[0].Variables, variable => Assert.Null(variable.Interval));
    }

    [Fact(DisplayName = "VAR-67 a profile that is stored again keeps its variables")]
    public async Task KeepsVariablesOfChangedProfile()
    {
        var (pump, level) = (Profile("Pump"), Variable("Level"));
        await Open().WriteAsync(new() { Put = [pump], PutVariables = [new(pump.Id, level)] }, Token);

        await Open().WriteAsync(new() { Put = [pump with { Name = Profile("Mill").Name }] }, Token);

        var stored = Assert.Single(await ProfilesAsync());
        Assert.Equal(("Mill", level), (stored.Name.Value, Assert.Single(stored.Variables)));
    }

    [Fact(DisplayName = "VAR-68 a removed profile takes all of its variables from the disk, and no other")]
    public async Task RemovesVariablesOfProfile()
    {
        var (boiler, mill) = (Profile("Boiler"), Profile("Mill"));
        await Open().WriteAsync(new() { Put = [boiler, mill], PutVariables = [new(boiler.Id, Variable("Level")), new(boiler.Id, Variable("Pump")), new(mill.Id, Variable("Level"))] }, Token);
        Assert.Equal(3L, Query("SELECT count(*) FROM variable"));

        Assert.Null(await Open().WriteAsync(new() { Removed = boiler.Id }, Token));

        Assert.Equal(1L, Query("SELECT count(*) FROM variable"));
        Assert.Single(Assert.Single(await ProfilesAsync()).Variables);
    }

    private async Task<IReadOnlyList<ConnectionProfile>> ProfilesAsync() => Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token)).Profiles;
}
