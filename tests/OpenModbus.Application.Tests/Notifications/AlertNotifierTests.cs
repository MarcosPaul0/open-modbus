using OpenModbus.Application.Alerts;
using OpenModbus.Application.Notifications;
using OpenModbus.Application.Tests.Alerts;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Notifications;

public sealed class AlertNotifierTests : AlertTestBase
{
    private readonly ScriptedNotificationService _service = new() { Accepts = true };
    private readonly NotificationSender _sender;
    private readonly Variable _pump = Coil("Pump");

    public AlertNotifierTests()
    {
        // With a clock of its own, because the observation is awaited by what waits for the other one.
        _sender = new(_service, new ObservedTime());
        _ = new AlertNotifier(Alerts, _sender, new(alert => new(alert.Alert!, alert.Connection, IsAlert: true)));
    }

    [Fact(DisplayName = "BACK-01 a coil that goes true, stays true, goes false and goes true again sends exactly two notifications")]
    public async Task SendsOncePerTrigger()
    {
        Open(Of(Grouping.Default, _pump) with { Alerts = [Alert("Pump on", ToTrue(_pump))] });

        await GiveAsync(_pump, true);
        Assert.Equal(new("Pump on", "Boiler", IsAlert: true), (await _service.NextAsync()).Notification);
        await GiveNextAsync(_pump, true);
        await GiveNextAsync(_pump, false);
        await GiveNextAsync(_pump, true);
        await _service.NextAsync();

        await AssertNothingElseAsync();
    }

    [Theory(DisplayName = "BACK-04 an event that is silenced or too soon sends nothing, then or later")]
    [InlineData(Delivery.Silenced)]
    [InlineData(Delivery.TooSoon)]
    public async Task SkipsWhatIsNotNotified(Delivery delivery)
    {
        Alerts.Add(Event("Quiet", delivery));
        Time.Advance(TimeSpan.FromHours(25));

        await AssertNothingElseAsync();
        Assert.Single(Alerts.Events);
    }

    [Fact(DisplayName = "BACK-09 BACK-10 while the service never answers every cycle is read, each event is asked for at once and stays in the list as it is")]
    public async Task HangingServiceHoldsNothing()
    {
        _service.Accepts = false;
        Open(Of(Grouping.Default, _pump) with { Alerts = [Alert("Pump on", ToTrue(_pump))] });

        await GiveAsync(_pump, false);

        // The clock moves only between the cycles, so what is asked in one took no time at all.
        for (var cycle = 0; cycle < 4; cycle++)
        {
            await GiveNextAsync(_pump, true);
            Assert.Equal("Pump on", (await _service.NextAsync()).Notification.Title);
            await GiveNextAsync(_pump, false);
        }

        Assert.Equal(4, Alerts.Events.Count);
        Assert.All(Alerts.Events, alert => Assert.Equal(Delivery.Notified, alert.Delivery));
    }

    [Fact(DisplayName = "BACK-09 a text that cannot be made does not stop the reading nor the next notification")]
    public async Task BrokenTextHoldsNothing()
    {
        Assert.Equal(NotificationFailure.Refused, await _sender.SendAsync(() => throw new InvalidOperationException()));

        await AssertNothingElseAsync();
    }

    private static AlertEvent Event(string name, Delivery delivery) =>
        new(DateTimeOffset.UnixEpoch, name, "Boiler", delivery, new AlertCause.Conditions(Joining.All, []));

    /// <summary>They are sent in the order asked, so the next one is this.</summary>
    private async Task AssertNothingElseAsync()
    {
        _ = _sender.SendAsync(() => new("Last", "", IsAlert: false));
        Assert.Equal("Last", (await _service.NextAsync()).Notification.Title);
    }
}
