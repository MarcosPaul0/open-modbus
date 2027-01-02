namespace OpenModbus.Application.Configuration;

public abstract record ProfileFileOutcome
{
    private ProfileFileOutcome()
    {
    }

    public sealed record Read(IReadOnlyList<ImportedProfile> Profiles) : ProfileFileOutcome;

    public sealed record CannotOpen(StorageFailure Failure) : ProfileFileOutcome;

    public sealed record NotAProfileFile : ProfileFileOutcome;

    public sealed record NewerVersion : ProfileFileOutcome;

    public sealed record NoProfile : ProfileFileOutcome;

    /// <param name="Position">The place of the profile in the file, counted from 1.</param>
    /// <param name="Name">Null when the name itself cannot be read.</param>
    public sealed record InvalidProfile(int Position, string? Name) : ProfileFileOutcome;
}
