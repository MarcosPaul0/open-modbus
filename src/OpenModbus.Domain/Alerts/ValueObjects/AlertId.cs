namespace OpenModbus.Domain.Alerts;

public sealed record AlertId(Guid Value)
{
    public static AlertId New() => new(Guid.NewGuid());
}
