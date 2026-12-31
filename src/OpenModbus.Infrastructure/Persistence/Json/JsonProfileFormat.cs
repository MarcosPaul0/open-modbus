namespace OpenModbus.Infrastructure.Persistence;

/// <summary>What the reader and the writer of the exported file agree on.</summary>
internal static class JsonProfileFormat
{
    public const string Name = "openmodbus-profiles";
    public const int Version = 5;

    /// <summary>The version before variables existed.</summary>
    public const int FirstVersion = 1;

    /// <summary>The version before intervals and grouping existed.</summary>
    public const int SecondVersion = 2;

    /// <summary>The version before serial lines existed.</summary>
    public const int ThirdVersion = 3;

    /// <summary>The version before alerts existed.</summary>
    public const int FourthVersion = 4;
}
