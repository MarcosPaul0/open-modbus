namespace OpenModbus.Domain.Variables;

/// <summary>What the user wants to remember about a variable. It may be empty.</summary>
public sealed record VariableDescription
{
    public const int MaxLength = 200;

    private VariableDescription(string value) => Value = value;

    public string Value { get; }

    public static Result<VariableDescription> Create(string? entered)
    {
        var text = NameRules.Normalize(entered);
        return text.Length > MaxLength ? InputError.DescriptionTooLong : new VariableDescription(text);
    }
}
