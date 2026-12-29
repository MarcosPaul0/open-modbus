using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class StateColorScreenTests
{
    [AvaloniaFact(DisplayName = "a success is shown in the success color, and a later failure in the error color")]
    public async Task ColorsTheMessage()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        await run.TestAsync();
        Assert.Equal(Token(run, "SuccessBrush"), ColorOf(run.Find<TextBlock>("Message").Foreground));

        run.Server.StaySilent();
        await run.ClickAndTimeOutAsync("Read", 1000);

        Assert.Equal(Token(run, "ErrorBrush"), ColorOf(run.Find<TextBlock>("Message").Foreground));
    }

    [AvaloniaFact(DisplayName = "a refused field has the error border until it is corrected")]
    public void MarksTheRefusedField()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Port", "0");
        run.Click("Read");
        Assert.Equal(Token(run, "ErrorBrush"), BorderOf(run, "Port"));
        Assert.Equal(Token(run, "InputBorderBrush"), BorderOf(run, "Host"));

        run.Type("Port", "502");
        run.Find<TextBox>("Unit").Focus();

        Assert.Equal(Token(run, "InputBorderBrush"), BorderOf(run, "Port"));
    }

    private static Color BorderOf(ScreenRun run, string field)
    {
        Dispatcher.UIThread.RunJobs();
        return ColorOf(run.Find<TextBox>(field).GetVisualDescendants().OfType<Border>().Single(border => border.Name == "PART_BorderElement").BorderBrush);
    }

    private static Color Token(ScreenRun run, string name) =>
        run.Window.TryFindResource(name, run.Window.ActualThemeVariant, out var brush) ? ColorOf(brush as IBrush) : throw new InvalidOperationException(name);

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
}
