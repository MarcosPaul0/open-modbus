namespace OpenModbus.Application.Configuration;

public abstract record ImportOutcome
{
    private ImportOutcome()
    {
    }

    public sealed record Imported(int Count) : ImportOutcome;

    /// <summary>The file cannot be used.</summary>
    public sealed record Refused(ProfileFileOutcome Reason) : ImportOutcome;

    /// <summary>The file is good, but its profiles could not be stored.</summary>
    public sealed record Failed(StorageFailure Failure) : ImportOutcome;
}
