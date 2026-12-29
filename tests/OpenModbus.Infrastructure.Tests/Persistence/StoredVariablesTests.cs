using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class StoredVariablesTests : StoreTestBase
{
    [Fact(DisplayName = "VAR-60 the variables of each profile are the same when another run of the application opens the database")]
    public async Task KeepsVariables()
    {
        var level = Variable("Nível Nº 1", 65_535, "Tanque de água", ModbusArea.InputRegisters, AddressBase.One, isObserved: false);
        var pump = Variable("Pump", 3);
        var (boiler, mill) = (Profile("Boiler"), Profile("Mill"));
        Assert.Null(await Open().WriteAsync(new() { Put = [boiler, mill], PutVariables = [new(boiler.Id, pump), new(boiler.Id, level), new(mill.Id, Variable("Pump"))] }, Token));

        var profiles = await ProfilesAsync();

        Assert.Equal([level, pump], profiles.Single(profile => profile.Id == boiler.Id).Variables);
        Assert.Equal("Pump", Assert.Single(profiles.Single(profile => profile.Id == mill.Id).Variables).Name.Value);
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

    private async Task<IReadOnlyList<ConnectionProfile>> ProfilesAsync() => Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token)).Profiles;
}
