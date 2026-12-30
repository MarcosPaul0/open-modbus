using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class RefusedGroupTests : ObserverTestBase
{
    private const ModbusArea Registers = ModbusArea.HoldingRegisters;

    private readonly Variable _a = Variable("A", 10);
    private readonly Variable _b = Variable("B", 11);
    private readonly Variable _bad = Variable("Bad", 12);
    private readonly Variable _d = Variable("D", 13);

    [Theory(DisplayName = "PLAN-30 a group refused with 02, 03 or 04 is divided in the same cycle until only the refused variable shows the error")]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task IsolatesAddress(byte code)
    {
        await StartRefusedAsync(code);

        await ShowsAsync(_a, Value(100));
        await ShowsAsync(_b, Value(110));
        await ShowsAsync(_bad, new VariableReading.Refused(code));
        await ShowsAsync(_d, Value(130));
        Assert.True(Session.IsConnected);
    }

    [Fact(DisplayName = "PLAN-31 PLAN-16 the next cycle keeps the division, joins each side of it, and the summary counts it")]
    public async Task RemembersDivision()
    {
        await StartRefusedAsync(2);
        await UntilAsync(() => Observer.Summary == new ReadSummary(4, 3));

        await Time.PassAsync(Second);

        await ReplyAsync((Registers, 10, 2), 101, 111);
        await ReplyAsync((Registers, 12, 1), new ReadOutcome.DeviceException(2));
        await ReplyAsync((Registers, 13, 1), 131);
        await ShowsAsync(_d, Value(131));
        await ShowsAsync(_b, Value(111));
    }

    [Fact(DisplayName = "PLAN-32 a connection that opens again forgets the division")]
    public async Task ForgetsOnConnection()
    {
        await StartRefusedAsync(2);
        await ShowsAsync(_d, Value(130));

        await Session.ConnectAsync(Settings, Token);

        await ReplyAsync((Registers, 10, 4), 1, 2, 3, 4);
        await ShowsAsync(_bad, Value(3));
        await UntilAsync(() => Observer.Summary == new ReadSummary(4, 1));
    }

    [Theory(DisplayName = "PLAN-32 a change of what is observed or of what a variable reads forgets the division, and another name does not")]
    [InlineData("observed", 3, 1)]
    [InlineData("address", 4, 1)]
    [InlineData("name", 4, 3)]
    public async Task ForgetsOnChange(string change, int variables, int requests)
    {
        await StartRefusedAsync(2);
        await UntilAsync(() => Observer.Summary == new ReadSummary(4, 3));

        Observer.Update(Of(Grouping.Default, _a, _b, _d, change switch
        {
            "observed" => _bad.WithObserved(false),
            "address" => Variable("Bad", 14, id: _bad.Id),
            _ => Variable("Good", 12, id: _bad.Id),
        }));

        // The old summary is still there until the new one is counted, so it is asked to change only where it must.
        await UntilAsync(() => Observer.Summary == new ReadSummary(variables, requests));
        if (change == "name")
        {
            await Time.PassAsync(Second);
            await ReplyAsync((Registers, 10, 2), 101, 111);
        }
    }

    [Fact(DisplayName = "PLAN-33 when only the addresses of a gap are invalid every variable has its value")]
    public async Task SkipsInvalidGap()
    {
        var (a, far) = (Variable("A", 10), Variable("Far", 20));
        Observer.Start(Of(Grouping.Default, a, far));

        await ReplyAsync((Registers, 10, 11), new ReadOutcome.DeviceException(2));
        await ReplyAsync((Registers, 10, 1), 100);
        await ReplyAsync((Registers, 20, 1), 200);

        await ShowsAsync(a, Value(100));
        await ShowsAsync(far, Value(200));
    }

    [Theory(DisplayName = "PLAN-34 any other exception shows on every variable of the request, which is sent whole again in the next cycle")]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(11)]
    public async Task KeepsGroupWhenNotAnAddress(byte code)
    {
        Observer.Start(Of(Grouping.Default, _a, _b));
        await ReplyAsync((Registers, 10, 2), new ReadOutcome.DeviceException(code));

        await ShowsAsync(_a, new VariableReading.Refused(code));
        await ShowsAsync(_b, new VariableReading.Refused(code));
        Assert.True(Session.IsConnected);
        await Time.PassAsync(Second);
        await ReplyAsync((Registers, 10, 2), 100, 110);
        await ShowsAsync(_a, Value(100));
        await ShowsAsync(_b, Value(110));
    }

    [Fact(DisplayName = "PLAN-25 a read of the user goes between the two halves of a refused group")]
    public async Task LetsUserPassBetweenHalves()
    {
        Observer.Start(Of(Grouping.Default, _a, _b));
        await ReplyAsync((Registers, 10, 2), new ReadOutcome.DeviceException(2));
        var left = await Device.NextAsync();
        var read = Session.ReadIfOpenAsync(Variable("Asked", 40).Range, isUser: true, Token);
        Assert.False(Device.HasRequest);

        left.Reply(new ReadOutcome.Values([100]));

        await ReplyAsync((Registers, 40, 1), 1);
        await read;
        await ReplyAsync((Registers, 11, 1), 110);
    }

    /// <summary>Observes 10 to 13 on a device that refuses 12, for one cycle.</summary>
    private async Task StartRefusedAsync(byte code)
    {
        Observer.Start(Of(Grouping.Default, _a, _b, _bad, _d));
        await ReplyAsync((Registers, 10, 4), new ReadOutcome.DeviceException(code));
        await ReplyAsync((Registers, 10, 2), 100, 110);
        await ReplyAsync((Registers, 12, 2), new ReadOutcome.DeviceException(code));
        await ReplyAsync((Registers, 12, 1), new ReadOutcome.DeviceException(code));
        await ReplyAsync((Registers, 13, 1), 130);
    }
}
