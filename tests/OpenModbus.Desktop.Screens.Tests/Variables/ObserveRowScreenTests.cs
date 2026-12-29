using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class ObserveRowScreenTests
{
    [AvaloniaTheory(DisplayName = "VAR-17 Observe opens the modal with the area, the base and the address of the row, and the other initial values")]
    [InlineData(ModbusArea.Coils, 0, "20", "21")]
    [InlineData(ModbusArea.DiscreteInputs, 1, "20", "21")]
    [InlineData(ModbusArea.HoldingRegisters, 0, "20", "21")]
    [InlineData(ModbusArea.InputRegisters, 1, "1", "2")]
    public async Task OpensWithRow(ModbusArea area, int addressBase, string first, string expected)
    {
        using var run = await ReadAsync(area, addressBase, first);

        // What is typed after the read does not change its rows.
        run.Choose(ModbusArea.HoldingRegisters);
        run.Choose("Base", 0);
        run.Type("Address", "99");
        run.ClickObserve(1);

        Assert.Equal(["", "", expected], run.VariableForm);
        Assert.Equal(((int)area, addressBase), (run.Find<ComboBox>("VariableEditArea").SelectedIndex, run.Find<ComboBox>("VariableEditBase").SelectedIndex));
        Assert.True(run.Find<CheckBox>("VariableEditObserved").IsChecked);
        run.Click("CancelVariable");
        Assert.False(run.IsAsking);
        Assert.False(run.IsEditingVariable);
        Assert.Empty(run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "VAR-18 a variable saved from a row is told on the one-off reading, which keeps its rows, and is in the list")]
    public async Task ReturnsToReading()
    {
        using var run = await ReadAsync(ModbusArea.HoldingRegisters, 0, "20");
        run.ClickObserve(1);
        run.Type("VariableEditName", "Level");

        await run.SaveVariableAsync();

        Assert.True(run.ShowsReadings);
        Assert.Equal(["Variable saved"], run.TextsOf("Message"));
        Assert.Equal([20, 21, 22], run.Rows.Select(row => row.Address));
        run.ShowVariables();
        await run.UntilValueAsync("Level", "21");
        Assert.Empty(run.TextsOf("VariablesMessage"));
    }

    [AvaloniaTheory(DisplayName = "VAR-17 every column of the registers, the bits and Observe included, fits in the window")]
    [InlineData("en-US", 1100, 700)]
    [InlineData("en-US", 800, 600)]
    [InlineData("pt-BR", 800, 600)]
    public async Task Fits(string language, int width, int height)
    {
        using var run = await ReadAsync(ModbusArea.HoldingRegisters, 0, "0", language);
        (run.Window.Width, run.Window.Height) = (width, height);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var observe = Assert.IsAssignableFrom<Control>(run.ObserveButtons[0]);
        var place = new Rect(observe.TranslatePoint(default, run.Window)!.Value, observe.Bounds.Size);
        var bit = run.LastBit;
        Assert.True(new Rect(0, 0, width, height).Contains(place), $"{place}");
        Assert.True(place.Width >= 24 && place.Height >= 24, $"{place}");
        Assert.True(bit.TranslatePoint(new(bit.Bounds.Width, 0), run.Window)!.Value.X <= place.Left);
    }

    [AvaloniaTheory(DisplayName = "VAR-17 no header of the results is broken in the middle of a word")]
    [InlineData("en-US", ModbusArea.HoldingRegisters)]
    [InlineData("pt-BR", ModbusArea.HoldingRegisters)]
    [InlineData("en-US", ModbusArea.Coils)]
    [InlineData("pt-BR", ModbusArea.Coils)]
    public async Task KeepsWordsWhole(string language, ModbusArea area)
    {
        using var run = await ReadAsync(area, 0, "0", language);
        (run.Window.Width, run.Window.Height) = (800, 600);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var headers = run.Window.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.Classes.Contains("columnHeader") && text.IsEffectivelyVisible)
            .ToList();

        Assert.True(headers.Count >= 4);
        Assert.All(headers, header => Assert.All(
            header.TextLayout.TextLines.Skip(1),
            line => Assert.Equal(' ', header.Text![line.FirstTextSourceIndex - 1])));
    }

    private static async Task<ScreenRun> ReadAsync(ModbusArea area, int addressBase, string first, string language = "en-US")
    {
        var run = new ScreenRun(language);
        await run.ConnectAsync(timeout: "60000");
        run.Choose(area);
        run.Choose("Base", addressBase);
        run.Type("Address", first);
        run.Type("Quantity", "3");
        await run.ReadAsync();
        return run;
    }
}
