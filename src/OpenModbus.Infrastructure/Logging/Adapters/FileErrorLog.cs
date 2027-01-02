using System.Security;
using System.Text;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Logging;

/// <summary>Writes the log to a few files of limited size, beside the configuration. The oldest one gives its place to a new one.</summary>
internal sealed class FileErrorLog(ConfigurationFolder configuration, TimeProvider time) : IErrorLog, IDisposable
{
    public const int MaxFiles = 5;
    public const int MaxBytes = 1_048_576;

    private readonly Lock _gate = new();
    private bool _isClosed;

    public string Folder { get; } = Path.Combine(configuration.Path, "logs");

    public void Write(LogEntry entry)
    {
        lock (_gate)
        {
            if (_isClosed)
            {
                return;
            }

            Try(() =>
            {
                var text = Encoding.UTF8.GetBytes(LogText.Of(entry, time.GetLocalNow()));
                Directory.CreateDirectory(Folder);
                if (!Fits(text))
                {
                    MakeRoom();
                    Fits(text);
                }
            });
        }
    }

    /// <summary>Waits for the entry that is being written. What still runs in the background after the end writes nothing more.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _isClosed = true;
        }
    }

    public bool CreateFolder() => Try(() => Directory.CreateDirectory(Folder));

    /// <summary>Adds the text to the current file, unless the file would become too large.</summary>
    private bool Fits(byte[] text)
    {
        // Nobody else may write between the measure and the text. When another window has the file, the entry is lost.
        using var file = new FileStream(PathOf(0), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        if (file.Length + text.Length > MaxBytes)
        {
            return false;
        }

        file.Seek(0, SeekOrigin.End);
        file.Write(text);
        return true;
    }

    private void MakeRoom()
    {
        for (var age = MaxFiles - 2; age >= 0; age--)
        {
            if (File.Exists(PathOf(age)))
            {
                File.Move(PathOf(age), PathOf(age + 1), overwrite: true);
            }
        }
    }

    /// <param name="age">0 is the file in use.</param>
    private string PathOf(int age) => Path.Combine(Folder, age == 0 ? "openmodbus.log" : $"openmodbus.{age}.log");

    /// <returns>Whether the disk allowed it. A log that fails must not make the application fail too.</returns>
    private static bool Try(Action write)
    {
        try
        {
            write();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }
}
