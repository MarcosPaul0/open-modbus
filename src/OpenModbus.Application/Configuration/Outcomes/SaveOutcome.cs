using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

public abstract record SaveOutcome
{
    private SaveOutcome()
    {
    }

    /// <summary>The profile is stored. It is never reported before.</summary>
    public sealed record Saved(ConnectionProfile Profile) : SaveOutcome;

    /// <summary>Another profile has the same name.</summary>
    public sealed record NameInUse : SaveOutcome;

    /// <summary>A variable of the profile does not fit in the largest request that was chosen.</summary>
    public sealed record VariableTooLarge(Variable Variable) : SaveOutcome;

    public sealed record Failed(StorageFailure Failure) : SaveOutcome;
}
