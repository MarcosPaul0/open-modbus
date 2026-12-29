using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class PendingChangesScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "PROF-11 PROF-13 selecting another profile with pending changes asks, and Cancel keeps the form, the selection and the connection")]
    public async Task CancelKeepsEverything()
    {
        using var run = await OpenChangedAsync();
        await run.ReadAsync();
        var form = run.Form;

        run.ChooseProfile("Boiler");
        Assert.Equal(["Save the changes?"], run.TextsOf("PART_Title"));
        Assert.Contains("The changes to \"Pump\" were not saved.", run.TextsOf("PART_Text"));
        Assert.Equal(form, run.Form);
        await run.AnswerAsync("AnswerCancel");

        Assert.False(run.IsAsking);
        Assert.Equal("Pump", run.SelectedProfile);
        Assert.Contains("Pump", run.TextsIn("Profile"));
        Assert.Equal(form, run.Form);
        Assert.Equal(10, run.Rows.Count);
        Assert.Equal("Connected", run.Find<Badge>("ConnectionState").Text);
    }

    [AvaloniaFact(DisplayName = "PROF-13 Discard shows the other profile and stores nothing of the changes")]
    public async Task DiscardContinues()
    {
        using var run = await OpenChangedAsync();

        run.ChooseProfile("Boiler");
        await run.AnswerAsync("AnswerDiscard");
        Assert.Equal("Boiler", run.SelectedProfile);
        Assert.Equal("Boiler", run.Form[0]);

        run.ChooseProfile("Pump");
        Assert.False(run.IsAsking);
        Assert.Equal("2", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-12 Save stores the changes and then shows the other profile")]
    public async Task SaveContinues()
    {
        using var run = await OpenChangedAsync();

        run.ChooseProfile("Boiler");
        await run.AnswerAsync("AnswerConfirm");
        Assert.Equal("Boiler", run.SelectedProfile);

        run.ChooseProfile("Pump");
        Assert.Equal("99", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-12 Save with a wrong field stays on the form with the changes and shows the reason")]
    public async Task SaveWithWrongFieldStays()
    {
        using var run = await OpenChangedAsync();
        run.Type("Port", "0");
        var form = run.Form;

        run.ChooseProfile("Boiler");
        await run.AnswerAsync("AnswerConfirm");

        Assert.Equal("Pump", run.SelectedProfile);
        Assert.Equal(form, run.Form);
        Assert.Equal("From 1 to 65535", run.ErrorOf("Port"));
    }

    [AvaloniaFact(DisplayName = "PROF-11 New profile asks about a new profile that was not saved, and Discard empties the form")]
    public async Task NewProfileAsks()
    {
        using var run = new ScreenRun();
        run.Type("Host", "plc.local");

        run.Click("NewProfile");
        Assert.Contains("The new profile was not saved.", run.TextsOf("PART_Text"));
        await run.AnswerAsync("AnswerDiscard");

        Assert.Equal(["", "", "502", "1", "1000"], run.Form);
    }

    [AvaloniaFact(DisplayName = "PROF-11 without pending changes nothing is asked, also after a value is typed back")]
    public async Task AsksOnlyWhenNeeded()
    {
        using var run = await OpenChangedAsync();
        run.Type("Unit", "2");

        run.ChooseProfile("Boiler");

        Assert.False(run.IsAsking);
        Assert.Equal("Boiler", run.SelectedProfile);
    }

    [AvaloniaFact(DisplayName = "PROF-13 the question starts on Cancel, and the Escape key cancels it")]
    public async Task EscapeCancels()
    {
        using var run = await OpenChangedAsync();
        run.Click("NewProfile");
        Assert.True(run.IsAsking);
        Assert.True(run.Find<Control>("AnswerCancel").IsFocused);

        run.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await run.ViewModel.Profiles.WhenIdleAsync();

        Assert.False(run.IsAsking);
        Assert.Equal("99", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-14 closing the window with pending changes asks, and Cancel keeps it open")]
    public async Task ClosingAsks()
    {
        using var run = await OpenChangedAsync();

        run.Window.Close();
        Assert.True(run.IsAsking);
        await run.AnswerAsync("AnswerCancel");

        Assert.True(run.Window.IsVisible);
        Assert.Equal("99", run.Form[3]);
        run.Window.Close();
        Assert.True(run.IsAsking);
    }

    [AvaloniaTheory(DisplayName = "PROF-14 the window closes after Discard without the changes, and after Save with them")]
    [InlineData("AnswerDiscard", "2")]
    [InlineData("AnswerConfirm", "99")]
    public async Task ClosesAfterAnswer(string answer, string unit)
    {
        using var folder = new TemporaryFolder();
        using var run = await OpenChangedAsync(folder);

        run.Window.Close();
        await run.AnswerAsync(answer);

        Assert.False(run.Window.IsVisible);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(unit, again.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-14 the window stays open when Save finds a wrong field")]
    public async Task StaysOpenWhenNotSaved()
    {
        using var run = await OpenChangedAsync();
        run.Type("ProfileName", "Boiler");

        run.Window.Close();
        await run.AnswerAsync("AnswerConfirm");

        Assert.True(run.Window.IsVisible);
        Assert.Equal("Another profile has this name", run.ErrorOf("ProfileName"));
    }

    [AvaloniaFact(DisplayName = "PROF-14 closing without pending changes asks nothing")]
    public async Task ClosesAtOnce()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");

        run.Window.Close();

        Assert.False(run.Window.IsVisible);
    }

    /// <summary>Boiler and Pump are stored, Pump is selected, and its Unit ID was changed from 2 to 99.</summary>
    private static async Task<ScreenRun> OpenChangedAsync(TemporaryFolder? folder = null)
    {
        var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Boiler", "Pump");
        run.Type("Unit", "99");
        Token.ThrowIfCancellationRequested();
        return run;
    }
}
