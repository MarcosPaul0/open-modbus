using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ConnectionListScreenTests
{
    [AvaloniaFact(DisplayName = "PROF-07 PROF-25 without a configuration the application tells that no connection was saved, with no warning")]
    public void OpensForTheFirstTime()
    {
        using var run = new ScreenRun();

        Assert.Contains("No connection was saved yet", run.TextsIn("Screen"));
        Assert.Empty(run.Connections);
        Assert.Empty(run.TextsOf("Message"));
        Assert.Empty(run.TextsOf("StartupNotice"));
        Assert.True(run.Find<Control>("NewConnection").IsEffectivelyEnabled);
    }

    [AvaloniaFact(DisplayName = "PROF-20 reopening the application lists the stored connections and contacts no server")]
    public async Task Restores()
    {
        using var folder = new TemporaryFolder();
        using var server = SimulatedServer.Start();
        using (var run = new ScreenRun(folder: folder))
        {
            run.OpenNew("Pump");
            run.Type("Port", $"{server.Port}");
            await run.SaveAsync();
            await run.CreateAsync("Boiler");
        }

        using var again = new ScreenRun(folder: folder);

        Assert.Equal(["Boiler", "Pump"], again.Connections);
        Assert.False(again.ShowsReadings);
        Assert.Equal(0, server.AcceptedConnections);
    }

    [AvaloniaTheory(DisplayName = "PROF-19 one hundred connections are listed by name, ignoring case, and each can be reached while New connection stays visible")]
    [InlineData(1100, 700)]
    [InlineData(800, 600)]
    public async Task ListsMany(int width, int height)
    {
        using var folder = new TemporaryFolder();
        var names = Enumerable.Range(1, 100).Select(number => number % 2 == 0 ? $"plant {number:000}" : $"PLANT {number:000}").ToList();
        using (var first = new ScreenRun())
        {
            await first.StoreAsync(names.AsEnumerable().Reverse());
            File.Copy(Path.Combine(first.Folder.Path, "openmodbus.db"), Path.Combine(folder.Path, "openmodbus.db"));
        }

        using var run = new ScreenRun(folder: folder);
        (run.Window.Width, run.Window.Height) = (width, height);
        Assert.Equal(names, run.Connections);

        foreach (var name in new[] { names[0], names[99], names[50] })
        {
            Assert.Equal(name, run.FormOf(name)[0]);
        }

        Dispatcher.UIThread.RunJobs();
        var control = run.Find<Control>("NewConnection");
        var place = new Rect(control.TranslatePoint(default, run.Window)!.Value, control.Bounds.Size);
        Assert.True(new Rect(0, 0, width, height).Contains(place), $"{place}");
    }
}
