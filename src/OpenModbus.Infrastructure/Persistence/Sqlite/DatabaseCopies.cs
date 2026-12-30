using System.Globalization;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>The names of the copies that stay in the folder of the configuration, beside the database.</summary>
internal sealed class DatabaseCopies(ConfigurationFolder folder, TimeProvider time)
{
    /// <param name="suffixes">The endings of the files that will have the name. None of them exists yet.</param>
    public string FreePath(string name, string[] suffixes)
    {
        var stamp = time.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var number = 1;
        string path;
        do
        {
            path = Path.Combine(folder.Path, $"{name}-{stamp}{(number == 1 ? "" : $"-{number}")}.db");
            number++;
        }
        while (suffixes.Any(suffix => File.Exists(path + suffix)));

        return path;
    }

    public static void Discard(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            // The first failure is the one to report, and a copy too many does no harm.
        }
    }
}
