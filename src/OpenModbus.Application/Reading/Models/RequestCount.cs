using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Reading;

/// <summary>The requests that read everything, and the shortest interval of each one.</summary>
internal sealed record RequestCount(int Variables, IReadOnlyList<ReadInterval> Intervals)
{
    public ReadSummary Summary => new(Variables, Intervals.Count);
}
