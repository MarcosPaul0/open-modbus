namespace OpenModbus.Domain.Variables;

/// <summary>The name of a variable in its connection. Case does not tell two names apart: compare <see cref="Key"/>.</summary>
public sealed record VariableName
{
    public const int MaxLength = NameRules.MaxLength;

    private VariableName(string value) => Value = value;

    public string Value { get; }

    public string Key => NameRules.KeyOf(Value);

    public static Result<VariableName> Create(string? entered)
    {
        var name = NameRules.Normalize(entered);
        return NameRules.Check(name) is { } error ? error : new VariableName(name);
    }
}
