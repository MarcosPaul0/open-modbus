using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using static OpenModbus.Infrastructure.Persistence.JsonValues;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Reads the profiles of any version of the format, all of them or none.</summary>
internal static class JsonProfileReader
{
    public static ProfileFileOutcome Read(JsonElement root)
    {
        if (Text(root, "format") != JsonProfileFormat.Name || Number(root, "version") is not (>= JsonProfileFormat.FirstVersion and var version))
        {
            return new ProfileFileOutcome.NotAProfileFile();
        }

        if (version > JsonProfileFormat.Version)
        {
            return new ProfileFileOutcome.NewerVersion();
        }

        if (!root.TryGetProperty("profiles", out var profiles) || profiles.ValueKind != JsonValueKind.Array)
        {
            return new ProfileFileOutcome.NotAProfileFile();
        }

        List<ImportedProfile> imported = [];
        foreach (var (index, element) in profiles.EnumerateArray().Index())
        {
            if (ReadProfile(element, version) is not { } profile)
            {
                return new ProfileFileOutcome.InvalidProfile(index + 1, ProfileName.Create(Text(element, "name")).Value?.Value);
            }

            imported.Add(profile);
        }

        return imported.Count == 0 ? new ProfileFileOutcome.NoProfile() : new ProfileFileOutcome.Read(imported);
    }

    private static ImportedProfile? ReadProfile(JsonElement element, int version) =>
        ProfileName.Create(Text(element, "name")).Value is { } name
        && ReadSettings(element, version) is { } settings
        && (version > JsonProfileFormat.SecondVersion ? ReadReading(element) : ReadingOptions.Default) is { } reading
        && (version > JsonProfileFormat.FirstVersion ? ReadVariables(element, version) : []) is { } variables
        && variables.All(variable => reading.Grouping.Allows(variable.Range))
        && (version > JsonProfileFormat.FourthVersion ? JsonAlertReader.ReadAlerts(element, variables) : []) is { } alerts
        && (version > JsonProfileFormat.FourthVersion ? JsonAlertReader.ReadCommunication(element) : CommunicationAlert.Default) is { } communication
            ? new(name, settings, reading, variables, alerts, communication)
            : null;

    private static ConnectionSettings? ReadSettings(JsonElement profile, int version)
    {
        var stored = new StoredConnection(Text(profile, "type"), Number(profile, "unitId"), Number(profile, "timeoutMs"))
        {
            Host = Text(profile, "host"),
            Port = Number(profile, "port"),
            SerialPort = Text(profile, "serialPort"),
            BaudRate = Number(profile, "baudRate"),
            Parity = Text(profile, "parity"),
            StopBits = Number(profile, "stopBits"),
        };
        return version > JsonProfileFormat.ThirdVersion || stored.Type == StoredConnection.Tcp ? stored.ToSettings() : null;
    }

    private static ReadingOptions? ReadReading(JsonElement profile) =>
        Valid(profile, "intervalMs", ReadInterval.Create) is { } interval
        && Flag(profile, "grouped") is { } isOn
        && Number(profile, "largestGap") is { } gap
        && Number(profile, "maxRegisters") is { } registers
        && Number(profile, "maxBits") is { } bits
        && Grouping.Create(isOn, gap, registers, bits).Value is { } grouping
            ? new(interval, grouping)
            : null;

    private static T? Valid<T>(JsonElement element, string property, Func<int, Result<T>> create)
        where T : class => Number(element, property) is { } number ? create(number).Value : null;

    /// <summary>The variables of a profile, or null when one of them is invalid or two have the same name.</summary>
    private static IReadOnlyList<Variable>? ReadVariables(JsonElement profile, int version) =>
        !IsPresent(profile, "variables") ? [] : ReadList(profile, "variables", element => ReadVariable(element, version)) is { } variables
        && variables.DistinctBy(variable => variable.Name.Key).Count() == variables.Count
            ? variables
            : null;

    private static Variable? ReadVariable(JsonElement element, int version)
    {
        // Before that version it was one more unknown property.
        var hasInterval = version > JsonProfileFormat.SecondVersion && IsPresent(element, "intervalMs");

        // These may be missing, so a value of another kind must not count as missing.
        if (IsPresent(element, "description") && Text(element, "description") is null
            || IsPresent(element, "decimals") && Number(element, "decimals") is null
            || hasInterval && Number(element, "intervalMs") is null)
        {
            return null;
        }

        return new StoredVariable(
            Name: Text(element, "name"),
            Description: Text(element, "description"),
            Area: Text(element, "area"),
            Address: Number(element, "address"),
            AddressBase: Number(element, "addressBase"),
            Interpretation: Text(element, "interpretation"),
            Order: Text(element, "order"),
            Bit: Number(element, "bit"),
            Registers: Number(element, "registers"),
            SwapsBytes: Flag(element, "swapsBytes"),
            Scale: Text(element, "scale"),
            Offset: Text(element, "offset"),
            Decimals: Number(element, "decimals"),
            Unit: Text(element, "unit"),
            IntervalMs: hasInterval ? Number(element, "intervalMs") : null,
            IsObserved: Flag(element, "observed")).ToVariable(VariableId.New());
    }
}
