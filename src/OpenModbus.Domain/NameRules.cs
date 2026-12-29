using System.Text;

namespace OpenModbus.Domain;

/// <summary>What every text that the user gives to something goes through before it is stored.</summary>
internal static class NameRules
{
    public const int MaxLength = 60;

    /// <summary>The text without the spaces around it, written in one way where Unicode has several.</summary>
    // Half of a surrogate pair cannot be stored, and normalizing it would throw.
    public static string Normalize(string? entered) => Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(entered ?? "")).Normalize().Trim();

    /// <summary>The same for every way of writing a name in capital and small letters, accents included.</summary>
    public static string KeyOf(string name) => name.ToUpperInvariant();

    public static InputError? Check(string name) => name.Length switch
    {
        0 => InputError.NameRequired,
        > MaxLength => InputError.NameTooLong,
        _ => null,
    };
}
