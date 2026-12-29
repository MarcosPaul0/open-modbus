using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class DuplicateAndRemoveScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaTheory(DisplayName = "PROF-15 Duplicate stores and selects a copy named in the language in use, with the same settings")]
    [InlineData("en-US", "Boiler (copy)", "Boiler (copy) (2)")]
    [InlineData("pt-BR", "Boiler (cópia)", "Boiler (cópia) (2)")]
    public async Task Duplicates(string language, string first, string second)
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(language, folder);
        await run.CreateProfilesAsync("Pump", "Boiler");
        var settings = run.Form.Skip(1).ToList();

        run.Pick("Duplicate");
        await run.WritesAsync();
        Assert.Equal(first, run.SelectedProfile);
        Assert.Equal([first, .. settings], run.Form);

        run.ChooseProfile("Boiler");
        run.Pick("Duplicate");
        await run.WritesAsync();
        Assert.Equal(["Boiler", first, second, "Pump"], run.Profiles);

        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler", first, second, "Pump"], again.Profiles);
        Assert.Equal(second, again.SelectedProfile);
    }

    [AvaloniaTheory(DisplayName = "PROF-11 Duplicate asks about pending changes, and copies what the answer leaves stored")]
    [InlineData("AnswerConfirm", "99", "99")]
    [InlineData("AnswerDiscard", "1", "1")]
    public async Task DuplicateAsks(string answer, string original, string copy)
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        run.Type("Unit", "99");

        run.Pick("Duplicate");
        Assert.Equal(["Save the changes?"], run.TextsOf("PART_Title"));
        Assert.Equal(["Boiler"], run.Profiles);
        await run.AnswerAsync(answer);

        Assert.Equal("Boiler (copy)", run.SelectedProfile);
        Assert.Equal(copy, run.Form[3]);
        run.ChooseProfile("Boiler");
        Assert.Equal(original, run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-13 cancelling the question of Duplicate copies nothing and keeps what was typed")]
    public async Task DuplicateCancelled()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        run.Type("Unit", "99");

        run.Pick("Duplicate");
        await run.AnswerAsync("AnswerCancel");

        Assert.Equal(["Boiler"], run.Profiles);
        Assert.Equal("99", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-16 Remove asks with the name of the profile, and Cancel changes nothing")]
    public async Task RemoveAsks()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler", "Pump");
        await run.ReadAsync();

        run.Pick("Remove");
        Assert.Equal(["Remove \"Pump\"?"], run.TextsOf("PART_Title"));
        await run.AnswerAsync("AnswerCancel");

        Assert.Equal(["Boiler", "Pump"], run.Profiles);
        Assert.Equal("Pump", run.SelectedProfile);
        Assert.Equal(10, run.Rows.Count);
        Assert.Equal("Connected", run.Find<Badge>("ConnectionState").Text);
    }

    [AvaloniaTheory(DisplayName = "PROF-17 a confirmed removal selects the next profile, or the previous one after the last, and it does not return")]
    [InlineData("Boiler", "Mill")]
    [InlineData("Mill", "Pump")]
    [InlineData("Pump", "Mill")]
    public async Task Removes(string removed, string next)
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Boiler", "Mill", "Pump");
        run.ChooseProfile(removed);
        await run.ReadAsync();

        run.Pick("Remove");
        await run.AnswerAsync("AnswerConfirm");

        string[] remaining = [.. new[] { "Boiler", "Mill", "Pump" }.Where(name => name != removed)];
        Assert.Equal(remaining, run.Profiles);
        Assert.Equal(next, run.SelectedProfile);
        Assert.Equal(next, run.Form[0]);
        Assert.Empty(run.Rows);
        Assert.Equal("Disconnected", run.Find<Badge>("ConnectionState").Text);
        await run.Server.WaitForDeparturesAsync(1, Token);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(remaining, again.Profiles);
        Assert.Equal(next, again.SelectedProfile);
    }

    [AvaloniaFact(DisplayName = "PROF-17 removing the only profile leaves a new one on the form")]
    public async Task RemovesLast()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Boiler");

        run.Pick("Remove");
        await run.AnswerAsync("AnswerConfirm");

        Assert.Empty(run.Profiles);
        Assert.Equal(["", "", "502", "1", "1000"], run.Form);
        using var again = new ScreenRun(folder: folder);
        Assert.Empty(again.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-18 Duplicate and Remove are disabled for a new profile and enabled once it is stored")]
    public async Task NeedStoredProfile()
    {
        using var run = new ScreenRun();
        Assert.DoesNotContain("Duplicate", run.EnabledActions());
        Assert.DoesNotContain("Remove", run.EnabledActions());

        await run.CreateProfilesAsync("Boiler");
        Assert.Contains("Duplicate", run.EnabledActions());
        Assert.Contains("Remove", run.EnabledActions());

        run.Click("NewProfile");
        Assert.DoesNotContain("Duplicate", run.EnabledActions());
        Assert.DoesNotContain("Remove", run.EnabledActions());
    }

    [AvaloniaFact(DisplayName = "PROF-10 duplicating and removing are disabled while a read runs")]
    public async Task WaitForRead()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        var reply = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => reply.Task;
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);

        Assert.Empty(run.EnabledActions());

        reply.SetResult(new SimulatedReply.Normal());
        await run.ViewModel.ReadCommand.ExecutionTask!;
        Assert.Contains("Duplicate", run.EnabledActions());
    }
}
