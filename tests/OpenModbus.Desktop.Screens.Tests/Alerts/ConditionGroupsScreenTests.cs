using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;

namespace OpenModbus.Desktop.Screens.Tests.Alerts;

public sealed class ConditionGroupsScreenTests
{
    private const int Any = 1;
    private const int Pump = 0;
    private const int Temperature = 1;
    private const int Valve = 2;

    [AvaloniaFact(DisplayName = "ALERT-02 ALERT-04 (a coil AND a number) OR another coil is stored with its groups, and the form shows them again")]
    public async Task CombinesGroups()
    {
        using var run = await OpenAsync();
        (run.Window.Width, run.Window.Height) = (800, 600);
        run.OpenNewAlert("Boiler at risk", Pump);
        Assert.Equal((0, 0), (run.All<ComboBox>("GroupJoining").Count, run.All<ComboBox>("GroupsJoining").Count));
        Assert.Empty(run.All<Control>("RemoveCondition"));

        run.Pick("AddCondition");
        Assert.True(run.All<ComboBox>("ConditionVariable")[1].IsFocused);
        Assert.Equal((1, 0), (run.All<ComboBox>("GroupJoining").Count, run.All<ComboBox>("GroupsJoining").Count));
        Choose(run, "ConditionVariable", Temperature, 1);
        run.Type("ConditionLow", "80");
        run.Pick("AddGroup");
        Assert.Equal((1, 1), (run.All<ComboBox>("GroupJoining").Count, run.All<ComboBox>("GroupsJoining").Count));
        var added = run.All<ComboBox>("ConditionVariable")[2];
        var scroll = run.Find<ScrollViewer>("AlertEditScroll");
        Assert.True(added.IsFocused);
        Assert.InRange(added.TranslatePoint(default, scroll)!.Value.Y, 0, scroll.Bounds.Height - added.Bounds.Height);
        Choose(run, "ConditionVariable", Valve, 2);
        Choose(run, "GroupsJoining", Any);
        await run.SaveAlertAsync();

        Assert.Equal(["(Pump: changes to true AND Temperature: greater than 80 °C) OR Valve: changes to true"], run.AlertTexts("AlertConditions"));
        var stored = Assert.Single(run.Stored[0].Alerts);
        Assert.Equal((Joining.Any, Joining.All, 2, 1), (stored.Joined, stored.Groups[0].Joined, stored.Groups[0].Conditions.Count, stored.Groups[1].Conditions.Count));

        run.PickAlert("Edit", "Boiler at risk");
        Assert.Equal([Pump, Temperature, Valve], run.All<ComboBox>("ConditionVariable").Select(selector => selector.SelectedIndex));
        Assert.Equal((0, Any), (run.All<ComboBox>("GroupJoining")[0].SelectedIndex, run.All<ComboBox>("GroupsJoining")[0].SelectedIndex));
        run.Pick("CancelAlert");
        Assert.False(run.IsAsking);
    }

    [AvaloniaFact(DisplayName = "ALERT-04 a removed condition takes its empty group with it, and the operators go when nothing is left to join")]
    public async Task RemovesConditions()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Alert", Pump);
        run.Pick("AddCondition");
        Choose(run, "ConditionVariable", Valve, 1);
        Choose(run, "GroupJoining", Any);
        run.Pick("AddGroup");
        Assert.Equal(2, run.All<Card>("ConditionGroup").Count);

        run.Click(run.All<Control>("RemoveCondition")[2]);
        Assert.Single(run.All<Card>("ConditionGroup"));
        Assert.Empty(run.All<ComboBox>("GroupsJoining"));
        run.Click(run.All<Control>("RemoveCondition")[0]);
        Assert.Empty(run.All<ComboBox>("GroupJoining"));
        Assert.Empty(run.All<Control>("RemoveCondition"));

        await run.SaveAlertAsync();
        Assert.Equal(["Valve: changes to true"], run.AlertTexts("AlertConditions"));
    }

    [AvaloniaFact(DisplayName = "ALERT-15 any change is not offered with several conditions, and with it no other condition can be added")]
    public async Task KeepsChangeAlone()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Alert", Pump, comparison: 2);

        Assert.True(run.IsShown("AnyChangeHint"));
        Assert.False(run.Find<Control>("AddCondition").IsEffectivelyEnabled);
        Assert.False(run.Find<Control>("AddGroup").IsEffectivelyEnabled);

        Choose(run, "ConditionComparison", 1);
        Assert.False(run.IsShown("AnyChangeHint"));
        run.Pick("AddCondition");
        Choose(run, "ConditionVariable", Temperature, 1);
        Assert.All(run.All<ComboBox>("ConditionComparison"), selector => Assert.DoesNotContain("Any change", selector.Items.Cast<LocalizedOption>().Select(option => option.Name)));

        run.Click(run.All<Control>("RemoveCondition")[1]);
        Choose(run, "ConditionComparison", 2);
        await run.SaveAlertAsync();
        Assert.Equal(["Pump: any change"], run.AlertTexts("AlertConditions"));
    }

    [AvaloniaFact(DisplayName = "ALERT-05 every wrong field is marked at once with its reason, and nothing is stored")]
    public async Task MarksEveryField()
    {
        using var run = await OpenAsync();
        run.Pick("NewAlert");
        run.Pick("AddCondition");
        Choose(run, "ConditionVariable", Temperature, 1);
        await run.SaveAlertAsync();

        Assert.Equal("From 1 to 60 characters", run.ErrorOf("AlertEditName"));
        Assert.Equal(["Choose a variable", null], run.All<ComboBox>("ConditionVariable").Select(selector => (selector.DataContext as Screens.Alerts.ConditionForm)!.VariableError));
        Assert.Equal("A number up to 1E+27, with up to 10 decimals", run.ErrorOf("ConditionLow"));
        Assert.Empty(run.Stored[0].Alerts);

        Choose(run, "ConditionVariable", Valve);
        Assert.DoesNotContain("Choose a variable", run.TextsIn("Modal"));
    }

    [AvaloniaTheory(DisplayName = "ALERT-05 a name that is blank, too long or of another alert is refused, and its own is not")]
    [InlineData("  ", "From 1 to 60 characters")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901", "From 1 to 60 characters")]
    [InlineData(" ALERT ", "Another alert of this connection has this name")]
    public async Task RefusesName(string name, string reason)
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Alert", Pump);
        await run.SaveAlertAsync();

        run.OpenNewAlert(name, Pump);
        await run.SaveAlertAsync();
        Assert.Equal(reason, run.ErrorOf("AlertEditName"));
        Assert.Single(run.Stored[0].Alerts);
        run.Pick("CancelAlert");
        await run.AnswerAsync("AnswerConfirm");

        run.PickAlert("Edit", "Alert");
        run.Type("AlertEditName", "ALERT");
        await run.SaveAlertAsync();
        Assert.Equal(["ALERT"], run.AlertTexts("AlertName"));
    }

    [AvaloniaFact(DisplayName = "ALERT-02 an alert takes up to 20 conditions, over all of its groups")]
    public async Task LimitsConditions()
    {
        using var run = await OpenAsync();
        run.Pick("NewAlert");
        var form = ((Screens.Alerts.AlertEditorViewModel)run.Alerts.Editor!).Form;
        for (var count = 1; count < 19; count++)
        {
            form.AddConditionCommand.Execute(form.Groups[0]);
        }

        form.AddGroupCommand.Execute(null);

        Assert.All(run.All<Control>("AddCondition").Append(run.Find<Control>("AddGroup")), button => Assert.False(button.IsEffectivelyEnabled));
        form.RemoveConditionCommand.Execute(form.Groups[0].Conditions[0]);
        Dispatcher.UIThread.RunJobs();
        Assert.True(run.Find<Control>("AddGroup").IsEffectivelyEnabled);
    }

    private static void Choose(ScreenRun run, string selector, int index, int place = 0)
    {
        run.Choose(selector, index, place);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>A connection with a coil, a number and another coil, on the screen of the alerts.</summary>
    private static async Task<ScreenRun> OpenAsync()
    {
        var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        await run.StoreNumberAsync("Temperature", 7, "°C");
        await run.StoreCoilAsync("Valve", 3);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowAlerts();
        return run;
    }
}
