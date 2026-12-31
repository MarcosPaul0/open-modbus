namespace OpenModbus.Domain.Alerts;

/// <summary>The name of an alert in its connection. Case does not tell two names apart: compare <see cref="Key"/>.</summary>
public sealed record AlertName
{
    public const int MaxLength = NameRules.MaxLength;

    private AlertName(string value) => Value = value;

    public string Value { get; }

    public string Key => NameRules.KeyOf(Value);

    public static Result<AlertName> Create(string? entered)
    {
        var name = NameRules.Normalize(entered);
        return NameRules.Check(name) is { } error ? error : new AlertName(name);
    }
}
