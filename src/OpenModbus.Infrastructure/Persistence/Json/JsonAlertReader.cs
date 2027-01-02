using System.Text.Json;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;
using static OpenModbus.Infrastructure.Persistence.JsonValues;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Reads the alerts of a profile. What the form would not accept is null.</summary>
internal static class JsonAlertReader
{
    /// <param name="variables">The ones of the same profile, that the conditions name.</param>
    public static IReadOnlyList<AlertRule>? ReadAlerts(JsonElement profile, IReadOnlyList<Variable> variables)
    {
        if (!IsPresent(profile, "alerts"))
        {
            return [];
        }

        var ids = variables.ToDictionary(variable => variable.Name.Key, variable => variable.Id);
        return ReadList(profile, "alerts", element => ReadAlert(element, ids)) is { } alerts
            && alerts.All(alert => alert.Suits(variables))
            && alerts.DistinctBy(alert => alert.Name.Key).Count() == alerts.Count
                ? alerts
                : null;
    }

    public static CommunicationAlert? ReadCommunication(JsonElement profile) =>
        profile.TryGetProperty("communicationAlert", out var element)
            ? new StoredCommunicationAlert(Text(element, "news"), Number(element, "secondsInCondition"), Number(element, "secondsBetween"), Flag(element, "enabled")).ToAlert()
            : CommunicationAlert.Default;

    private static AlertRule? ReadAlert(JsonElement element, Dictionary<string, VariableId> variables) =>
        ReadList(element, "groups", ReadGroup) is { } groups
            ? new StoredAlert(Text(element, "name"), Text(element, "joinedBy"), Number(element, "secondsInCondition"), Number(element, "secondsBetween"), Flag(element, "enabled"), groups)
                .ToAlert(AlertId.New(), name => VariableName.Create(name).Value is { } known && variables.TryGetValue(known.Key, out var id) ? id : null)
            : null;

    private static StoredGroup? ReadGroup(JsonElement element) =>
        ReadList(element, "conditions", ReadCondition) is { } conditions ? new(Text(element, "joinedBy"), conditions) : null;

    private static StoredCondition? ReadCondition(JsonElement element) =>
        // These may be missing, so a value of another kind must not count as missing.
        new[] { "low", "high", "hysteresis" }.All(property => !IsPresent(element, property) || Text(element, property) is not null)
            ? new(Text(element, "variable"), Text(element, "comparison"), Text(element, "low"), Text(element, "high"), Text(element, "hysteresis"))
            : null;
}
