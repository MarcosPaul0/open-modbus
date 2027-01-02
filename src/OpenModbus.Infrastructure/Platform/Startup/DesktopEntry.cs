using System.Text;
using OpenModbus.Application.Background;

namespace OpenModbus.Infrastructure.Platform;

/// <summary>The file that the desktops of Linux start with the session.</summary>
internal static class DesktopEntry
{
    public static ISystemStart In(string folder, string program)
    {
        var command = $"Exec={Quote(program)} {StartArguments.BySystem}";
        return new FileSystemStart(
            Path.Combine(folder, "openmodbus.desktop"),
            $"[Desktop Entry]\nType=Application\nName=OpenModbus\n{command}\nX-GNOME-Autostart-enabled=true\n",
            content => IsOn(content, command));
    }

    /// <summary>A desktop turns it off by changing the file, without removing it.</summary>
    private static bool IsOn(string content, string command)
    {
        var lines = content.Split('\n', StringSplitOptions.TrimEntries);
        return lines.Contains(command, StringComparer.Ordinal)
            && !lines.Contains("Hidden=true", StringComparer.OrdinalIgnoreCase)
            && !lines.Contains("X-GNOME-Autostart-enabled=false", StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The path as one word of the command, by the two rules of the format: the one of commands and then the one of texts.</summary>
    private static string Quote(string program)
    {
        var quoted = new StringBuilder("\"");
        foreach (var character in program)
        {
            quoted.Append(character switch
            {
                '"' or '`' or '$' => $@"\\{character}",
                '\\' => @"\\\\",
                '%' => "%%",
                _ => $"{character}",
            });
        }

        return quoted.Append('"').ToString();
    }
}
