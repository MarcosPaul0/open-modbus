namespace OpenModbus.Application.Diagnostics;

/// <summary>Where the user finds what went wrong while nobody was looking.</summary>
public interface IErrorLog
{
    string Folder { get; }

    /// <summary>Never throws: an entry that cannot be written is lost. It uses the disk, so it does not belong in the thread of the interface.</summary>
    void Write(LogEntry entry);

    /// <summary>Makes sure that the folder exists, also before the first entry.</summary>
    /// <returns>Whether it does.</returns>
    bool CreateFolder();
}
