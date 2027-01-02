using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

/// <summary>Removes a variable from its profile, with each alert that uses it.</summary>
public sealed class RemoveVariable(Workspace workspace)
{
    public Task<SaveVariableOutcome> ExecuteAsync(ProfileId owner, VariableId id) =>
        workspace.RunAloneAsync<SaveVariableOutcome>(async () =>
        {
            var stored = workspace.Profiles.Single(profile => profile.Id == owner);
            if (await workspace.WriteAsync(new() { RemovedVariable = id, RemovedAlerts = [.. stored.AlertsOn(id).Select(alert => alert.Id)] }).ConfigureAwait(false) is { } failure)
            {
                return new SaveVariableOutcome.Failed(failure);
            }

            var changed = stored.Without(id);
            workspace.Replace(changed);
            return new SaveVariableOutcome.Saved(changed);
        });
}
