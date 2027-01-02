using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Alerts;

/// <summary>Starts to observe what an alert needs, all of it or nothing.</summary>
public sealed class ObserveVariables(Workspace workspace)
{
    public Task<SaveAlertOutcome> ExecuteAsync(ProfileId owner, IReadOnlyCollection<VariableId> ids) =>
        workspace.RunAloneAsync(() =>
        {
            var stored = workspace.Profiles.Single(profile => profile.Id == owner);
            List<Variable> observed = [.. stored.Variables.Where(variable => ids.Contains(variable.Id)).Select(variable => variable.WithObserved(true))];
            return workspace.PutAlertsAsync(
                stored with { Variables = [.. stored.Variables.Where(variable => !ids.Contains(variable.Id)), .. observed] },
                new() { PutVariables = [.. observed.Select(variable => new OwnedVariable(owner, variable))] });
        });
}
