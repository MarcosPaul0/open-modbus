using OpenModbus.Domain.Alerts;
using static OpenModbus.Domain.Tests.Alerts.AlertSamples;

namespace OpenModbus.Domain.Tests.Alerts;

public sealed class CommunicationWatchTests
{
    [Fact(DisplayName = "ALERT-40 a connection starts with a communication alert that is enabled, tells loss and return, and has no times")]
    public void StartsEnabled()
    {
        var profile = Profile();

        Assert.Equal(new CommunicationAlert(CommunicationNews.Both, AlertTiming.None, IsEnabled: true), profile.Communication);
        Assert.NotEqual(profile, profile with { Communication = profile.Communication with { IsEnabled = false } });
    }

    [Fact(DisplayName = "ALERT-41 ALERT-42 a loss triggers once, and one return follows the answer that ends it")]
    public void TellsOnce()
    {
        var watch = Watch(0);
        Assert.False(watch.Look(At(0), isOpen: false));

        watch.Lose(At(1));
        Assert.Equal([true, false], new[] { watch.Look(At(1), isOpen: false), watch.Look(At(9), isOpen: false) });
        Assert.Equal([true, false], new[] { watch.Answer(), watch.Answer() });

        watch.Lose(At(20));
        Assert.True(watch.Look(At(20), isOpen: false));
    }

    [Fact(DisplayName = "ALERT-41 the minimum time counts from the first drop without an answer since, and a loss triggers only while no connection is open")]
    public void WaitsForTime()
    {
        var watch = Watch(10);
        Assert.Equal(AlertState.Normal, watch.State);
        watch.Lose(At(1));
        Assert.Equal((At(11), AlertState.Waiting), (watch.Due, watch.State));
        Assert.False(watch.Look(At(10.999), isOpen: false));

        // Opened without an answer, and still open when the time ends.
        Assert.False(watch.Look(At(12), isOpen: true));
        watch.Lose(At(15));

        Assert.True(watch.Look(At(15), isOpen: false));
        Assert.Equal((null, AlertState.Active), (watch.Due, watch.State));
    }

    [Fact(DisplayName = "ALERT-42 a communication that returns before the minimum time triggers neither, and the next drop counts from zero")]
    public void ForgetsShortLoss()
    {
        var watch = Watch(10);
        watch.Lose(At(0));

        Assert.False(watch.Answer());
        Assert.Null(watch.Due);
        watch.Lose(At(8));
        Assert.False(watch.Look(At(12), isOpen: false));
        Assert.True(watch.Look(At(18), isOpen: false));
    }

    [Theory(DisplayName = "ALERT-45 only the chosen one of loss and return triggers, and a return still takes a loss of the minimum time")]
    [InlineData(CommunicationNews.Loss, true, false)]
    [InlineData(CommunicationNews.Return, false, true)]
    public void TellsChosen(CommunicationNews news, bool loss, bool isBack)
    {
        var watch = Watch(10, news);
        watch.Lose(At(0));
        Assert.False(watch.Look(At(5), isOpen: false));
        Assert.False(watch.Answer());

        watch.Lose(At(20));
        Assert.Equal((loss, isBack), (watch.Look(At(30), isOpen: false), watch.Answer()));
    }

    private static CommunicationWatch Watch(int seconds, CommunicationNews news = CommunicationNews.Both) =>
        new(CommunicationAlert.Default with { News = news, Timing = AlertTiming.Create(seconds, 0).Value! });

    private static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);
}
