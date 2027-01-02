using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class StoredBackgroundTests : StoreTestBase
{
    [Fact(DisplayName = "BACK-47 BACK-43 the open connection and what the user was told are the same after reopening, and one changes without the other")]
    public async Task KeepsBoth()
    {
        var pump = Profile("Pump");
        await Open().WriteAsync(new() { Put = [pump], Language = Language.English }, Token);
        Assert.Equal((null, false, Language.English), await LoadAsync());

        Assert.Null(await Open().WriteAsync(new() { LastOpen = new(pump.Id) }, Token));
        Assert.Equal((pump.Id, false, Language.English), await LoadAsync());

        Assert.Null(await Open().WriteAsync(new() { ToldBackground = true }, Token));
        Assert.Equal((pump.Id, true, Language.English), await LoadAsync());

        Assert.Null(await Open().WriteAsync(new() { LastOpen = new(null) }, Token));
        Assert.Equal((null, true, Language.English), await LoadAsync());
    }

    [Fact(DisplayName = "BACK-21 what the user was told is stored where nothing ever was")]
    public async Task StoresFirst()
    {
        Assert.Null(await Open().WriteAsync(new() { ToldBackground = true }, Token));

        Assert.Equal((null, true, null), await LoadAsync());
    }

    [Fact(DisplayName = "BACK-45 removing the connection that was open forgets it, and nothing else")]
    public async Task ForgetsRemoved()
    {
        var pump = Profile("Pump");
        await Open().WriteAsync(new() { Put = [pump], LastOpen = new(pump.Id), ToldBackground = true }, Token);

        Assert.Null(await Open().WriteAsync(new() { Removed = pump.Id }, Token));

        Assert.Equal((null, true, null), await LoadAsync());
    }

    private async Task<(ProfileId? LastOpen, bool HasTold, Language? Language)> LoadAsync()
    {
        var loaded = Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token));
        return (loaded.LastOpen, loaded.HasToldBackground, loaded.Language);
    }
}
