using OpenModbus.Domain.Alerts;

namespace OpenModbus.Application.Alerts;

/// <summary>What made an alert trigger.</summary>
public abstract record AlertCause
{
    private AlertCause()
    {
    }

    /// <param name="Joined">How the groups are joined.</param>
    public sealed record Conditions(Joining Joined, IReadOnlyList<GroupSnapshot> Groups) : AlertCause;
}
