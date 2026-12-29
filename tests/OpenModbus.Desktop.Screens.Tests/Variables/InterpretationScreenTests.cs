using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Localization;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class InterpretationScreenTests
{
    private const string Float32 = "Floating point, 32 bits";
    private const string AsciiText = "ASCII text";
    private const string SingleBit = "Single bit";

    [AvaloniaFact(DisplayName = "VAR-22 registers offer the integers, the floats, a text and a bit, and bits offer no interpretation")]
    public async Task OffersInterpretations()
    {
        using var run = await OpenAsync();
        run.Pick("NewVariable");

        Assert.Equal(
            [
                "Unsigned integer, 16 bits", "Signed integer, 16 bits", "Unsigned integer, 32 bits", "Signed integer, 32 bits",
                "Unsigned integer, 64 bits", "Signed integer, 64 bits", Float32, "Floating point, 64 bits", AsciiText, SingleBit,
            ],
            run.Find<ComboBox>("VariableEditInterpretation").Items.Cast<LocalizedOption>().Select(option => option.Name));

        foreach (var area in new[] { 0, 1 })
        {
            run.Choose("VariableEditArea", area);
            Assert.Equal([], Shown(run));
            Assert.True(run.Find<Control>("VariableStateHint").IsEffectivelyVisible);
        }

        run.Choose("VariableEditArea", 3);
        Assert.Equal(["VariableEditInterpretation"], Shown(run));
    }

    [AvaloniaTheory(DisplayName = "VAR-23 VAR-24 VAR-26 only a number of several registers offers the orders, a text its registers and the swap, and a bit its position")]
    [InlineData("Signed integer, 16 bits", "VariableEditInterpretation")]
    [InlineData("Signed integer, 32 bits", "VariableEditInterpretation", "VariableEditOrders")]
    [InlineData("Unsigned integer, 64 bits", "VariableEditInterpretation", "VariableEditOrders")]
    [InlineData(Float32, "VariableEditInterpretation", "VariableEditOrders")]
    [InlineData("Floating point, 64 bits", "VariableEditInterpretation", "VariableEditOrders")]
    [InlineData(AsciiText, "VariableEditInterpretation", "VariableEditRegisters", "VariableEditSwapsBytes")]
    [InlineData(SingleBit, "VariableEditInterpretation", "VariableEditBit")]
    public async Task ShowsFieldsOfInterpretation(string interpretation, params string[] fields)
    {
        using var run = await OpenAsync();
        run.Pick("NewVariable");

        run.ChooseInterpretation(interpretation);

        Assert.Equal(fields, Shown(run));
        if (fields.Contains("VariableEditOrders"))
        {
            Assert.Equal(["ABCD", "CDAB", "BADC", "DCBA"], run.Orders.Select(order => order.Name));
            Assert.Equal("ABCD", run.SelectedOrder);
        }
    }

    [AvaloniaTheory(DisplayName = "VAR-25 VAR-29 the float 123.456 is shown in the order of the device, read in one request")]
    [InlineData("ABCD", 300)]
    [InlineData("CDAB", 302)]
    [InlineData("BADC", 304)]
    [InlineData("DCBA", 306)]
    public async Task ShowsFloat(string order, int address)
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("Pressure", $"{address}");
        run.ChooseInterpretation(Float32);
        run.ChooseOrder(order);
        await run.SaveVariableAsync();

        await run.UntilValueAsync("Pressure", "123.456");
        Assert.Equal($"float32 · {order}", run.TextOf("Pressure", "VariableInterpretation"));
        var request = Assert.Single(run.Server.Requests);
        Assert.Equal((address, 2), (request.Address, request.Quantity));

        run.PickVariable("Edit", "Pressure");
        Assert.Equal(order, run.SelectedOrder);
        Assert.Equal(Float32, run.InterpretationShown);
    }

    [AvaloniaFact(DisplayName = "VAR-26 VAR-27 VAR-29 a text is read in one request and shown, with its bytes swapped when the user says so")]
    public async Task ShowsText()
    {
        using var run = await OpenAsync();
        run.Server.Set(3, 310, 0x4F42, 0x4C49, 0x5245, 0x302D, 0x0031);
        run.OpenNewVariable("Tag", "310");
        run.ChooseInterpretation(AsciiText);
        run.Type("VariableEditRegisters", "5");
        run.Click("VariableEditSwapsBytes");
        await run.SaveVariableAsync();

        await run.UntilValueAsync("Tag", "BOILER-01");
        Assert.Equal(5, Assert.Single(run.Server.Requests).Quantity);
        run.PickVariable("Edit", "Tag");
        Assert.Equal("5", run.Find<TextBox>("VariableEditRegisters").Text);
        Assert.True(run.Find<CheckBox>("VariableEditSwapsBytes").IsChecked);
    }

    [AvaloniaTheory(DisplayName = "VAR-35 every digit of the largest integers fits in the smallest window, on one line")]
    [InlineData("Signed integer, 64 bits", 320, "9223372036854775807")]
    [InlineData("Unsigned integer, 64 bits", 324, "18446744073709551615")]
    public async Task ShowsEveryDigit(string interpretation, int address, string expected)
    {
        using var run = await OpenAsync();
        (run.Window.Width, run.Window.Height) = (800, 600);
        run.OpenNewVariable("Total", $"{address}");
        run.ChooseInterpretation(interpretation);
        await run.SaveVariableAsync();

        await run.UntilValueAsync("Total", expected);
        var line = Assert.Single(run.InVariable<TextBlock>("Total", "VariableValue").TextLayout.TextLines);
        Assert.False(line.HasCollapsed);
    }

    [AvaloniaFact(DisplayName = "VAR-22 VAR-39 a coil and a single bit are shown as 0 or 1")]
    public async Task ShowsBits()
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("Pump", "4");
        run.Choose("VariableEditArea", 0);
        await run.SaveVariableAsync();
        await run.UntilValueAsync("Pump", "1");
        run.OpenNewVariable("Alarm", "8");
        run.ChooseInterpretation(SingleBit);
        run.Type("VariableEditBit", "3");
        await run.SaveVariableAsync();
        await run.Time.NextCycleAsync(TestContext.Current.CancellationToken);

        await run.UntilValueAsync("Alarm", "1");
        Assert.Equal("bit 3", run.TextOf("Alarm", "VariableInterpretation"));
        Assert.Null(run.TextOf("Pump", "VariableInterpretation"));
    }

    [AvaloniaTheory(DisplayName = "VAR-28 a wrong bit, number of registers or address shows what is accepted next to it, and nothing is stored or sent")]
    [InlineData(SingleBit, "VariableEditBit", "16", "From 0 to 15")]
    [InlineData(SingleBit, "VariableEditBit", "x", "From 0 to 15")]
    [InlineData(AsciiText, "VariableEditRegisters", "0", "From 1 to 125")]
    [InlineData(AsciiText, "VariableEditRegisters", "126", "From 1 to 125")]
    [InlineData(AsciiText, "VariableEditRegisters", "1.5", "From 1 to 125")]
    [InlineData(Float32, "VariableEditAddress", "65535", "From 0 to 65534")]
    [InlineData("Unsigned integer, 64 bits", "VariableEditAddress", "65533", "From 0 to 65532")]
    [InlineData("Unsigned integer, 16 bits", "VariableEditAddress", "65536", "From 0 to 65535")]
    [InlineData("Unsigned integer, 16 bits", "VariableEditAddress", "", "From 0 to 65535")]
    public async Task RefusesField(string interpretation, string field, string typed, string reason)
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("Level", "7");
        run.ChooseInterpretation(interpretation);
        run.Type(field, typed);

        await run.SaveVariableAsync();

        Assert.True(run.IsEditingVariable);
        Assert.Equal(reason, run.ErrorOf(field));
        Assert.Empty(Assert.Single(run.Stored).Variables);
        Assert.Empty(run.Server.Requests);
    }

    [AvaloniaFact(DisplayName = "VAR-28 a field that the chosen interpretation does not use cannot refuse the variable")]
    public async Task IgnoresHiddenField()
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("Level", "7");
        run.ChooseInterpretation(SingleBit);
        run.Type("VariableEditBit", "99");
        run.ChooseInterpretation("Unsigned integer, 16 bits");

        await run.SaveVariableAsync();

        await run.UntilValueAsync("Level", "7");
    }

    [AvaloniaTheory(DisplayName = "VAR-16 another interpretation, order, bit, number of registers or swap is a change that asks before it is lost")]
    [InlineData("interpretation")]
    [InlineData("order")]
    [InlineData("registers")]
    [InlineData("swap")]
    public async Task AsksAboutChange(string changed)
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("Level", "7");
        run.ChooseInterpretation(changed is "registers" or "swap" ? AsciiText : Float32);
        await run.SaveVariableAsync();
        run.PickVariable("Edit", "Level");
        switch (changed)
        {
            case "interpretation":
                run.ChooseInterpretation(SingleBit);
                break;
            case "order":
                run.ChooseOrder("DCBA");
                break;
            case "registers":
                run.Type("VariableEditRegisters", "2");
                break;
            default:
                run.Click("VariableEditSwapsBytes");
                break;
        }

        run.Click("CancelVariable");

        Assert.True(run.IsAsking);
    }

    private static async Task<ScreenRun> OpenAsync()
    {
        var run = new ScreenRun();
        ProcessValues.Serve(run.Server);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        return run;
    }

    /// <summary>The fields about the interpretation that are on screen.</summary>
    private static IReadOnlyList<string> Shown(ScreenRun run) =>
        [.. new[] { "VariableEditInterpretation", "VariableEditOrders", "VariableEditBit", "VariableEditRegisters", "VariableEditSwapsBytes" }.Where(run.IsShown)];
}
