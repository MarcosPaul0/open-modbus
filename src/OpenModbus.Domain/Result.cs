using System.Diagnostics.CodeAnalysis;

namespace OpenModbus.Domain;

/// <summary>A valid value, or the reason why the input was refused.</summary>
public sealed class Result<T>
    where T : class
{
    private Result(T? value, InputError? error) => (Value, Error) = (value, error);

    public T? Value { get; }

    public InputError? Error { get; }

    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsValid => Value is not null;

    public static implicit operator Result<T>(T value) => new(value, null);

    public static implicit operator Result<T>(InputError error) => new(null, error);
}
