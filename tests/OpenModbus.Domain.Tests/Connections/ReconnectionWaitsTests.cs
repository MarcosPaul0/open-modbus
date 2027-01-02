using OpenModbus.Domain.Connections;

namespace OpenModbus.Domain.Tests.Connections;

public sealed class ReconnectionWaitsTests
{
    [Fact(DisplayName = "LIVE-01 BACK-60 the waits are 1, 2, 4, 8, 16 and then 30 s, however many they are")]
    public void Grows()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), ReconnectionWaits.Wait(int.MaxValue));
        Assert.Equal(
            [1, 2, 4, 8, 16, .. Enumerable.Repeat(30, 15)],
            Enumerable.Range(1, 20).Select(number => (int)ReconnectionWaits.Wait(number).TotalSeconds));
    }
}
