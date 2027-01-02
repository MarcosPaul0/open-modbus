using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Reading;

public sealed class UpdatingScreenTests
{
    private const string Paused = "Paused. These are the last values read.";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "ALERT-79 ALERT-80 a one-off reading goes on at the interval of the connection, in the same rows, and says so in both languages")]
    public async Task Updates()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000", reading: new ReadingOptions(ReadInterval.Create(2500).Value!, Grouping.Default));
        run.Type("Quantity", "100");
        run.Server.Set(3, 40, 7);
        await run.ReadAsync();
        Assert.Equal(["Updating every 2500 ms"], run.TextsOf("Running"));
        run.ChangeLanguage(Language.BrazilianPortuguese);
        Assert.Equal(["Atualizando a cada 2500 ms"], run.TextsOf("Running"));
        var rows = run.Rows;
        run.Window.MouseWheel(run.Find<ListBox>("Rows").TranslatePoint(new Point(50, 50), run.Window)!.Value, new Vector(0, -10));
        var shown = run.TextsOf("RowAddress");
        Assert.NotEqual("0", shown[0]);

        foreach (var value in new ushort[] { 8, 9 })
        {
            run.Server.Set(3, 40, value);
            run.Time.Advance(TimeSpan.FromMilliseconds(2499));
            Assert.Equal(value - 7, run.Server.Requests.Count);
            run.Time.Advance(TimeSpan.FromMilliseconds(1));
            await run.UntilAsync(() => ValueAt(run, 40) == value);
        }

        Assert.Equal(3, run.Server.Requests.Count);
        Assert.Equal(rows, run.Rows);
        Assert.Equal(shown, run.TextsOf("RowAddress"));
        await run.StopReadingAsync();
    }

    [AvaloniaFact(DisplayName = "ALERT-79 a one-off reading of bits shows each new value")]
    public async Task UpdatesBits()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.Choose(ModbusArea.Coils);
        run.Type("Address", "5");
        run.Type("Quantity", "2");
        await run.ReadAsync();
        Assert.Equal(["0", "1"], run.TextsOf("RowValue"));

        run.Server.Set(1, 5, 1);
        run.Time.Advance(TimeSpan.FromSeconds(1));

        await run.UntilAsync(() => run.TextsOf("RowValue") is ["1", "1"]);
    }

    [AvaloniaFact(DisplayName = "ALERT-78 ALERT-81 Stop is always beside Read, works only while it updates, and keeps the last values without another request")]
    public async Task Stops()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        AssertButtons(canRead: true);
        await run.ReadAsync();
        AssertButtons(canRead: false);

        await run.StopReadingAsync();

        AssertButtons(canRead: true);
        Assert.Equal([Paused], run.TextsOf("Message"));
        Assert.Empty(run.TextsOf("Running"));
        Assert.Equal(10, run.Rows.Count);
        run.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Single(run.Server.Requests);
        Assert.Equal("Connected", run.Find<Badge>("ConnectionState").Text);

        void AssertButtons(bool canRead)
        {
            Assert.True(run.IsShown("Stop"));
            Assert.Equal((canRead, !canRead), (run.Find<Control>("Read").IsEffectivelyEnabled, run.Find<Control>("Stop").IsEffectivelyEnabled));
        }
    }

    [AvaloniaTheory(DisplayName = "ALERT-77 going to another screen pauses the reading, and the way back shows the last values until the user clicks Read")]
    [InlineData("ShowVariables")]
    [InlineData("ShowAlerts")]
    public async Task PausesWhenLeavingScreen(string screen)
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.ReadAsync();

        run.Click(screen);
        await run.Reading.ReadCommand.ExecutionTask!;
        run.Time.Advance(TimeSpan.FromSeconds(5));
        run.ShowReading();
        Assert.Equal([Paused], run.TextsOf("Message"));
        Assert.Equal(10, run.Rows.Count);
        run.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Single(run.Server.Requests);

        await run.ReadAsync();
        Assert.Equal(2, run.Server.Requests.Count);
        Assert.Equal(1, run.Server.AcceptedConnections);
        Assert.Empty(run.Alerts.Session.Rows);
    }

    [AvaloniaFact(DisplayName = "ALERT-81 the answer of a request that was sent before Stop is never shown")]
    public async Task DiscardsLateAnswer()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.Server.Set(3, 0, 11);
        await run.ReadAsync();
        var reply = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => reply.Task;
        run.Server.Set(3, 0, 12);
        run.Time.Advance(TimeSpan.FromSeconds(1));
        await run.Server.WaitForRequestsAsync(2, Token);
        Assert.Equal(["Updating every 1000 ms"], run.TextsOf("Running"));

        await run.StopReadingAsync();
        reply.SetResult(new SimulatedReply.Normal());

        Assert.Equal([Paused], run.TextsOf("Message"));
        Assert.Equal(11, ValueAt(run, 0));
    }

    [AvaloniaTheory(DisplayName = "ALERT-82 a later request that is refused or fails stops the reading, keeps the last values and shows the cause")]
    [InlineData(true, "Exception 04: Server device failure", "Connected")]
    [InlineData(false, "The server closed the connection", "Reconnecting")]
    public async Task StopsAfterFailure(bool isRefusal, string message, string state)
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.ReadAsync();
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(isRefusal ? new SimulatedReply.DeviceException(4) : new SimulatedReply.Close());

        run.Time.Advance(TimeSpan.FromSeconds(1));
        await run.Reading.ReadCommand.ExecutionTask!;

        Assert.Equal([message], run.TextsOf("Message"));
        Assert.Equal(10, run.Rows.Count);
        Assert.Equal(state, run.Find<Badge>("ConnectionState").Text);
        Assert.True(run.Find<Control>("Read").IsEffectivelyEnabled);
    }

    private static int ValueAt(ScreenRun run, int row) => ((Screens.Reading.RegisterReadRow)run.Rows[row]).Value.Unsigned;
}
