using OpenModbus.Application.Background;

namespace OpenModbus.Infrastructure.Platform;

/// <summary>Each operating system starts the programs of a user in its own way.</summary>
internal static class SystemStarts
{
    public static ISystemStart OfThisSystem()
    {
        var program = InstalledProgram(Environment.GetEnvironmentVariable("APPIMAGE"), Environment.ProcessPath!);
        if (OperatingSystem.IsWindows())
        {
            return new WindowsSystemStart(program);
        }

        return OperatingSystem.IsMacOS()
            ? LaunchAgent.In(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents"), program)
            : DesktopEntry.In(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "autostart"), program);
    }

    /// <param name="image">An AppImage runs from a folder that exists only while it does, and tells here where it really is.</param>
    internal static string InstalledProgram(string? image, string running) => image is { Length: > 0 } ? image : running;
}
