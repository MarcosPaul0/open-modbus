using OpenModbus.Domain.Alerts;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>A communication alert as the values that go to the disk, whatever the format of the file.</summary>
internal sealed record StoredCommunicationAlert(string? News, int? SecondsInCondition, int? SecondsBetween, bool? IsEnabled)
{
    private static readonly IReadOnlyDictionary<CommunicationNews, string> _news = new Dictionary<CommunicationNews, string>
    {
        [CommunicationNews.Both] = "both",
        [CommunicationNews.Loss] = "loss",
        [CommunicationNews.Return] = "return",
    };

    public static StoredCommunicationAlert Of(CommunicationAlert alert) =>
        new(_news[alert.News], alert.Timing.SecondsInCondition, alert.Timing.SecondsBetween, alert.IsEnabled);

    /// <summary>The alert, or null when some value of it makes no sense.</summary>
    public CommunicationAlert? ToAlert() =>
        _news.KeyOf(News) is { } news && AlertTiming.Create(SecondsInCondition ?? -1, SecondsBetween ?? -1).Value is { } timing && IsEnabled is { } isEnabled
            ? new(news, timing, isEnabled)
            : null;
}
