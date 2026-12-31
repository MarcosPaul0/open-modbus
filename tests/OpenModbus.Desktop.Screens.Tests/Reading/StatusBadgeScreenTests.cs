using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Reading;

public sealed class StatusBadgeScreenTests
{
    [AvaloniaFact(DisplayName = "LIVE-12 LIVE-13 LIVE-14 each state has its own text, icon and color in both screens, only Reconnecting moves, and the header stays where it is")]
    public async Task ShowsEachState()
    {
        using var run = new ScreenRun(systemLanguage: "pt-BR");
        await run.ConnectAsync();
        var connected = Look(run);
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());
        await run.ReadAsync();
        var reconnecting = Look(run);
        run.ShowVariables();
        Assert.Equal(reconnecting, Look(run));
        run.Server.Dispose();
        for (var attempt = 1; attempt <= 20; attempt++)
        {
            await run.ReconnectAsync();
        }

        var disconnected = Look(run);

        Assert.Equal(("Conectada", "Reconectando", "Desconectada"), (connected.Text, reconnecting.Text, disconnected.Text));
        Assert.Equal((false, true, false), (connected.IsMoving, reconnecting.IsMoving, disconnected.IsMoving));
        Assert.Equal(3, new[] { connected.Icon, reconnecting.Icon, disconnected.Icon }.Distinct().Count());
        Assert.Equal(3, new[] { connected.Color, reconnecting.Color, disconnected.Color }.Distinct().Count());
        Assert.Equal(connected.Place, reconnecting.Place);
        Assert.Equal(connected.Place, disconnected.Place);
        Assert.All(run.Find<Badge>("ConnectionState").Transitions!, change => Assert.InRange(((Avalonia.Animation.TransitionBase)change).Duration, TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(150)));
    }

    [AvaloniaFact(DisplayName = "LIVE-12 the text of each state can be read in the light and in the dark theme")]
    public void HasContrast()
    {
        using var run = new ScreenRun();
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            foreach (var tone in Enum.GetValues<BadgeTone>())
            {
                var (text, surface) = tone switch
                {
                    BadgeTone.Neutral => ("BodyBrush", "SurfaceStrongBrush"),
                    BadgeTone.Alert => ("ErrorBrush", "ErrorSurfaceBrush"),
                    _ => ($"{tone}Brush", $"{tone}SurfaceBrush"),
                };
                Assert.InRange(Contrast(Token(run, text, theme), Token(run, surface, theme)), 4.5, 21);
            }
        }
    }

    [AvaloniaFact(DisplayName = "LIVE-15 a first connection that does not open is not tried again")]
    public async Task DoesNotInsistOnTheFirst()
    {
        using var run = new ScreenRun();
        await run.StoreAsync(["Boiler"]);
        run.ViewModel.Refresh();
        run.Connector.Opening = Task.CompletedTask;
        await run.ConnectStoredAsync();
        var message = run.TextsOf("Message");
        Assert.Contains("\"Boiler\" was not connected", Assert.Single(message));

        run.Time.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(message, run.TextsOf("Message"));
        Assert.Equal(["Boiler"], run.Connections);
        Assert.False(run.ShowsVariables);
    }

    private static (string? Text, Color Color, Geometry? Icon, bool IsMoving, Rect Place) Look(ScreenRun run)
    {
        Dispatcher.UIThread.RunJobs();
        var badge = run.Find<Badge>("ConnectionState");
        var icon = badge.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single();
        var place = new Rect(badge.TranslatePoint(default, run.Window)!.Value, badge.Bounds.Size);

        // The text must fit in the place that never changes.
        Assert.True(badge.DesiredSize.Width <= badge.MinWidth, $"{badge.Text} needs {badge.DesiredSize.Width}.");
        return (badge.Text, Token(run, $"{badge.Tone}Brush", run.Window.ActualThemeVariant), icon.Data, IsMoving(icon), place);
    }

    /// <summary>Draws the window until the icon turned, or long enough to know that it does not.</summary>
    private static bool IsMoving(Visual icon)
    {
        var start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromMilliseconds(300))
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            if (icon.RenderTransform is { Value.IsIdentity: false })
            {
                return true;
            }
        }

        return false;
    }

    private static Color Token(ScreenRun run, string name, ThemeVariant theme) =>
        run.Window.TryFindResource(name, theme, out var brush) ? ((ISolidColorBrush)brush!).Color : throw new InvalidOperationException(name);

    private static double Contrast(Color one, Color other)
    {
        var (a, b) = (Luminance(one), Luminance(other));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color) => 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);

    private static double Linear(byte part) => part / 255d is var value && value <= 0.04045 ? value / 12.92 : Math.Pow((part / 255d + 0.055) / 1.055, 2.4);
}
