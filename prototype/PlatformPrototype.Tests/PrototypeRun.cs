using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;

[assembly: AssemblyFixture(typeof(OpenModbus.PlatformPrototype.Tests.PrototypeRun))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace OpenModbus.PlatformPrototype.Tests;

/// <summary>The real program in en-US, without a display, on a desktop that the tests control.</summary>
public sealed class PrototypeRun : IAsyncLifetime
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(20);
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IsolatedBus _bus = null!;

    internal static TimeProvider Clock { get; } = new FixedClock();
    internal FakePortal Portal { get; private set; } = null!;
    internal FakeTray Tray { get; private set; } = null!;
    internal string BusAddress => _bus.Address;
    internal App App { get; private set; } = null!;
    internal MainWindow Window { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _bus = new IsolatedBus();
        Environment.SetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS", _bus.Address);
        Portal = new FakePortal(_bus.Address);
        await Portal.StartAsync();
        Tray = new FakeTray(_bus.Address);
        await Tray.StartAsync();

        new Thread(() => Program.CreateAppBuilder(Texts.EnUs, Clock)
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .StartWithClassicDesktopLifetime([], lifetime => lifetime.Startup += (_, _) =>
            {
                App = (App)Application.Current!;
                Window = (MainWindow)lifetime.MainWindow!;
                _started.SetResult();
            }))
        { IsBackground = true }.Start();
        await _started.Task.WaitAsync(_timeout);

        // The library asks for the portal in the background; its first notification needs the answer.
        await On(async () =>
        {
            while (Avalonia.Labs.Notifications.NativeNotificationManager.Current!.CreateNotification(null) is null)
            {
                await Task.Yield();
            }
        }).WaitAsync(_timeout);
        await Until(Window.TrayStatus, () => App.Tray.IsAvailable);
    }

    public ValueTask DisposeAsync()
    {
        _bus.Dispose();
        return default;
    }

    internal static Task On(Func<Task> action) => Dispatcher.UIThread.InvokeAsync(action);

    internal static async Task<T> On<T>(Func<T> read) => await Dispatcher.UIThread.InvokeAsync(read);

    internal static Task Click(Button button) =>
        On(() =>
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return Task.CompletedTask;
        });

    internal async Task<(string Title, string Body)> NextNotification()
    {
        using var limit = new CancellationTokenSource(_timeout);
        return await Portal.Received.Reader.ReadAsync(limit.Token);
    }

    /// <summary>Waits until the interface reaches a state, without polling.</summary>
    internal static async Task Until(AvaloniaObject target, Func<bool> reached)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (reached())
            {
                done.TrySetResult();
            }
        }

        await On(() =>
        {
            target.PropertyChanged += Check;
            if (reached())
            {
                done.TrySetResult();
            }

            return Task.CompletedTask;
        });
        await done.Task.WaitAsync(_timeout);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(-3), "test", "test");
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 28, 17, 32, 10, TimeSpan.Zero);
    }
}
