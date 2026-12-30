using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Connections;

/// <summary>
/// The settings of a server under a name, with the variables that the user defined in it. A change makes
/// a new one with the same ID, so a change that could not be stored leaves the old one as it was.
/// </summary>
public sealed record ConnectionProfile(ProfileId Id, ProfileName Name, TcpSettings Settings)
{
    /// <summary>By name. No two of them have the same one.</summary>
    public IReadOnlyList<Variable> Variables { get; init => field = [.. value.OrderBy(variable => variable.Name.Key, StringComparer.Ordinal)]; } = [];

    /// <summary>How its variables are read.</summary>
    public ReadingOptions Reading { get; init; } = ReadingOptions.Default;

    /// <summary>The profile with a new variable, or with another version of one that it has.</summary>
    public Result<ConnectionProfile> With(Variable variable)
    {
        var others = Variables.Where(other => other.Id != variable.Id).ToList();
        return others.Exists(other => other.Name.Key == variable.Name.Key)
            ? InputError.NameInUse
            : Reading.Grouping.Allows(variable.Range)
                ? this with { Variables = [.. others, variable] }
                : InputError.LargerThanLimit;
    }

    /// <summary>The first variable that would not fit in the requests of that grouping, or null when all of them would.</summary>
    public Variable? LargerThan(Grouping grouping) => Variables.FirstOrDefault(variable => !grouping.Allows(variable.Range));

    public ConnectionProfile Without(VariableId id) => this with { Variables = [.. Variables.Where(variable => variable.Id != id)] };

    /// <summary>A new profile with the same settings and equal variables, independent of this one.</summary>
    public ConnectionProfile Copy(ProfileName name) =>
        new(ProfileId.New(), name, Settings) { Reading = Reading, Variables = [.. Variables.Select(variable => variable.Copy())] };

    // A list is equal only to itself, and two profiles are the same when their variables are.
    public bool Equals(ConnectionProfile? other) =>
        other is not null && Id == other.Id && Name == other.Name && Settings == other.Settings && Reading == other.Reading && Variables.SequenceEqual(other.Variables);

    public override int GetHashCode() => HashCode.Combine(Id, Name, Settings, Reading, Variables.Count);
}
