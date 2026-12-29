namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Where the configuration of the user lives.</summary>
public sealed record ConfigurationFolder(string Path)
{
    /// <summary>The folder that the operating system reserves for the applications of the user.</summary>
    public static ConfigurationFolder OfUser { get; } = new(System.IO.Path.Combine(
        // It may not exist yet, and without this option the answer would then be an empty text.
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "OpenModbus"));
}
