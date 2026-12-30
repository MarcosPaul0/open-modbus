namespace OpenModbus.Application.Configuration;

/// <summary>Why a file of the user could not be read or written.</summary>
public enum StorageFailure
{
    /// <summary>A newer version of the application wrote it, so this one would lose what it does not know.</summary>
    NewerVersion,
    AccessDenied,
    CannotOpen,
    DiskFull,

    /// <summary>Another program, or another window of this one, kept it locked.</summary>
    InUse,

    /// <summary>Another window stored a profile with the same name.</summary>
    NameInUse,

    /// <summary>Another window changed the connection in a way that does not allow this change.</summary>
    Conflict,
    Damaged,
    Other,
}
