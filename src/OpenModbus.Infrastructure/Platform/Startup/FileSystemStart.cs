using OpenModbus.Application.Background;

namespace OpenModbus.Infrastructure.Platform;

/// <summary>Linux and macOS start what has a file in a folder of the user.</summary>
/// <param name="content">What the file says when it starts this program.</param>
/// <param name="isOn">Whether a file starts this program, because the system and the user may change it.</param>
internal sealed class FileSystemStart(string path, string content, Func<string, bool> isOn) : ISystemStart
{
    public bool IsEnabled()
    {
        try
        {
            return isOn(File.ReadAllText(path));
        }
        catch (Exception error) when (IsExpected(error))
        {
            return false;
        }
    }

    public bool Set(bool isEnabled)
    {
        try
        {
            if (isEnabled)
            {
                Write();
            }
            else if (File.Exists(path))
            {
                File.Delete(path);
            }

            return true;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return false;
        }
    }

    private void Write()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // The system must never find half of it.
        var unfinished = $"{path}.tmp";
        File.WriteAllText(unfinished, content);
        File.Move(unfinished, path, overwrite: true);
    }

    private static bool IsExpected(Exception error) => error is IOException or UnauthorizedAccessException;
}
