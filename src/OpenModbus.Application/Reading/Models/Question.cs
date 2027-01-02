using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>
/// A variable that the user wants to follow. There is another object after each change of what is read. The definition
/// is not enough: a change that was undone while a request ran would accept its answer, which is older than the change.
/// A pause makes another object too, so that it leaves the batch that is being read.
/// </summary>
internal sealed class Question(Variable variable, ReadInterval interval, bool isPaused)
{
    /// <summary>Whether the user asked not to read it for now.</summary>
    public bool IsPaused => isPaused;

    public ReadInterval Interval { get; private set; } = interval;

    /// <summary>The current definition, which may have another name than the one that was asked.</summary>
    public Variable Variable { get; set; } = variable;

    /// <summary>When to read it, counted from the opening of the connection.</summary>
    public TimeSpan Due { get; set; }

    /// <summary>Goes on at another interval. What is due already stays due.</summary>
    public void Follow(ReadInterval interval, TimeSpan now)
    {
        if (interval != Interval)
        {
            Interval = interval;
            Due = Due <= now ? Due : interval.NextAfter(now);
        }
    }
}
