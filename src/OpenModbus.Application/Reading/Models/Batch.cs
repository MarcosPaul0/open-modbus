using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>
/// What was due at one moment. On a device that keeps up it grows with what becomes due meanwhile.
/// On a slow one it is read completely before anything is read again.
/// </summary>
internal sealed class Batch(Opening opening, Dictionary<VariableId, Question> asked)
{
    public Opening Opening => opening;

    /// <summary>Everything that was not scheduled again yet, answered or not.</summary>
    public Dictionary<VariableId, Question> Asked => asked;

    /// <summary>What still has no answer.</summary>
    public HashSet<VariableId> Unread { get; } = [.. asked.Keys];

    /// <summary>Whether it was growing when its requests were planned.</summary>
    public bool Grows { get; set; }
}
