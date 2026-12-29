namespace OpenModbus.Domain.Connections;

public sealed record ProfileId(Guid Value)
{
    public static ProfileId New() => new(Guid.NewGuid());
}
