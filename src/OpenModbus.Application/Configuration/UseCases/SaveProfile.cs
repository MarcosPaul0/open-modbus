using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Configuration;

/// <summary>Creates a profile or changes a stored one, whose variables stay.</summary>
public sealed class SaveProfile(Workspace workspace)
{
    /// <param name="id">The profile to change, or null to create one.</param>
    public Task<SaveOutcome> ExecuteAsync(ProfileId? id, ProfileName name, ConnectionSettings settings, ReadingOptions reading) =>
        workspace.RunAloneAsync<SaveOutcome>(async () =>
        {
            if (workspace.Profiles.Any(other => other.Id != id && other.Name.Key == name.Key))
            {
                return new SaveOutcome.NameInUse();
            }

            var stored = workspace.Profiles.FirstOrDefault(profile => profile.Id == id);
            if (stored?.LargerThan(reading.Grouping) is { } variable)
            {
                return new SaveOutcome.VariableTooLarge(variable);
            }

            var profile = (stored ?? new(id ?? ProfileId.New(), name, settings)) with { Name = name, Settings = settings, Reading = reading };
            return await workspace.PutAsync(profile, new() { Put = [profile] }).ConfigureAwait(false);
        });
}
