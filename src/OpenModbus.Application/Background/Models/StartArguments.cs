namespace OpenModbus.Application.Background;

/// <summary>What the command line says.</summary>
public static class StartArguments
{
    /// <summary>The operating system adds it when it starts the application with the session of the user.</summary>
    public const string BySystem = "--started-by-system";

    public static bool AreBySystem(IEnumerable<string> arguments) => arguments.Contains(BySystem, StringComparer.Ordinal);
}
