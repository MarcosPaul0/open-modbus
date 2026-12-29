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

    /// <summary>
    /// The first name that nobody has: this one with the marker, then with (2), (3) and so on.
    /// The name is shortened to fit, and never what follows it.
    /// </summary>
    /// <param name="takenKeys">The <see cref="Key"/> of every name in use.</param>
    public ProfileName FirstFree(string marker, IReadOnlySet<string> takenKeys)
    {
        for (var number = 1; ; number++)
        {
            var suffix = number == 1 ? marker : $"{marker} ({number})";
            var candidate = new ProfileName(Shorten(Value, MaxLength - suffix.Length) + suffix);
            if (!takenKeys.Contains(candidate.Key))
            {
                return candidate;
            }
        }
    }

    private static string Shorten(string text, int length)
    {
        if (text.Length <= length)
        {
            return text;
        }

        // A character outside the basic plane takes two units, and half of it is not a character.
        return text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)].TrimEnd();
    }
}
