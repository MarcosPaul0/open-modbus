using System.Text;

namespace OpenModbus.Domain.Connections;

/// <summary>The name that the user gives to a profile. Case does not tell two names apart: compare <see cref="Key"/>.</summary>
public sealed record ProfileName
{
    public const int MaxLength = 60;

    private ProfileName(string value) => Value = value;

    public string Value { get; }

    /// <summary>The same for every way of writing this name in capital and small letters, accents included.</summary>
    public string Key => Value.ToUpperInvariant();

    public static Result<ProfileName> Create(string? entered)
    {
        // Half of a surrogate pair cannot be stored, and normalizing it would throw.
        var text = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(entered ?? "")).Normalize().Trim();
        return text.Length switch
        {
            0 => InputError.NameRequired,
            > MaxLength => InputError.NameTooLong,
            _ => new ProfileName(text),
        };
    }
}
