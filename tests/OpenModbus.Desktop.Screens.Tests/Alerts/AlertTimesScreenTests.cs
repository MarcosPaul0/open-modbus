using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace OpenModbus.Desktop.Screens.Tests.Alerts;

public sealed class AlertTimesScreenTests
{
    private const byte Coils = 1;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "ALERT-05 ALERT-33 both times start at 0, one that is no whole number from 0 to 86400 is marked, and what is accepted is stored")]
    public async Task ChecksTimes()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Pump on", variable: 0);
        Assert.Equal(("0", "0"), (run.Find<TextBox>("AlertEditInCondition").Text, run.Find<TextBox>("AlertEditBetween").Text));

        run.Type("AlertEditInCondition", "86401");
        run.Type("AlertEditBetween", "1.5");
        await run.SaveAlertAsync();
        Assert.Equal(("From 0 to 86400", "From 0 to 86400"), (run.ErrorOf("AlertEditInCondition"), run.ErrorOf("AlertEditBetween")));
        Assert.Empty(run.Stored[0].Alerts);

        run.Type("AlertEditInCondition", "86400");
        run.Type("AlertEditBetween", "60");
        await run.SaveAlertAsync();
        var timing = Assert.Single(run.Stored[0].Alerts).Timing;
        Assert.Equal((86400, 60), (timing.SecondsInCondition, timing.SecondsBetween));

        run.PickAlert("Edit", "Pump on");
        Assert.Equal(("86400", "60"), (run.Find<TextBox>("AlertEditInCondition").Text, run.Find<TextBox>("AlertEditBetween").Text));
    }

    [AvaloniaFact(DisplayName = "ALERT-32 an event within the time between notifications is marked as not notified")]
    public async Task MarksEvent()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Pump on", variable: 0);
        run.Type("AlertEditBetween", "3600");
        await run.SaveAlertAsync();

        await SetAsync(true);
        await run.UntilAsync(() => run.Events.Count == 1);
        Assert.Empty(run.TextsOf("EventDelivery"));
        await SetAsync(false);
        await SetAsync(true);
        await run.UntilAsync(() => run.Events.Count == 2);

        Assert.Equal(["Not notified"], run.TextsOf("EventDelivery"));

        async Task SetAsync(bool isOn)
        {
            run.Server.Set(Coils, 1, (ushort)(isOn ? 1 : 0));
            await run.Time.NextCycleAsync(Token);
            await run.Time.NextCycleAsync(Token);
        }
    }

    private static async Task<ScreenRun> OpenAsync()
    {
        var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowAlerts();
        return run;
    }
}
