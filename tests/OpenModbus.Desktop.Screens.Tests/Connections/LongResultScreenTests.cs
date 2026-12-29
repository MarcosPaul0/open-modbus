using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class LongResultScreenTests
{
    [AvaloniaTheory(DisplayName = "TCP-16 the user scrolls through 2,000 rows while the settings and the Read button stay in place")]
    [InlineData(1100, 700)]
    [InlineData(800, 600)]
    public async Task ScrollsOnlyTheRows(int width, int height)
    {
        using var run = new ScreenRun();
        (run.Window.Width, run.Window.Height) = (width, height);
        run.PointToServer();
        run.Choose(ModbusArea.Coils);
        run.Type("Quantity", "2000");
        await run.ReadAsync();
        Assert.Equal(2000, run.Rows.Count);
        Assert.Equal("0", run.TextsOf("RowAddress")[0]);
        string[] fixedControls = ["Host", "Port", "Unit", "Timeout", "Area", "Base", "Address", "Quantity", "Read", "Test", "Disconnect", "Profile", "ProfileName", "Save"];
        var before = fixedControls.Select(name => Place(run, name)).ToList();

        var list = Place(run, "Rows");
        run.Window.MouseWheel(list.Center, new Vector(0, -3));
        Dispatcher.UIThread.RunJobs();
        Assert.NotEqual("0", run.TextsOf("RowAddress")[0]);
        run.Window.MouseWheel(list.Center, new Vector(0, -100_000));

        Assert.Equal("1999", run.TextsOf("RowAddress")[^1]);
        var after = fixedControls.Select(name => Place(run, name)).ToList();
        Assert.Equal(before, after);
        Assert.All(after, place =>
        {
            Assert.True(new Rect(0, 0, width, height).Contains(place), $"{place} is outside the window");
            Assert.True(place.Bottom <= list.Top, $"{place} is behind the rows");
        });
    }

    /// <summary>The place that the layout gives, without the animation that shrinks a clicked button for a moment.</summary>
    private static Rect Place(ScreenRun run, string name)
    {
        Dispatcher.UIThread.RunJobs();
        var control = run.Find<Control>(name);
        var position = control.GetSelfAndVisualAncestors()
            .TakeWhile(visual => visual != run.Window)
            .Aggregate(default(Point), (sum, visual) => sum + visual.Bounds.Position);
        return new Rect(position, control.Bounds.Size);
    }
}
