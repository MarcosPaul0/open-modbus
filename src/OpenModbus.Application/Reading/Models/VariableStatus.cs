namespace OpenModbus.Application.Reading;

/// <summary>What is known about a variable at one moment.</summary>
/// <param name="Reading">What the last request gave, or null while it waits for the first answer.</param>
/// <param name="ReadAt">When it last gave a value. It stays while the device refuses the variable.</param>
/// <param name="IsPaused">Whether the user asked not to read it for now.</param>
public sealed record VariableStatus(VariableReading? Reading, DateTimeOffset? ReadAt, bool IsPaused)
{
    public static VariableStatus Unknown { get; } = new(null, null, IsPaused: false);
}
