using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

public abstract record SaveAlertOutcome
{
    private SaveAlertOutcome()
    {
    }

    /// <summary>The change is stored, and this is its connection now.</summary>
    public sealed record Saved(ConnectionProfile Profile) : SaveAlertOutcome;

    /// <summary>Another alert of the connection has the same name.</summary>
    public sealed record NameInUse : SaveAlertOutcome;

    /// <summary>A variable of a condition is gone, or has another kind of value now.</summary>
    public sealed record ConditionMismatch : SaveAlertOutcome;

    /// <summary>The alert to change was removed meanwhile, and storing it would bring it back.</summary>
    public sealed record Gone : SaveAlertOutcome;

    public sealed record Failed(StorageFailure Failure) : SaveAlertOutcome;
}
