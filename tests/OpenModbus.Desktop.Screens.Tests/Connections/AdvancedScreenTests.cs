using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class AdvancedScreenTests
{
    private static readonly string[] _fields = ["LargestGap", "MaxRegisters", "MaxBits"];

    [AvaloniaFact(DisplayName = "PLAN-40 PLAN-41 Advanced is closed when the form opens, and has grouping on, a gap of 50, 125 registers and 2000 bits")]
    public void OpensWithDefaults()
    {
        using var run = new ScreenRun();
        run.OpenNew("Boiler");
        Assert.All(["IsGrouped", .. _fields], name => Assert.False(run.IsShown(name), name));

        run.Click("Advanced");

        Assert.All(["IsGrouped", .. _fields], name => Assert.True(run.IsShown(name), name));
        Assert.True(run.Find<CheckBox>("IsGrouped").IsChecked);
        Assert.Equal(["50", "125", "2000"], Typed(run));
        run.Click("Advanced");
        Assert.False(run.IsShown("IsGrouped"));
    }

    [AvaloniaFact(DisplayName = "PLAN-40 PLAN-50 the options that are saved are there when the form opens again, with Advanced closed")]
    public async Task KeepsOptions()
    {
        using var folder = new TemporaryFolder();
        using (var first = new ScreenRun(folder: folder))
        {
            Open(first);
            Fill(first, "0", "10", "16");
            first.Click("IsGrouped");
            await first.SaveAsync();
        }

        using var run = new ScreenRun(folder: folder);
        run.OpenEdit("Boiler");

        Assert.False(run.IsShown("IsGrouped"));
        run.Click("Advanced");
        Assert.False(run.Find<CheckBox>("IsGrouped").IsChecked);
        Assert.Equal(["0", "10", "16"], Typed(run));
    }

    [AvaloniaTheory(DisplayName = "PLAN-42 PLAN-17 wrong options open Advanced, each one shows its accepted values and nothing is stored")]
    [InlineData("en-US", "126", "126", "2001", "From 0 to 125", "From 1 to 125", "From 1 to 2000")]
    [InlineData("pt-BR", "1.5", "0", "0", "De 0 a 125", "De 1 a 125", "De 1 a 2000")]
    [InlineData("en-US", "", "x", "-1", "From 0 to 125", "From 1 to 125", "From 1 to 2000")]
    public async Task RefusesOptions(string language, string gap, string registers, string bits, params string[] errors)
    {
        using var run = new ScreenRun(language);
        Open(run);
        Fill(run, gap, registers, bits);
        run.Click("Advanced");

        await run.SaveAsync();

        Assert.Equal(errors, _fields.Select(run.ErrorOf));
        Assert.Empty(run.Stored);
    }

    [AvaloniaFact(DisplayName = "PLAN-42 in the smallest window every refused option is brought into sight")]
    public async Task ShowsRefusedOption()
    {
        using var run = new ScreenRun();
        (run.Window.Width, run.Window.Height) = (800, 600);
        Open(run);
        run.Type("LargestGap", "999");
        run.Type("MaxRegisters", "0");
        ClickAdvanced(run);
        Assert.False(run.IsShown("MaxRegisters"));

        await run.SaveAsync();

        Assert.True(run.IsShown("MaxRegisters"));
        var scroll = run.Find<ScrollViewer>("EditScroll");
        Assert.All(["LargestGap", "MaxRegisters"], name =>
        {
            var field = run.Find<Control>(name).FindAncestorOfType<Field>()!;
            Assert.InRange(field.TranslatePoint(new(0, 0), scroll)!.Value.Y, 0, scroll.Bounds.Height);
            Assert.InRange(field.TranslatePoint(new(0, field.Bounds.Height), scroll)!.Value.Y, 0, scroll.Bounds.Height);
        });
    }

    [AvaloniaFact(DisplayName = "PLAN-43 without grouping the largest gap is disabled and keeps its number")]
    public void DisablesGap()
    {
        using var run = new ScreenRun();
        Open(run);
        run.Type("LargestGap", "7");

        run.Click("IsGrouped");

        Assert.Equal((false, "7"), (run.Find<TextBox>("LargestGap").IsEffectivelyEnabled, run.Find<TextBox>("LargestGap").Text));
        Assert.All(["MaxRegisters", "MaxBits"], name => Assert.True(run.Find<TextBox>(name).IsEffectivelyEnabled, name));
        run.Click("IsGrouped");
        Assert.Equal((true, "7"), (run.Find<TextBox>("LargestGap").IsEffectivelyEnabled, run.Find<TextBox>("LargestGap").Text));
    }

    [AvaloniaTheory(DisplayName = "PLAN-44 a limit smaller than a variable opens Advanced and tells which one and its size, and nothing is stored")]
    [InlineData("en-US", "The variable \"Label\" has 20 registers")]
    [InlineData("pt-BR", "A variável \"Label\" tem 20 registradores")]
    public async Task RefusesSmallLimit(string language, string reason)
    {
        using var run = new ScreenRun(language);
        Open(run);
        await run.SaveAsync();
        await run.StoreTextAsync("Label", registers: 20, isObserved: false);
        run.OpenEdit("Boiler");
        run.Click("Advanced");
        run.Type("MaxRegisters", "19");
        run.Click("Advanced");

        await run.SaveAsync();

        Assert.Equal(reason, run.ErrorOf("MaxRegisters"));
        Assert.True(run.IsShown("MaxRegisters"));
        Assert.Equal(125, run.Stored[0].Reading.Grouping.MaxRegisters);
        run.Type("MaxRegisters", "20");
        Assert.Null(run.ErrorOf("MaxRegisters"));
        await run.SaveAsync();
        Assert.Equal(20, run.Stored[0].Reading.Grouping.MaxRegisters);
    }

    [AvaloniaFact(DisplayName = "PLAN-44 when another window stored a larger variable the form says that the connection was changed there")]
    public async Task TellsConflict()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        Open(run);
        await run.SaveAsync();
        using (var other = new ScreenRun(folder: folder))
        {
            await other.StoreTextAsync("Label", registers: 20, isObserved: true);
        }

        run.OpenEdit("Boiler");
        run.Click("Advanced");
        run.Type("MaxRegisters", "19");
        await run.SaveAsync();

        Assert.Equal(["Not saved. Another window changed this connection."], run.TextsOf("EditorMessage"));
    }

    [AvaloniaTheory(DisplayName = "PLAN-40 PROF-11 a changed option is not lost without a question, and opening Advanced is no change")]
    [InlineData("IsGrouped", true)]
    [InlineData("MaxBits", true)]
    [InlineData(null, false)]
    public async Task AsksAboutOptions(string? changed, bool asks)
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.OpenEdit("Boiler");
        run.Click("Advanced");
        if (changed == "IsGrouped")
        {
            run.Click(changed);
        }
        else if (changed is not null)
        {
            run.Type(changed, "7");
        }

        run.Click("CancelEdit");

        Assert.Equal(asks, run.IsAsking);
    }

    [AvaloniaFact(DisplayName = "PLAN-04 the limit of a connection is the most that its reads together ask for")]
    public async Task LimitsRequests()
    {
        using var run = new ScreenRun();
        Open(run);
        run.Type("MaxRegisters", "2");
        await run.SaveAsync();
        await run.StoreVariablesAsync(["One"]);
        await run.ConnectStoredAsync();
        run.ShowVariables();
        await run.CreateVariableAsync("Two", "3");

        await run.UntilAsync(() => run.TextsOf("VariablesSummary") is [{ } text] && text.StartsWith("2 variables in 2 requests", StringComparison.Ordinal));
    }

    /// <summary>A new connection with Advanced open.</summary>
    private static void Open(ScreenRun run)
    {
        run.OpenNew("Boiler");
        ClickAdvanced(run);
        Assert.True(run.IsShown("LargestGap"));
    }

    // The smallest window does not show it without scrolling.
    private static void ClickAdvanced(ScreenRun run)
    {
        run.Find<Control>("Advanced").BringIntoView();
        Dispatcher.UIThread.RunJobs();
        run.Click("Advanced");
    }

    private static void Fill(ScreenRun run, params string[] values)
    {
        foreach (var (field, value) in _fields.Zip(values))
        {
            run.Type(field, value);
        }
    }

    private static IEnumerable<string?> Typed(ScreenRun run) => _fields.Select(name => run.Find<TextBox>(name).Text);
}
