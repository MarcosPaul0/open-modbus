namespace OpenModbus.Application.Alerts;

public static class SilencePeriodExtensions
{
    public static TimeSpan Length(this SilencePeriod period) => period switch
    {
        SilencePeriod.FifteenMinutes => TimeSpan.FromMinutes(15),
        SilencePeriod.OneHour => TimeSpan.FromHours(1),
        SilencePeriod.EightHours => TimeSpan.FromHours(8),
        SilencePeriod.OneDay => TimeSpan.FromDays(1),
        _ => throw new ArgumentOutOfRangeException(nameof(period)),
    };
}
