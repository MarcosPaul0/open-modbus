using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Tests.Alerts;

public sealed class NumberConditionScreenTests
{
    private const int Pump = 0;
    private const int Temperature = 1;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "ALERT-03 ALERT-17 a condition offers the boolean and numeric variables, and limits with a hysteresis of 0 only for a number")]
    public async Task OffersWhatFits()
    {
        using var run = await OpenAsync();
        run.Pick("NewAlert");

        Assert.Equal(["Pump", "Temperature"], run.Find<ComboBox>("ConditionVariable").Items.Cast<Variable>().Select(variable => variable.Name.Value));

        Pick(run, "ConditionVariable", Pump);
        Assert.Equal(["Changes to true", "Changes to false", "Any change"], Comparisons());
        Assert.False(run.IsShown("ConditionLow"));
        Assert.False(run.IsShown("ConditionHysteresis"));

        Pick(run, "ConditionVariable", Temperature);
        Assert.Equal(["Greater than", "Less than", "Equal to", "Inside the range", "Outside the range", "Any change"], Comparisons());
        Assert.Equal((true, false), (run.IsShown("ConditionLow"), run.IsShown("ConditionHigh")));
        Assert.Equal(("", "0"), (run.Find<TextBox>("ConditionLow").Text, run.Find<TextBox>("ConditionHysteresis").Text));
        Pick(run, "ConditionComparison", 3);
        Assert.True(run.IsShown("ConditionHigh"));

        IEnumerable<string> Comparisons() => run.Find<ComboBox>("ConditionComparison").Items.Cast<LocalizedOption>().Select(option => option.Name);
    }

    [AvaloniaFact(DisplayName = "ALERT-10 ALERT-16 ALERT-60 a number above its limit triggers, and one within the hysteresis does not trigger again")]
    public async Task TriggersOnNumber()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Hot", Temperature);
        run.Type("ConditionLow", "80,5");
        run.Type("ConditionHysteresis", "2");
        await run.SaveAlertAsync();
        Assert.Equal(["Temperature: greater than 80.5 °C, hysteresis 2"], run.AlertTexts("AlertConditions"));

        foreach (var value in new ushort[] { 810, 790, 810, 785, 810, 810 })
        {
            run.Server.Set(3, 7, value);
            await run.Time.NextCycleAsync(Token);
        }

        // The last cycle only proves that the one before it was evaluated.
        await run.UntilAsync(() => run.Events.Count == 2);
        Assert.Equal(["Temperature: greater than 80.5 °C, hysteresis 2 · 81.0 °C · met", "Temperature: greater than 80.5 °C, hysteresis 2 · 81.0 °C · met"], run.TextsOf("EventDetail"));
    }

    [AvaloniaFact(DisplayName = "ALERT-09 the alerts, their states and the events already listed follow a change of language")]
    public async Task FollowsLanguage()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Hot", Temperature);
        run.Type("ConditionLow", "80.5");
        await run.SaveAlertAsync();
        run.PickAlert("Silence/OneHour", "Hot");
        await run.SettleAsync();
        run.Server.Set(3, 7, 810);
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => run.Events.Count == 1);

        run.ChangeLanguage(Language.BrazilianPortuguese);

        Assert.Equal(["Temperature: maior que 80,5 °C · 81,0 °C · atendida"], run.TextsOf("EventDetail"));
        Assert.Equal(["Silenciado"], run.TextsOf("EventDelivery"));
        Assert.Equal(["Temperature: maior que 80,5 °C"], run.AlertTexts("AlertConditions"));
        Assert.Equal(["Ativo"], run.AlertStates);
        Assert.StartsWith("Silenciado até ", Assert.Single(run.AlertTexts("AlertSilence")));
        Assert.Equal(["Comunicação"], run.CommunicationTexts("AlertName"));
        run.ChangeLanguage(Language.English);
        Assert.Equal(["Temperature: greater than 80.5 °C · 81.0 °C · met"], run.TextsOf("EventDetail"));
    }

    [AvaloniaTheory(DisplayName = "ALERT-05 ALERT-17 a wrong limit or hysteresis is refused next to its field, and nothing is stored")]
    [InlineData(0, "", "", "0", "ConditionLow", "A number up to 1E+27, with up to 10 decimals")]
    [InlineData(0, "abc", "", "0", "ConditionLow", "A number up to 1E+27, with up to 10 decimals")]
    [InlineData(0, "1000000000000000000000000001", "", "0", "ConditionLow", "A number up to 1E+27, with up to 10 decimals")]
    [InlineData(3, "1", "x", "0", "ConditionHigh", "A number up to 1E+27, with up to 10 decimals")]
    [InlineData(3, "5", "5", "0", "ConditionHigh", "It must be greater than the lower limit")]
    [InlineData(0, "5", "", "-1", "ConditionHysteresis", "0 or a positive number, with up to 10 decimals")]
    [InlineData(4, "10", "20", "5.1", "ConditionHysteresis", "At most half of the distance between the limits, or the condition would never end")]
    public async Task RefusesNumbers(int comparison, string low, string high, string hysteresis, string field, string reason)
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Hot", Temperature, comparison);
        Dispatcher.UIThread.RunJobs();
        run.Type("ConditionLow", low);
        if (high.Length > 0)
        {
            run.Type("ConditionHigh", high);
        }

        run.Type("ConditionHysteresis", hysteresis);
        await run.SaveAlertAsync();

        Assert.True(run.IsEditingAlert);
        Assert.Equal(reason, run.ErrorOf(field));
        Assert.Empty(run.Stored[0].Alerts);
    }

    [AvaloniaFact(DisplayName = "ALERT-11 Equal tells with how many decimals the variable is compared, and an edited one shows its limits in the language in use")]
    public async Task ShowsStoredNumbers()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Even", Temperature, 2);
        Assert.Contains("Compared with 1 decimal, as it is shown", run.TextsIn("Modal"));
        run.Type("ConditionLow", "80.5");
        await run.SaveAlertAsync();
        run.ChangeLanguage(Language.BrazilianPortuguese);

        run.PickAlert("Edit", "Even");

        Assert.Equal(2, run.Find<ComboBox>("ConditionComparison").SelectedIndex);
        Assert.Equal("80,5", run.Find<TextBox>("ConditionLow").Text);
        Assert.Equal(80.5m, Assert.IsType<Comparison.OfNumber>(run.Stored[0].Alerts[0].Conditions.Single().Comparison).Low);
        run.Pick("CancelAlert");
        Assert.False(run.IsAsking);
    }

    [AvaloniaTheory(DisplayName = "ALERT-08 a variable keeps its kind of value while an alert compares it, and the reason names the alert")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KeepsKindInUse(bool becomesCoil)
    {
        const string Reason = "Compared by \"Hot\". Change or remove the alert first";
        using var run = await OpenAsync();
        run.OpenNewAlert("Hot", Temperature);
        run.Type("ConditionLow", "80");
        await run.SaveAlertAsync();
        var before = run.Stored[0];
        run.ShowVariables();
        run.PickVariable("Edit", "Temperature");

        if (becomesCoil)
        {
            run.Choose("VariableEditArea", (int)ModbusArea.Coils);
            await run.SaveVariableAsync();
            Assert.Equal([Reason], run.TextsOf("VariableEditMessage"));
        }
        else
        {
            run.ChooseInterpretation("ASCII text");
            await run.SaveVariableAsync();
            Assert.Equal(Reason, run.ErrorOf("VariableEditInterpretation"));
        }

        Assert.True(run.IsEditingVariable);
        Assert.Equal(before, run.Stored[0]);
    }

    private static void Pick(ScreenRun run, string selector, int index)
    {
        run.Choose(selector, index);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>A connection with a coil, a number with one decimal and a text, on the screen of the alerts.</summary>
    private static async Task<ScreenRun> OpenAsync()
    {
        var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        await run.StoreNumberAsync("Temperature", 7, "°C", decimals: 1, scale: 0.1m);
        await run.StoreTextAsync("Label", 1, isObserved: false);
        await run.LeaveAsync();
        run.Server.Set(3, 7, 700);
        await run.ConnectStoredAsync();
        await run.UntilValueAsync("Temperature", "70.0");
        run.ShowAlerts();
        return run;
    }
}
