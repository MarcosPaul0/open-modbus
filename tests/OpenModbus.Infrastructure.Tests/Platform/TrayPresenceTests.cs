using Microsoft.Extensions.Time.Testing;
using OpenModbus.Application.Background;
using OpenModbus.Infrastructure.Platform;
using OpenModbus.Infrastructure.Tests.Notifications;

namespace OpenModbus.Infrastructure.Tests.Platform;

public sealed class TrayPresenceTests : IAsyncLifetime
{
    private readonly IsolatedBus _bus = new();
    private readonly FakeTimeProvider _time = new();
    private readonly SemaphoreSlim _changed = new(0);
    private readonly FakeTrayWatcher _watcher;
    private readonly LinuxTrayPresence _tray;

    public TrayPresenceTests()
    {
        (_watcher, _tray) = (new(_bus.Address), new(_bus.Address, _time));
        _tray.Changed += (_, _) => _changed.Release();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _watcher.StartAsync();

    public ValueTask DisposeAsync()
    {
        _tray.Dispose();
        _watcher.Dispose();
        _bus.Dispose();
        return default;
    }

    [Fact(DisplayName = "BACK-22 BACK-26 a tray is available from the first answer of the desktop, and not before it")]
    public async Task Finds()
    {
        Assert.False(_tray.IsAvailable);

        await _tray.StartAsync();

        Assert.True(_tray.IsAvailable);
    }

    [Theory(DisplayName = "BACK-23 BACK-26 a tray that loses its service, or what draws the icons, is gone until both are back")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Follows(bool losesService)
    {
        await _tray.StartAsync();

        await SetAsync(false);
        await UntilAsync(false);
        await SetAsync(true);
        await UntilAsync(true);

        async Task SetAsync(bool isThere)
        {
            if (!losesService)
            {
                _watcher.SetHost(isThere);
            }
            else if (isThere)
            {
                await _watcher.AppearAsync();
            }
            else
            {
                await _watcher.DisappearAsync();
            }
        }
    }

    [Fact(DisplayName = "BACK-22 a desktop without a tray has none, and one that starts later is found")]
    public async Task StartsLater()
    {
        await _watcher.DisappearAsync();
        await _tray.StartAsync();
        Assert.False(_tray.IsAvailable);

        await _watcher.AppearAsync();
        await UntilAsync(true);
    }

    [Fact(DisplayName = "BACK-22 a tray that does not answer counts as missing after 5 s")]
    public async Task GivesUp()
    {
        _watcher.IsSilent = true;
        var starting = _tray.StartAsync();

        // What waits for the clock starts at some moment after the call.
        while (!starting.IsCompleted)
        {
            _time.Advance(TimeSpan.FromSeconds(5));
            await Task.WhenAny(starting, Task.Delay(10, Token));
        }

        await starting;
        Assert.False(_tray.IsAvailable);
    }

    [Fact(DisplayName = "BACK-22 BACK-23 a computer without a session bus has no tray, and one whose bus ends loses it")]
    public async Task NoBus()
    {
        using var none = new LinuxTrayPresence(null, _time);
        await none.StartAsync();
        Assert.False(none.IsAvailable);

        await _tray.StartAsync();
        _bus.Dispose();
        await UntilAsync(false);
        using var late = new LinuxTrayPresence(_bus.Address, _time);
        await late.StartAsync();
        Assert.False(late.IsAvailable);
    }

    [Fact(DisplayName = "BACK-26 on Windows and macOS there is always a tray")]
    public async Task AlwaysThere()
    {
        ITrayPresence tray = new AlwaysPresentTray();
        await tray.StartAsync();

        Assert.True(tray.IsAvailable);
    }

    private async Task UntilAsync(bool isAvailable)
    {
        while (_tray.IsAvailable != isAvailable)
        {
            Assert.True(await _changed.WaitAsync(TimeSpan.FromSeconds(10), Token), "The tray never changed.");
        }
    }
}
