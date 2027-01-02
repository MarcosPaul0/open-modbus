using OpenModbus.Domain.Alerts;

namespace OpenModbus.Application.Alerts;

/// <summary>What an alert is doing now.</summary>
/// <param name="Unavailable">The variables that keep it from being evaluated in full. None while it is disabled.</param>
public sealed record AlertStatus(AlertState State, IReadOnlyList<UnavailableVariable> Unavailable)
{
    // A list is equal only to itself, and a row changes only when what it shows does.
    public bool Equals(AlertStatus? other) => other is not null && State == other.State && Unavailable.SequenceEqual(other.Unavailable);

    public override int GetHashCode() => HashCode.Combine(State, Unavailable.Count);
}
