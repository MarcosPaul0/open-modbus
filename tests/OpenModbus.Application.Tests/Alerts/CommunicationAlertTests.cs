using OpenModbus.Application.Alerts;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Alerts;

public sealed class CommunicationAlertTests : AlertTestBase
{
    private readonly Variable _pump = Coil("Pump");
    private readonly ConnectionProfile _connection;

    public CommunicationAlertTests() => _connection = Of(Grouping.Default, _pump);

    [Fact(DisplayName = "ALERT-41 ALERT-42 ALERT-60 a drop adds one loss and the next answer one return, each with its moment, the reason and the time without communication")]
    public async Task TellsLossAndReturn()
    {
        Open(_connection);
        await GiveAsync(_pump, true);
        await DropAsync();

        var loss = Assert.Single(Alerts.Events);
        Assert.Equal((Time.GetUtcNow(), null, "Boiler", Delivery.Notified), (loss.At, loss.Alert, loss.Connection, loss.Delivery));
        Assert.Equal(new AlertCause.Loss(ConnectionFailure.ResponseTimeout, Settings, TimeSpan.Zero), loss.Cause);

        Time.Advance(12 * Second);
        await Session.ConnectAsync(Settings, Token);
        Assert.Single(Alerts.Events);
        await GiveAsync(_pump, true);
        await GiveNextAsync(_pump, true);

        Assert.Equal(2, Alerts.Events.Count);
        Assert.Equal(loss.At + (12 * Second), Alerts.Events[0].At);
        Assert.Equal(new AlertCause.Return(ConnectionFailure.ResponseTimeout, Settings, 12 * Second), Alerts.Events[0].Cause);
    }

    [Fact(DisplayName = "ALERT-41 with 10 s without communication, the loss triggers by itself when they end, also over failed attempts, and counts from the first drop")]
    public async Task WaitsForTime()
    {
        Open(_connection with { Communication = Lasting(10) });
        await GiveAsync(_pump, true);
        await DropAsync();
        Time.Advance(4 * Second);

        // It opens, and drops again without an answer.
        await Session.ConnectAsync(Settings, Token);
        await FailAsync();
        Time.Advance(TimeSpan.FromSeconds(5.999));
        Assert.Empty(Alerts.Events);
        Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(new AlertCause.Loss(ConnectionFailure.ResponseTimeout, Settings, 10 * Second), Assert.Single(Alerts.Events).Cause);
        Time.Advance(60 * Second);
        Assert.Single(Alerts.Events);
    }

    [Fact(DisplayName = "ALERT-42 a communication that returns before the minimum time adds nothing, also when that time ends")]
    public async Task IgnoresShortLoss()
    {
        Open(_connection with { Communication = Lasting(10) });
        await GiveAsync(_pump, true);
        await DropAsync();
        Time.Advance(4 * Second);
        await Session.ConnectAsync(Settings, Token);
        await GiveAsync(_pump, true);

        for (var second = 0; second < 8; second++)
        {
            await GiveNextAsync(_pump, true);
        }

        Assert.Empty(Alerts.Events);
    }

    [Fact(DisplayName = "ALERT-41 no loss triggers while a connection is open without an answer, and it does at the drop that comes after the time")]
    public async Task WaitsForOpenConnection()
    {
        Open(_connection with { Communication = Lasting(10) });
        await GiveAsync(_pump, true);
        await DropAsync();
        await Session.ConnectAsync(Settings, Token);
        var request = await Device.NextAsync();

        Time.Advance(15 * Second);
        Assert.Empty(Alerts.Events);
        request.Reply(new ReadOutcome.Failed(ConnectionFailure.ClosedByServer));
        await UntilAsync(() => Observer.DroppedBy is not null);

        Assert.Equal(new AlertCause.Loss(ConnectionFailure.ResponseTimeout, Settings, 15 * Second), Assert.Single(Alerts.Events).Cause);
    }

    [Fact(DisplayName = "ALERT-43 returning to the list and disconnecting are no loss, and what the time would still tell is forgotten")]
    public async Task IgnoresLeaving()
    {
        Open(_connection with { Communication = Lasting(10) });
        await GiveAsync(_pump, true);
        await DropAsync();

        Engine.Stop();
        await Observer.StopAsync();
        Session.Disconnect();
        Time.Advance(60 * Second);
        Assert.Empty(Alerts.Events);

        await Session.ConnectAsync(Settings, Token);
        Open(_connection);
        await GiveAsync(_pump, true);
        Engine.Stop();
        await Observer.StopAsync();
        Session.Disconnect();
        Assert.Empty(Alerts.Events);
    }

    [Fact(DisplayName = "ALERT-44 a Modbus exception is no loss, and one after a loss is a return")]
    public async Task CountsExceptionAsAnswer()
    {
        Open(_connection);
        await ReplyAsync((ModbusArea.Coils, 0, 1), new ReadOutcome.DeviceException(2));
        await UntilAsync(() => Observer.ReadingOf(_pump.Id) is VariableReading.Refused);
        Assert.Empty(Alerts.Events);

        await DropAsync();
        await Session.ConnectAsync(Settings, Token);
        await ReplyAsync((ModbusArea.Coils, 0, 1), new ReadOutcome.DeviceException(2));
        await UntilAsync(() => Alerts.Events.Count == 2);

        Assert.IsType<AlertCause.Return>(Alerts.Events[0].Cause);
    }

    [Fact(DisplayName = "ALERT-46 a one-off read that the user cancels triggers no loss")]
    public async Task IgnoresCancelledRead()
    {
        Open(_connection with { Variables = [] });
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var read = Session.ReadAsync(Settings, _pump.Range, stop.Token);
        var request = await Device.NextAsync();

        await stop.CancelAsync();
        await read;
        request.Reply(new ReadOutcome.Values([1]));

        Assert.True(Session.IsConnected);
        Assert.Empty(Alerts.Events);
    }

    [Fact(DisplayName = "ALERT-32 ALERT-40 a disabled alert tells nothing, one enabled during the loss counts from the drop, and the time between notifications goes on")]
    public async Task FollowsChanges()
    {
        var off = _connection with { Communication = Lasting(10, between: 60) with { IsEnabled = false } };
        Open(off);
        await GiveAsync(_pump, true);
        await DropAsync();
        Time.Advance(4 * Second);
        Engine.Update(_connection with { Communication = Lasting(10, between: 60) });
        Time.Advance(6 * Second);
        Assert.Equal(10 * Second, Assert.IsType<AlertCause.Loss>(Assert.Single(Alerts.Events).Cause).Gone);

        await Session.ConnectAsync(Settings, Token);
        await GiveAsync(_pump, true);
        Assert.Equal([Delivery.TooSoon, Delivery.Notified], Alerts.Events.Select(alert => alert.Delivery));

        Engine.Update(off);
        await DropAsync();
        Time.Advance(60 * Second);
        Assert.Equal(2, Alerts.Events.Count);
    }

    [Fact(DisplayName = "ALERT-41 a connection that dropped before its screens opened is a loss")]
    public async Task SeesEarlierDrop()
    {
        var read = Session.ReadAsync(Settings, _pump.Range, Token);
        (await Device.NextAsync()).Reply(new ReadOutcome.Failed(ConnectionFailure.ClosedByServer));
        await read;

        Open(_connection);

        Assert.IsType<AlertCause.Loss>(Assert.Single(Alerts.Events).Cause);
    }

    private static CommunicationAlert Lasting(int seconds, int between = 0) => CommunicationAlert.Default with { Timing = AlertTiming.Create(seconds, between).Value! };

    /// <summary>Fails the request that is waiting for its answer.</summary>
    private async Task FailAsync()
    {
        (await Device.NextAsync()).Reply(new ReadOutcome.Failed(ConnectionFailure.ClosedByServer));
        await UntilAsync(() => Observer.DroppedBy is not null);
    }
}
