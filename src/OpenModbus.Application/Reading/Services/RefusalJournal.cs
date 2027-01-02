using OpenModbus.Application.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>Tells when the device starts and stops refusing a variable, and not every time that it does.</summary>
internal sealed class RefusalJournal
{
    private readonly Dictionary<VariableId, byte> _codes = [];

    /// <returns>What the log should tell, or null when nothing changed.</returns>
    public LogEntry? Note(ProfileName connection, Variable variable, VariableReading reading)
    {
        if (reading is not VariableReading.Refused(var code))
        {
            return _codes.Remove(variable.Id) ? new LogEntry.VariableRecovered(connection, variable.Name, variable.Range.Area, variable.Range.Start) : null;
        }

        if (_codes.TryGetValue(variable.Id, out var known) && known == code)
        {
            return null;
        }

        _codes[variable.Id] = code;
        return new LogEntry.VariableRefused(connection, variable.Name, variable.Range.Area, variable.Range.Start, code);
    }

    /// <summary>The variable reads something else now, or is not read any more.</summary>
    public void Forget(VariableId id) => _codes.Remove(id);

    public void Clear() => _codes.Clear();
}
