using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class DiscardScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaTheory(DisplayName = "PROF-11 Cancel and Escape close the modal at once when nothing was changed, also after a value is typed back")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClosesAtOnce(bool withEscape)
    {
        using var run = await OpenChangedAsync();
        run.Type("Unit", "1");

        Leave(run, withEscape);

        Assert.False(run.IsAsking);
        Assert.False(run.IsEditing);
        Assert.Empty(run.TextsOf("Message"));
    }

    [AvaloniaTheory(DisplayName = "PROF-11 Cancel and Escape ask about typed changes, and Keep editing returns to them")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeepsEditing(bool withEscape)
    {
        using var run = await OpenChangedAsync();
        var form = run.Form;

        Leave(run, withEscape);
        Assert.Equal(["Discard the changes?", "What you typed was not saved."], run.Question);
        Assert.Equal("Keep editing", run.Find<ContentControl>("AnswerCancel").Content);
        Assert.True(run.Find<Control>("AnswerCancel").IsFocused);
        await run.AnswerAsync("AnswerCancel");

        Assert.False(run.IsAsking);
        Assert.True(run.IsEditing);
        Assert.Equal(form, run.Form);
        Assert.True(run.Find<Control>(withEscape ? "Unit" : "CancelEdit").IsFocused);
        Leave(run, withEscape);
        Assert.True(run.IsAsking);
    }

    [AvaloniaFact(DisplayName = "PROF-11 Escape in the question returns to the typed values")]
    public async Task EscapeAnswersQuestion()
    {
        using var run = await OpenChangedAsync();
        Leave(run, withEscape: false);

        Leave(run, withEscape: true);

        Assert.False(run.IsAsking);
        Assert.True(run.IsEditing);
        Assert.Equal("99", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-11 Discard closes the modal and stores nothing")]
    public async Task Discards()
    {
        using var run = await OpenChangedAsync();

        run.Click("CancelEdit");
        await run.AnswerAsync("AnswerConfirm");

        Assert.False(run.IsEditing);
        Assert.Empty(run.TextsOf("Message"));
        Assert.Equal("1", run.FormOf("Boiler")[3]);
    }

    [AvaloniaTheory(DisplayName = "PROF-11 Cancel and Escape during a test stop it first")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StopsTest(bool withEscape)
    {
        using var run = await OpenChangedAsync();
        run.Server.StaySilent();
        run.Click("Test");
        await run.Server.WaitForRequestsAsync(1, Token);

        Leave(run, withEscape);
        await run.Editor.TestCommand.ExecutionTask!;
        await run.Server.WaitForDeparturesAsync(1, Token);
        Assert.True(run.IsAsking);
        await run.AnswerAsync("AnswerConfirm");
        Assert.False(run.IsEditing);
    }

    [AvaloniaFact(DisplayName = "PROF-14 BACK-31 Exit with typed changes asks, and Keep editing keeps it open")]
    public async Task ClosingAsks()
    {
        using var run = await OpenChangedAsync();

        run.Exit();
        Assert.Equal(["Discard the changes?", "What you typed was not saved."], run.Question);
        run.Exit();
        Assert.True(run.Window.IsVisible);
        await run.AnswerAsync("AnswerCancel");

        Assert.True(run.Window.IsVisible);
        Assert.Equal("99", run.Form[3]);
        run.Exit();
        Assert.True(run.IsAsking);
    }

    [AvaloniaFact(DisplayName = "PROF-14 BACK-31 the application ends after Discard, without the changes")]
    public async Task ClosesAfterDiscard()
    {
        using var folder = new TemporaryFolder();
        using var run = await OpenChangedAsync(folder);

        run.Exit();
        await run.AnswerAsync("AnswerConfirm");
        await run.UntilEndedAsync();

        Assert.False(run.Window.IsVisible);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal("1", again.FormOf("Boiler")[3]);
    }

    [AvaloniaTheory(DisplayName = "PROF-14 BACK-31 Exit without typed changes asks nothing, with the modal open or not")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClosesWithoutChanges(bool withModal)
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        if (withModal)
        {
            run.OpenEdit("Boiler");
        }

        run.Exit();
        await run.UntilEndedAsync();

        Assert.False(run.Window.IsVisible);
    }

    [AvaloniaFact(DisplayName = "PROF-14 Exit while Cancel waits for a test to stop asks only once")]
    public async Task AsksOnce()
    {
        using var run = await OpenChangedAsync();
        run.Server.StaySilent();
        run.Click("Test");
        await run.Server.WaitForRequestsAsync(1, Token);
        var test = run.Editor.TestCommand.ExecutionTask!;

        run.Click("CancelEdit");
        run.Exit();
        await test;
        await run.UntilAsync(() => run.IsAsking);
        await run.AnswerAsync("AnswerCancel");

        Assert.False(run.IsAsking);
        Assert.True(run.Window.IsVisible);
        Assert.Equal("99", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "BACK-31 Exit while Cancel is asking about the typed changes asks for the application, and Discard ends it")]
    public async Task ExitTakesOverQuestion()
    {
        using var run = await OpenChangedAsync();
        run.Click("CancelEdit");
        Assert.True(run.IsAsking);

        run.Exit();
        await run.UntilAsync(() => run.IsAsking);
        await run.AnswerAsync("AnswerConfirm");

        await run.UntilEndedAsync();
    }

    private static void Leave(ScreenRun run, bool withEscape)
    {
        if (withEscape)
        {
            run.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        else
        {
            run.Click("CancelEdit");
        }
    }

    /// <summary>Boiler is stored and open in the modal, and its Unit ID was changed from 1 to 99.</summary>
    private static async Task<ScreenRun> OpenChangedAsync(TemporaryFolder? folder = null)
    {
        var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler");
        run.OpenEdit("Boiler");
        run.Type("Unit", "99");
        return run;
    }
}
