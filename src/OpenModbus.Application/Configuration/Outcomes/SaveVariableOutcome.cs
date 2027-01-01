using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

public abstract record SaveVariableOutcome
{
    private SaveVariableOutcome()
    {
    }

    /// <summary>The change is stored, and this is its connection now.</summary>
    public sealed record Saved(ConnectionProfile Profile) : SaveVariableOutcome;

    /// <summary>Another variable of the connection has the same name.</summary>
    public sealed record NameInUse : SaveVariableOutcome;

    /// <summary>The variable does not fit in the largest request of its connection.</summary>
    public sealed record LargerThanLimit : SaveVariableOutcome;

    /// <summary>Another variable of the connection already gives the same value.</summary>
    public sealed record AlreadyExists(Variable Existing) : SaveVariableOutcome;

    /// <summary>These alerts compare the kind of value that the variable has now, which the change takes away.</summary>
    public sealed record UsedByAlerts(IReadOnlyList<AlertRule> Alerts) : SaveVariableOutcome;

    public sealed record Failed(StorageFailure Failure) : SaveVariableOutcome;
}
