using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Tests.Reading;

public sealed class RegisterScreenTests
{
    [AvaloniaFact(DisplayName = "TCP-09 a read of registers shows one row per register with both addresses and every form of the value")]
    public async Task ShowsRegisters()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Choose("Base", 1);
        run.Type("Address", "1");
        run.Type("Quantity", "3");

        await run.ReadAsync();

        Assert.Equal(["1", "2", "3"], run.TextsOf("RowAddress"));
        Assert.Equal(["0", "1", "2"], run.TextsOf("RowSentAddress"));
        Assert.Equal(["4660", "65531", "2"], run.TextsOf("RowUnsigned"));
        Assert.Equal(["4660", "-5", "2"], run.TextsOf("RowSigned"));
        Assert.Equal(["0x1234", "0xFFFB", "0x0002"], run.TextsOf("RowHexadecimal"));
        Assert.Equal("000100100011010011111111111110110000000000000010", string.Concat(run.TextsOf("Bit")));
    }

    [AvaloniaFact(DisplayName = "TCP-37 every bit stands under its number, and an active bit differs by fill, weight and digit")]
    public async Task IdentifiesBits()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Type("Address", "1");
        run.Type("Quantity", "1");

        await run.ReadAsync();

        var cells = Named(run, "Bit");
        var numbers = Named(run, "BitNumber");
        Assert.Equal(Enumerable.Range(0, 16).Select(index => $"{15 - index}"), numbers.Select(number => number.Text));
        Assert.Equal(numbers.Select(number => Center(run, number)), cells.Select(cell => Center(run, cell)));
        Assert.Equal(numbers.Select(number => $"Bit {number.Text}"), cells.Select(cell => AutomationProperties.GetName(cell.Parent as Border ?? throw new InvalidOperationException())));

        var active = cells[0];
        var inactive = cells[13];
        Assert.Equal(("1", "0"), (active.Text, inactive.Text));
        Assert.Equal((FontWeight.Bold, FontWeight.Normal), (active.FontWeight, inactive.FontWeight));
        Assert.NotEqual(((Border)inactive.Parent!).Background, ((Border)active.Parent!).Background);
    }

    [AvaloniaFact(DisplayName = "TCP-11 changing the base keeps the typed number and shows the address that will be sent")]
    public async Task ChangesBase()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Type("Address", "100");
        Assert.Equal("Sent: 100", SentAddress(run));

        run.Choose("Base", 1);

        Assert.Equal("100", run.Find<TextBox>("Address").Text);
        Assert.Equal("Sent: 99", SentAddress(run));

        run.Type("Address", "50");
        Assert.Equal("Sent: 49", SentAddress(run));

        await run.ReadAsync();
        Assert.Equal(49, Assert.Single(run.Server.Requests).Address);
    }

    [AvaloniaFact(DisplayName = "TCP-10 a read of coils in base 1 shows the address in that base and the address sent")]
    public async Task ShowsBitsInBaseOne()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Choose(ModbusArea.Coils);
        run.Choose("Base", 1);
        run.Type("Address", "6");
        run.Type("Quantity", "2");

        await run.ReadAsync();
        run.Choose("Base", 0);

        // The rows keep the base of their read.
        Assert.Equal(["6", "7"], run.TextsOf("RowAddress"));
        Assert.Equal(["5", "6"], run.TextsOf("RowSentAddress"));
        Assert.Equal(["0", "1"], run.TextsOf("RowValue"));
    }

    private static string? SentAddress(ScreenRun run) => Assert.Single(run.TextsOf("PART_Hint"));

    private static List<TextBlock> Named(ScreenRun run, string name) =>
        [.. run.Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Name == name)];

    private static double Center(ScreenRun run, TextBlock text)
    {
        var parent = (Control)text.Parent!;
        return parent.TranslatePoint(new Point(parent.Bounds.Width / 2, 0), run.Window)!.Value.X;
    }
}
