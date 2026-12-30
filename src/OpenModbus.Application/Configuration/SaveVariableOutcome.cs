using OpenModbus.Domain.Connections;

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

    public sealed record Failed(StorageFailure Failure) : SaveVariableOutcome;
}
