using OpenModbus.Application.Background;

namespace OpenModbus.Desktop.Tests;

public sealed class StartBySystemTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "BACK-42 BACK-45 the command line decides how the window begins, and it can be shown and the application ended from there")]
    [InlineData(true, true, "hidden")]
    [InlineData(true, false, "Minimized")]
    [InlineData(false, true, "Normal")]
    public async Task Begins(bool isBySystem, bool hasTray, string state)
    {
        using var application = new ApplicationProcess("window state", running: null, hasTray, isBySystem ? [StartArguments.BySystem] : []);

        Assert.Equal(state, await application.ReadLineAsync(Token));
        Assert.Equal("Normal", await application.ReadLineAsync(Token));

        await application.UntilReadyAsync(Token);
        await application.GoOnAsync();
        Assert.Equal(0, await application.UntilEndedAsync(Token));
    }

    [Fact(DisplayName = "BACK-32 BACK-42 an application whose window was never shown exits with code 0")]
    public async Task ExitsWithoutWindow()
    {
        using var application = new ApplicationProcess("nothing", arguments: StartArguments.BySystem);
        await application.UntilReadyAsync(Token);

        await application.GoOnAsync();

        Assert.Equal(0, await application.UntilEndedAsync(Token));
    }
}
