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
        _sender = new(_service, new RecordingLog(), new ObservedTime());
        _ = new AlertNotifier(Alerts, _sender, new(alert => new(alert.Alert!, alert.Connection, IsAlert: true), count => new($"{count} others", "", IsAlert: true)), Time);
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

    [Fact(DisplayName = "BACK-06 above 3 events in a second the first 3 go alone and the others in one, at the end of the second counted from the first")]
    public async Task SumsUpOthers()
    {
        Add("1");
        Time.Advance(TimeSpan.FromMilliseconds(600));
        Add("2", "3", "4", "5", "6");
        Assert.Equal(["1", "2", "3"], await TitlesAsync(3));

        Time.Advance(TimeSpan.FromMilliseconds(399));
        await AssertNothingElseAsync();
        Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(["3 others"], await TitlesAsync(1));
        Assert.Equal(6, Alerts.Events.Count);
    }

    [Fact(DisplayName = "BACK-06 the count starts again with the next event after the second")]
    public async Task CountsAgain()
    {
        Add("1", "2", "3", "4", "5");
        Time.Advance(TimeSpan.FromSeconds(1));
        Add("6", "7", "8", "9", "10");
        Time.Advance(TimeSpan.FromSeconds(1));
        Time.Advance(TimeSpan.FromSeconds(5));
        Add("11");

        Assert.Equal(["1", "2", "3", "2 others", "6", "7", "8", "2 others", "11"], await TitlesAsync(9));
        await AssertNothingElseAsync();
    }

    [Fact(DisplayName = "BACK-06 three events in each second all go alone, and nothing sums them up")]
    public async Task SendsThreeAlone()
    {
        Add("1", "2", "3");
        Time.Advance(TimeSpan.FromSeconds(1));
        Add("4", "5", "6");
        Time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(["1", "2", "3", "4", "5", "6"], await TitlesAsync(6));
        await AssertNothingElseAsync();
    }

    [Fact(DisplayName = "BACK-06 when a single one is left it is told as it is, at the end of the second")]
    public async Task TellsSingleOther()
    {
        Add("1", "2", "3", "4");
        Assert.Equal(["1", "2", "3"], await TitlesAsync(3));
        await AssertNothingElseAsync();

        Time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(["4"], await TitlesAsync(1));
    }

    [Fact(DisplayName = "BACK-04 BACK-06 what is silenced or too soon is not in the count")]
    public async Task CountsOnlyNotified()
    {
        Add("1", "2", "3");
        Alerts.Add(Event("Quiet", Delivery.Silenced));
        Alerts.Add(Event("Quiet", Delivery.TooSoon));
        Time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(["1", "2", "3"], await TitlesAsync(3));
        await AssertNothingElseAsync();
    }

    private void Add(params string[] names) => Array.ForEach(names, name => Alerts.Add(Event(name, Delivery.Notified)));

    private async Task<List<string>> TitlesAsync(int count)
    {
        List<string> titles = [];
        while (titles.Count < count)
        {
            titles.Add((await _service.NextAsync()).Notification.Title);
        }

        return titles;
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
