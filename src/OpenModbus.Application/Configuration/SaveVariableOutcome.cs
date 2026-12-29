using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

public abstract record SaveVariableOutcome
{
    private SaveVariableOutcome()
    {
    }

    /// <summary>The variable is stored, and this is its connection now.</summary>
    public sealed record Saved(ConnectionProfile Profile) : SaveVariableOutcome;

    /// <summary>Another variable of the connection has the same name.</summary>
    public sealed record NameInUse : SaveVariableOutcome;

    public sealed record Failed(StorageFailure Failure) : SaveVariableOutcome;
}
