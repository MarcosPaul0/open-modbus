using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>What the last request for a variable gave.</summary>
public abstract record VariableReading
{
    private VariableReading()
    {
    }

    public abstract Quality Quality { get; }

    public sealed record Value(VariableValue Read, bool IsStale) : VariableReading
    {
        public override Quality Quality => IsStale ? Quality.Stale : Quality.Good;
    }

    /// <summary>The device answered with a Modbus exception.</summary>
    public sealed record Refused(byte Code) : VariableReading
    {
        public override Quality Quality => Quality.Error;
    }
}
