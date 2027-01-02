using OpenModbus.Domain;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

/// <summary>Adds a variable to a profile, or replaces the one with the same ID.</summary>
public sealed class SaveVariable(Workspace workspace)
{
    public Task<SaveVariableOutcome> ExecuteAsync(ProfileId owner, Variable variable) =>
        workspace.RunAloneAsync<SaveVariableOutcome>(async () =>
        {
            var stored = workspace.Profiles.Single(profile => profile.Id == owner);
            var result = stored.With(variable);
            if (result.Value is not { } changed)
            {
                return result.Error switch
                {
                    InputError.LargerThanLimit => new SaveVariableOutcome.LargerThanLimit(),
                    InputError.SameVariable => new SaveVariableOutcome.AlreadyExists(stored.TwinOf(variable)!),
                    InputError.UsedByAlerts => new SaveVariableOutcome.UsedByAlerts(stored.AlertsAgainst(variable)),
                    _ => new SaveVariableOutcome.NameInUse(),
                };
            }

            if (await workspace.WriteAsync(new() { PutVariables = [new(owner, variable)] }).ConfigureAwait(false) is { } failure)
            {
                return failure == StorageFailure.NameInUse ? new SaveVariableOutcome.NameInUse() : new SaveVariableOutcome.Failed(failure);
            }

            workspace.Replace(changed);
            return new SaveVariableOutcome.Saved(changed);
        });
}
