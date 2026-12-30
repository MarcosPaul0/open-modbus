using System.Collections.Immutable;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Reading;

/// <summary>
/// The places where a refused request was divided. The plan joins nothing across them, so that
/// the same refusal is not provoked again.
/// </summary>
public sealed class Divisions
{
    private readonly ImmutableSortedSet<(ModbusArea Area, int Start, int Quantity)> _cuts;

    private Divisions(ImmutableSortedSet<(ModbusArea Area, int Start, int Quantity)> cuts) => _cuts = cuts;

    public static Divisions None { get; } = new([]);

    /// <summary>With another cut, right before that range.</summary>
    public Divisions With(ReadRange before) => new(_cuts.Add(KeyOf(before)));

    /// <summary>Whether a cut separates two ranges. The left one comes first in the order of the plan.</summary>
    public bool Separate(ReadRange left, ReadRange right)
    {
        var index = _cuts.IndexOf(KeyOf(left));
        var next = index < 0 ? ~index : index + 1;
        return next < _cuts.Count && _cuts[next].CompareTo(KeyOf(right)) <= 0;
    }

    private static (ModbusArea Area, int Start, int Quantity) KeyOf(ReadRange range) => (range.Area, range.Start.Value, range.Quantity);
}
