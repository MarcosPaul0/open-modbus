using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Domain.Alerts;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Alerts;

public sealed class CommunicationScreenTests
{
    private const string Timeout = "The connection was closed. The device did not answer within 60000 ms.";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "ALERT-40 ALERT-45 every connection has a communication alert, which can be edited and not removed, and is stored")]
    public async Task Edits()
    {
        using var run = await OpenAsync();
        Assert.Equal(["Communication"], run.CommunicationTexts("AlertName"));
        Assert.Equal(["Loss and return"], run.CommunicationTexts("AlertConditions"));
        Assert.Equal(["Edit", "Silence", "Toggle"], run.ActionsOf(run.CommunicationMenu));

        run.PickCommunication("Edit");
        Assert.True(run.Find<Control>("CommunicationNews").IsFocused);
        run.Choose("CommunicationNews", 1);
        run.Type("AlertEditInCondition", "-1");
        await run.SaveAlertAsync();
        Assert.Equal("From 0 to 86400", run.ErrorOf("AlertEditInCondition"));
        run.Type("AlertEditInCondition", "10");
        run.Type("AlertEditBetween", "60");
        await run.SaveAlertAsync();

        Assert.False(run.IsEditingAlert);
        Assert.Equal(["Only the loss"], run.CommunicationTexts("AlertConditions"));
        Assert.Equal(new CommunicationAlert(CommunicationNews.Loss, AlertTiming.Create(10, 60).Value!, IsEnabled: true), run.Stored[0].Communication);

        run.PickCommunication("Edit");
        run.Choose("CommunicationNews", 2);
        run.Pick("CancelAlert");
        Assert.True(run.IsAsking);
        await run.AnswerAsync("AnswerConfirm");
        Assert.Equal(CommunicationNews.Loss, run.Stored[0].Communication.News);
    }

    [AvaloniaFact(DisplayName = "ALERT-41 ALERT-42 ALERT-60 a device that stops answering and comes back adds one loss and one return, with the reason and the time")]
    public async Task ListsLossAndReturn()
    {
        using var run = await OpenAsync();
        run.Server.StaySilent();
        var requests = run.Server.Requests.Count;
        await run.Time.NextCycleAsync(Token);
        await run.Server.WaitForRequestsAsync(requests + 1, Token);
        run.Time.Advance(TimeSpan.FromMinutes(1));
        await run.UntilAsync(() => run.Events.Count == 1);
        Assert.Equal([Timeout, "Without communication for 0 s"], run.TextsOf("EventDetail"));

        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());
        await run.ReconnectAsync();
        await run.UntilAsync(() => run.Events.Count == 2);

        Assert.Equal(["Communication", "Communication"], run.Events);
        Assert.Equal(["The device answers again", "Without communication for 0 s", Timeout], run.TextsOf("EventDetail").Take(3));
    }

    [AvaloniaTheory(DisplayName = "ALERT-60 the time without communication is written in hours, minutes and seconds")]
    [InlineData(0.9, "0 s")]
    [InlineData(59, "59 s")]
    [InlineData(120, "2 min")]
    [InlineData(90061, "25 h 1 min 1 s")]
    public void WritesTime(double seconds, string expected)
    {
        using var run = new ScreenRun();

        Assert.Equal($"Without communication for {expected}", run.Alerts.Texts.GoneFor(TimeSpan.FromSeconds(seconds)));
    }

    private static async Task<ScreenRun> OpenAsync()
    {
        var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        await run.UntilAsync(() => run.ValueOf("Pump") is not null);
        run.ShowAlerts();
        return run;
    }
}
