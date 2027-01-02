using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class TestReadingScreenTests
{
    private const string Float32 = "Floating point, 32 bits";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "VAR-51 Test reading reads the typed address once, needs no name, stores nothing and shows the value as the list would")]
    public async Task ShowsResult()
    {
        using var run = await OpenAsync("190");
        run.Type("VariableEditScale", "0.1");
        run.Type("VariableEditUnit", "°C");
        run.Type("VariableEditDecimals", "2");

        await run.TestVariableAsync();

        Assert.Equal(["19.00 °C"], run.TextsOf("VariableTestResult"));
        Assert.Null(run.ErrorOf("VariableEditName"));
        Assert.True(run.IsEditingVariable);
        Assert.Empty(Assert.Single(run.Stored).Variables);
        var request = Assert.Single(run.Server.Requests);
        Assert.Equal((3, 190, 1), (request.Function, request.Address, request.Quantity));
    }

    [AvaloniaFact(DisplayName = "VAR-52 VAR-53 the test of a float with its words reversed shows the four orders, and clicking 123.456 selects CDAB")]
    public async Task PicksOrder()
    {
        using var run = await OpenAsync("302");
        run.ChooseInterpretation(Float32);
        Assert.Equal(["As received", "Words reversed", "Bytes swapped", "Words and bytes"], run.Orders.Select(order => order.Detail));

        await run.TestVariableAsync();

        var results = run.Orders.Select(order => order.Detail).ToList();
        Assert.Equal("123.456", results[1]);
        Assert.Equal(4, results.Distinct().Count());
        Assert.Equal("ABCD", run.SelectedOrder);
        Assert.Equal([results[0]], run.TextsOf("VariableTestResult"));

        run.ChooseOrder(run.Orders.Single(order => order.Detail == "123.456").Name);
        Assert.Equal("CDAB", run.SelectedOrder);
        Assert.Equal(["123.456"], run.TextsOf("VariableTestResult"));
        Assert.Single(run.Server.Requests);

        run.Type("VariableEditName", "Pressure");
        await run.SaveVariableAsync();
        Assert.Equal("float32 · CDAB", run.TextOf("Pressure", "VariableInterpretation"));
        await run.UntilValueAsync("Pressure", "123.456");
    }

    [AvaloniaTheory(DisplayName = "VAR-35 VAR-52 every digit of the largest integers fits in its order")]
    [InlineData("Signed integer, 64 bits", 320, "9223372036854775807")]
    [InlineData("Unsigned integer, 64 bits", 324, "18446744073709551615")]
    public async Task ShowsEveryDigit(string interpretation, int address, string expected)
    {
        using var run = await OpenAsync($"{address}");
        run.ChooseInterpretation(interpretation);

        await run.TestVariableAsync();

        var shown = run.Window.GetVisualDescendants().OfType<TextBlock>().First(text => text.Name == "OrderDetail");
        Assert.Equal(expected, shown.Text);
        Assert.False(Assert.Single(shown.TextLayout.TextLines).HasCollapsed);
    }

    [AvaloniaFact(DisplayName = "VAR-52 a value of one register has no order to show")]
    public async Task ShowsNoOrder()
    {
        using var run = await OpenAsync("7");

        await run.TestVariableAsync();

        Assert.False(run.IsShown("VariableEditOrders"));
        Assert.Equal(["7"], run.TextsOf("VariableTestResult"));
    }

    [AvaloniaFact(DisplayName = "VAR-54 the scale, the offset, the unit, the decimals, the order and the swap change the result without another request")]
    public async Task RecalculatesNumber()
    {
        using var run = await OpenAsync("300");
        run.ChooseInterpretation(Float32);
        await run.TestVariableAsync();

        run.Type("VariableEditScale", "10");
        Assert.Equal(["1234.56"], run.TextsOf("VariableTestResult"));
        run.Type("VariableEditOffset", "-0.06");
        Assert.Equal(["1234.5"], run.TextsOf("VariableTestResult"));
        run.Type("VariableEditDecimals", "3");
        Assert.Equal(["1234.500"], run.TextsOf("VariableTestResult"));
        run.Type("VariableEditUnit", "kPa");
        Assert.Equal(["1234.500 kPa"], run.TextsOf("VariableTestResult"));
        Assert.Equal("1234.500", run.Orders[0].Detail);

        // While a field is wrong there is no result, and it returns with the correction.
        run.Type("VariableEditScale", "x");
        Assert.Empty(run.TextsOf("VariableTestResult"));
        Assert.Null(run.ErrorOf("VariableEditScale"));
        run.Type("VariableEditScale", "10");
        Assert.Equal(["1234.500 kPa"], run.TextsOf("VariableTestResult"));
        Assert.Single(run.Server.Requests);
    }

    [AvaloniaFact(DisplayName = "VAR-54 another bit and the swap of the bytes of a text change the result without another request")]
    public async Task RecalculatesBitAndText()
    {
        using var run = await OpenAsync("8");
        run.ChooseInterpretation("Single bit");
        await run.TestVariableAsync();
        Assert.Equal(["0"], run.TextsOf("VariableTestResult"));
        run.Type("VariableEditBit", "3");
        Assert.Equal(["1"], run.TextsOf("VariableTestResult"));
        Assert.Single(run.Server.Requests);

        run.ChooseInterpretation("ASCII text");
        run.Type("VariableEditAddress", "310");
        run.Type("VariableEditRegisters", "5");
        await run.TestVariableAsync();
        Assert.Equal(["BOILER-01"], run.TextsOf("VariableTestResult"));
        run.Click("VariableEditSwapsBytes");
        Assert.Equal(["OBLIRE0-"], run.TextsOf("VariableTestResult"));
        Assert.Equal(2, run.Server.Requests.Count);
    }

    [AvaloniaTheory(DisplayName = "VAR-55 another area, base, address, interpretation or number of registers removes the result, which does not return")]
    [InlineData("area")]
    [InlineData("base")]
    [InlineData("address")]
    [InlineData("interpretation")]
    [InlineData("registers")]
    public async Task ForgetsResult(string changed)
    {
        using var run = await OpenAsync("20");
        run.ChooseInterpretation(changed == "registers" ? "ASCII text" : Float32);
        await run.TestVariableAsync();
        Assert.True(run.IsShown("VariableTestResult"));

        switch (changed)
        {
            case "area":
                run.Choose("VariableEditArea", 3);
                break;
            case "base":
                run.Choose("VariableEditBase", 1);
                break;
            case "address":
                run.Type("VariableEditAddress", "21");
                run.Type("VariableEditAddress", "20");
                break;
            case "interpretation":
                run.ChooseInterpretation("Signed integer, 32 bits");
                break;
            default:
                run.Type("VariableEditRegisters", "2");
                break;
        }

        Assert.Empty(run.TextsOf("VariableTestResult"));
        Assert.All(run.Orders, order => Assert.Null(order.Result));
    }

    [AvaloniaFact(DisplayName = "VAR-56 an exception in a test is shown in the modal, which keeps the typed values and the connection")]
    public async Task ShowsException()
    {
        using var run = await OpenAsync("9000");
        run.Type("VariableEditName", "Level");

        await run.TestVariableAsync();

        Assert.Equal(["Exception 02: Illegal data address"], run.TextsOf("VariableEditMessage"));
        Assert.Equal(["Level", "", "9000"], run.VariableForm);
        Assert.True(run.Find<Control>("TestVariable").IsEffectivelyEnabled);
        run.Type("VariableEditAddress", "9");
        await run.TestVariableAsync();
        Assert.Empty(run.TextsOf("VariableEditMessage"));
        Assert.Equal(["9"], run.TextsOf("VariableTestResult"));
    }

    [AvaloniaFact(DisplayName = "VAR-28 VAR-36 a test with wrong fields marks them all and sends no request")]
    public async Task RefusesTest()
    {
        using var run = await OpenAsync("65536");
        run.Type("VariableEditScale", "0");

        await run.TestVariableAsync();

        Assert.Equal("From 0 to 65535", run.ErrorOf("VariableEditAddress"));
        Assert.NotNull(run.ErrorOf("VariableEditScale"));
        Assert.Empty(run.Server.Requests);
    }

    [AvaloniaTheory(DisplayName = "VAR-57 VAR-58 ALERT-46 ALERT-48 a running test disables the fields and Save, stopping it keeps the connection and what was typed, and a drop tells that nothing can be tested")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StopsTest(bool withEscape)
    {
        using var run = await OpenAsync("7");
        run.ChooseInterpretation(Float32);
        var reply = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => reply.Task;

        run.Click("TestVariable");
        await run.Server.WaitForRequestsAsync(1, Token);
        Assert.All(["VariableEditName", "VariableEditAddress", "VariableEditOrders", "SaveVariable", "TestVariable"], name => Assert.False(run.Find<Control>(name).IsEffectivelyEnabled, name));
        Assert.True(run.Find<Control>("StopVariableTest").IsFocused);

        if (withEscape)
        {
            run.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        else
        {
            run.Click("StopVariableTest");
        }

        await run.Variables.Editor!.TestCommand.ExecutionTask!;
        Assert.Equal(["Cancelled"], run.TextsOf("VariableEditMessage"));
        Assert.Equal(withEscape, run.IsAsking);
        if (withEscape)
        {
            await run.AnswerAsync("AnswerCancel");
        }

        Assert.False(run.IsShown("CannotTest"));
        Assert.True(run.Find<Control>("TestVariable").IsEffectivelyEnabled);
        reply.SetResult(new SimulatedReply.Close());
        await run.UntilAsync(() => run.IsShown("CannotTest"));

        Assert.Equal(["", "", "7"], run.VariableForm);
        Assert.Equal(["No connection to test with"], run.TextsOf("CannotTest"));
        Assert.False(run.Find<Control>("TestVariable").IsEffectivelyEnabled);

        // The order can still be chosen by its name, and the variable stored.
        run.ChooseOrder("BADC");
        run.Type("VariableEditName", "Level");
        await run.SaveVariableAsync();
        Assert.Equal("float32 · BADC", run.TextOf("Level", "VariableInterpretation"));
    }

    [AvaloniaFact(DisplayName = "VAR-42 VAR-57 a test that still waits for its turn is stopped without touching the connection")]
    public async Task StopsWaitingTest()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        run.Server.StaySilent();
        await run.CreateVariableAsync("Level", "7");
        await run.Server.WaitForRequestsAsync(1, Token);
        run.Pick("NewVariable");

        run.Click("TestVariable");
        run.Click("StopVariableTest");
        await run.Variables.Editor!.TestCommand.ExecutionTask!;

        Assert.Equal(["Cancelled"], run.TextsOf("VariableEditMessage"));
        Assert.False(run.IsShown("CannotTest"));
        Assert.True(run.Find<Control>("TestVariable").IsEffectivelyEnabled);
        Assert.Single(run.Server.Requests);
    }

    [AvaloniaFact(DisplayName = "VAR-56 a test that waits for its turn while the connection drops shows the reason in the modal")]
    public async Task TellsWhyWaitingTestFailed()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "1000");
        run.ShowVariables();
        run.Server.StaySilent();
        await run.CreateVariableAsync("Level", "7");
        await run.Server.WaitForRequestsAsync(1, Token);
        run.Pick("NewVariable");
        run.Type("VariableEditAddress", "9");

        run.Click("TestVariable");
        run.Time.Advance(TimeSpan.FromMilliseconds(1000));
        await run.Variables.Editor!.TestCommand.ExecutionTask!;
        await run.UntilAsync(() => run.IsShown("CannotTest"));

        Assert.Equal(["The device did not answer within 1000 ms"], run.TextsOf("VariableEditMessage"));
        Assert.Equal(["", "", "9"], run.VariableForm);
        Assert.Single(run.Server.Requests);
    }

    private static async Task<ScreenRun> OpenAsync(string address)
    {
        var run = new ScreenRun();
        ProcessValues.Serve(run.Server);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        run.Pick("NewVariable");
        run.Type("VariableEditAddress", address);
        return run;
    }
}
