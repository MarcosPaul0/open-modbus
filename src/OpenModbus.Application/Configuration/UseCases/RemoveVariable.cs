using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

/// <summary>Removes a variable from its profile.</summary>
public sealed class RemoveVariable(Workspace workspace)
{
    public Task<SaveVariableOutcome> ExecuteAsync(ProfileId owner, VariableId id) =>
        workspace.RunAloneAsync<SaveVariableOutcome>(async () =>
        {
            if (await workspace.WriteAsync(new() { RemovedVariable = id }).ConfigureAwait(false) is { } failure)
            {
                return new SaveVariableOutcome.Failed(failure);
            }

            var changed = workspace.Profiles.Single(profile => profile.Id == owner).Without(id);
            workspace.Replace(changed);
            return new SaveVariableOutcome.Saved(changed);
        });
}
