using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>Adds every profile of a file, or none. What is stored already stays as it is.</summary>
public sealed class ImportProfiles(Workspace workspace, IProfileFile file)
{
    public async Task<ImportOutcome> ExecuteAsync(string path, CancellationToken cancellationToken)
    {
        var outcome = await file.ReadAsync(path, cancellationToken).ConfigureAwait(false);
        return outcome is ProfileFileOutcome.Read(var imported)
            ? await workspace.RunAloneAsync(() => AddAsync(imported)).ConfigureAwait(false)
            : new ImportOutcome.Refused(outcome);
    }

    private async Task<ImportOutcome> AddAsync(IReadOnlyList<ImportedProfile> imported)
    {
        var taken = workspace.TakenKeys();
        List<ConnectionProfile> added = [];
        foreach (var (name, settings, reading, variables) in imported)
        {
            var free = name.FirstFree("", taken);
            taken.Add(free.Key);
            added.Add(new(ProfileId.New(), free, settings) { Reading = reading, Variables = variables });
        }

        if (await workspace.WriteAsync(ConfigurationChange.Adding(added)).ConfigureAwait(false) is { } failure)
        {
            return new ImportOutcome.Failed(failure);
        }

        workspace.Add(added);
        return new ImportOutcome.Imported(added.Count);
    }
}
