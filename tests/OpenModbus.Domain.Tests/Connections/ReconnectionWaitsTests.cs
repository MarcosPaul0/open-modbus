using OpenModbus.Domain.Connections;

namespace OpenModbus.Domain.Tests.Connections;

public sealed class ReconnectionWaitsTests
{
    [Fact(DisplayName = "LIVE-01 the waits are 1, 2, 4, 8, 16 and then 30 s, and LIVE-02 there are 20 of them")]
    public void Grows()
    {
        Assert.Equal(20, ReconnectionWaits.MaxAttempts);
        Assert.Equal(
            [1, 2, 4, 8, 16, .. Enumerable.Repeat(30, 15)],
            Enumerable.Range(1, ReconnectionWaits.MaxAttempts).Select(number => (int)ReconnectionWaits.Wait(number).TotalSeconds));
    }
}
