using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class StoredReadingTests : StoreTestBase
{
    [Fact(DisplayName = "PLAN-50 the interval and the options of grouping of each connection are the same after reopening, also after a change")]
    public async Task KeepsOptions()
    {
        var (boiler, mill) = (Profile("Boiler") with { Reading = Options(100, false, 0, 1, 2) }, Profile("Mill"));
        await Open().WriteAsync(new() { Put = [boiler, mill] }, Token);
        Assert.Equal([boiler.Reading, ReadingOptions.Default], await ReadingsAsync());

        await Open().WriteAsync(new() { Put = [boiler with { Reading = Options(3_600_000, true, 125, 124, 1999) }] }, Token);

        Assert.Equal([Options(3_600_000, true, 125, 124, 1999), ReadingOptions.Default], await ReadingsAsync());
    }

    [Theory(DisplayName = "PLAN-50 PROF-26 stored options that make no sense count as a damaged configuration, which is put aside")]
    [InlineData("interval_ms = 99")]
    [InlineData("largest_gap = 126")]
    [InlineData("max_registers = 0")]
    [InlineData("max_bits = 2001")]
    [InlineData("max_registers = 19")]
    public async Task RefusesInvalidOptions(string change)
    {
        var boiler = Profile("Boiler");
        await Open().WriteAsync(new() { Put = [boiler], PutVariables = [new(boiler.Id, Text("Label", 20))] }, Token);
        Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token));
        Query($"UPDATE profile SET {change}");

        Assert.IsType<LoadOutcome.Replaced>(await Create().LoadAsync(Token));
    }

    [Fact(DisplayName = "PLAN-44 a limit smaller than a variable that another window stored is not written, and nothing else of the change is")]
    public async Task RefusesLimitOfOtherWindow()
    {
        var boiler = Profile("Boiler");
        await Open().WriteAsync(new() { Put = [boiler] }, Token);
        var store = Open();
        await Open().WriteAsync(new() { PutVariables = [new(boiler.Id, Text("Label", 20))] }, Token);

        var failure = await store.WriteAsync(new() { Put = [boiler with { Reading = Options(1000, true, 50, 19, 2000) }, Profile("Mill")] }, Token);

        Assert.Equal(StorageFailure.Conflict, failure);
        Assert.Equal([ReadingOptions.Default], await ReadingsAsync());
        Assert.Null(await store.WriteAsync(new() { Put = [boiler with { Reading = Options(1000, true, 50, 20, 2000) }] }, Token));
    }

    [Fact(DisplayName = "PLAN-45 a variable larger than a limit that another window stored is not written")]
    public async Task RefusesVariableOfOtherWindow()
    {
        var boiler = Profile("Boiler");
        await Open().WriteAsync(new() { Put = [boiler] }, Token);
        var store = Open();
        await Open().WriteAsync(new() { Put = [boiler with { Reading = Options(1000, true, 50, 19, 2000) }] }, Token);

        Assert.Equal(StorageFailure.Conflict, await store.WriteAsync(new() { PutVariables = [new(boiler.Id, Text("Label", 20))] }, Token));

        Assert.Equal(0L, Query("SELECT count(*) FROM variable"));
        Assert.Null(await store.WriteAsync(new() { PutVariables = [new(boiler.Id, Text("Label", 19))] }, Token));
    }

    [Fact(DisplayName = "PROF-23 a change to a connection that another program damaged is not written, and the reason says so")]
    public async Task ReportsDamage()
    {
        var (boiler, label) = (Profile("Boiler"), Text("Label", 20));
        await Open().WriteAsync(new() { Put = [boiler], PutVariables = [new(boiler.Id, label)] }, Token);
        var store = Open();
        Query("UPDATE variable SET area = 'files'");

        Assert.Equal(StorageFailure.Damaged, await store.WriteAsync(new() { Put = [boiler with { Name = ProfileName.Create("Mill").Value! }] }, Token));

        Assert.Equal("Boiler", Query("SELECT name FROM profile"));
    }

    private static Variable Text(string name, int registers) => Variable(name, interpretation: new Interpretation.Text(TextLength.Create(registers).Value!, SwapsBytes: false));

    private static ReadingOptions Options(int interval, bool isOn, int gap, int registers, int bits) =>
        new(ReadInterval.Create(interval).Value!, Grouping.Create(isOn, gap, registers, bits).Value!);

    /// <summary>How each connection is read, in the order of their names.</summary>
    private async Task<IEnumerable<ReadingOptions>> ReadingsAsync() =>
        Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token)).Profiles.OrderBy(profile => profile.Name.Key, StringComparer.Ordinal).Select(profile => profile.Reading);
}
