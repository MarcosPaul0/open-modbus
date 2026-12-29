using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class SeveralProfilesScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "PROF-03 saving with wrong fields shows the reason next to each one and stores nothing")]
    public async Task RefusesWrongFields()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        run.Type("ProfileName", "  ");
        run.Type("Port", "0");

        await run.SaveAsync();

        Assert.Equal("From 1 to 60 characters", run.ErrorOf("ProfileName"));
        Assert.Equal("Enter a name or an IP address", run.ErrorOf("Host"));
        Assert.Equal("From 1 to 65535", run.ErrorOf("Port"));
        Assert.Empty(run.Profiles);
        Assert.Empty(run.TextsOf("Message"));
        using var again = new ScreenRun(folder: folder);
        Assert.Empty(again.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-04 a name in use, ignoring case and spaces, is refused next to the name and nothing is stored")]
    public async Task RefusesRepeatedName()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Estação");
        run.Click("NewProfile");
        run.Describe(" ESTAÇÃO ");

        await run.SaveAsync();

        Assert.Equal("Another profile has this name", run.ErrorOf("ProfileName"));
        Assert.Equal(["Estação"], run.Profiles);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Estação"], again.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-05 a test and a read use what is typed, need no name and store nothing")]
    public async Task UsesTypedValues()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Unit", "9");

        await run.TestAsync();
        await run.ReadAsync();

        Assert.Equal([9, 9], run.Server.Requests.Select(request => (int)request.Unit));
        Assert.Null(run.ErrorOf("ProfileName"));
        Assert.Empty(run.Profiles);

        run.Type("ProfileName", "Boiler");
        await run.SaveAsync();
        run.Type("Unit", "10");
        await run.ReadAsync();
        Assert.Equal(10, run.Server.Requests[^1].Unit);
    }

    [AvaloniaFact(DisplayName = "PROF-06 New profile shows an empty name and the initial values, and the list does not change")]
    public async Task StartsNewProfile()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");

        run.Click("NewProfile");

        Assert.Equal(["", "", "502", "1", "1000"], run.Form);
        Assert.Null(run.SelectedProfile);
        Assert.Equal("New profile", run.Find<ComboBox>("Profile").PlaceholderText);
        Assert.Equal(["Boiler"], run.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-08 PROF-09 selecting another profile closes the connection, shows its values and removes what was read, without contacting a server")]
    public async Task ChangesProfile()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler", "Pump");
        await run.ReadAsync();
        Assert.Equal(10, run.Rows.Count);

        run.ChooseProfile("Boiler");

        await run.Server.WaitForDeparturesAsync(1, Token);
        Assert.Equal("Disconnected", run.Find<Badge>("ConnectionState").Text);
        Assert.Equal(["Boiler", SimulatedServer.Host, $"{run.Server.Port}", "1", "1000"], run.Form);
        Assert.Empty(run.Rows);
        Assert.Equal(["Nothing was read yet"], run.TextsOf("NothingRead"));
        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "PROF-08 PROF-09 New profile closes the connection and removes the values and the message of the previous profile")]
    public async Task NewProfileClearsResults()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        await run.ReadAsync();
        await run.TestAsync();
        await run.ReadAsync();
        run.Type("Address", "5000");
        await run.ReadAsync();
        Assert.Single(run.TextsOf("Message"));

        run.Click("NewProfile");

        Assert.Equal("Disconnected", run.Find<Badge>("ConnectionState").Text);
        Assert.Empty(run.TextsOf("Message"));
        Assert.Empty(run.Rows);
    }

    [AvaloniaFact(DisplayName = "PROF-10 selecting, creating and saving are disabled while a read runs, and enabled after it")]
    public async Task WaitsForRead()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler", "Pump");
        string[] actions = ["Profile", "NewProfile", "Save"];
        Assert.All(actions, name => Assert.True(run.Find<Control>(name).IsEffectivelyEnabled, name));
        var reply = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => reply.Task;

        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);

        Assert.All(actions, name => Assert.False(run.Find<Control>(name).IsEffectivelyEnabled, name));
        reply.SetResult(new SimulatedReply.Normal());
        await run.ViewModel.ReadCommand.ExecutionTask!;
        Assert.All(actions, name => Assert.True(run.Find<Control>(name).IsEffectivelyEnabled, name));
    }

    [AvaloniaFact(DisplayName = "PROF-20 the profile selected last, and not the one saved last, returns")]
    public async Task RestoresSelection()
    {
        using var folder = new TemporaryFolder();
        using (var run = new ScreenRun(folder: folder))
        {
            await run.CreateProfilesAsync("Boiler", "Pump");
            run.ChooseProfile("Boiler");
            await run.WritesAsync();
        }

        using var again = new ScreenRun(folder: folder);

        Assert.Equal("Boiler", again.SelectedProfile);
        Assert.Equal("Boiler", again.Form[0]);
    }

    [AvaloniaTheory(DisplayName = "PROF-19 one hundred profiles are listed by name, ignoring case, and each can be reached while Save and Read stay visible")]
    [InlineData(1100, 700)]
    [InlineData(800, 600)]
    public async Task ListsManyProfiles(int width, int height)
    {
        using var run = new ScreenRun();
        (run.Window.Width, run.Window.Height) = (width, height);
        var names = Enumerable.Range(1, 100).Select(number => number % 2 == 0 ? $"plant {number:000}" : $"PLANT {number:000}").ToList();
        await run.StoreAsync(names.AsEnumerable().Reverse());
        Assert.Equal(names, run.Profiles);

        foreach (var name in new[] { names[0], names[99], names[50] })
        {
            run.ChooseProfile(name);
            Assert.Equal(name, run.Form[0]);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.All(["Profile", "Save", "Read"], name =>
        {
            var control = run.Find<Control>(name);
            var place = new Rect(control.TranslatePoint(default, run.Window)!.Value, control.Bounds.Size);
            Assert.True(new Rect(0, 0, width, height).Contains(place), $"{name} at {place}");
        });
    }
}
