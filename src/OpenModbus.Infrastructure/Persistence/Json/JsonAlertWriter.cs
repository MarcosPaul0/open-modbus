using System.Text.Json;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Writes the alerts of a profile, whose conditions name their variables. A silence stays in the computer where it was asked for.</summary>
internal static class JsonAlertWriter
{
    public static void Write(Utf8JsonWriter writer, ConnectionProfile profile)
    {
        var communication = StoredCommunicationAlert.Of(profile.Communication);
        writer.WriteStartObject("communicationAlert");
        writer.WriteOptional("news", communication.News);
        WriteTimes(writer, communication.SecondsInCondition, communication.SecondsBetween, communication.IsEnabled);
        writer.WriteEndObject();

        var names = profile.Variables.ToDictionary(variable => variable.Id, variable => variable.Name.Value);
        writer.WriteStartArray("alerts");
        foreach (var alert in profile.Alerts.Select(alert => StoredAlert.Of(alert, id => names[id])))
        {
            writer.WriteStartObject();
            writer.WriteOptional("name", alert.Name);
            writer.WriteOptional("joinedBy", alert.JoinedBy);
            WriteTimes(writer, alert.SecondsInCondition, alert.SecondsBetween, alert.IsEnabled);
            writer.WriteStartArray("groups");
            foreach (var group in alert.Groups)
            {
                Write(writer, group);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteTimes(Utf8JsonWriter writer, int? inCondition, int? between, bool? isEnabled)
    {
        writer.WriteOptional("secondsInCondition", inCondition);
        writer.WriteOptional("secondsBetween", between);
        writer.WriteOptional("enabled", isEnabled);
    }

    private static void Write(Utf8JsonWriter writer, StoredGroup group)
    {
        writer.WriteStartObject();
        writer.WriteOptional("joinedBy", group.JoinedBy);
        writer.WriteStartArray("conditions");
        foreach (var condition in group.Conditions)
        {
            writer.WriteStartObject();
            writer.WriteOptional("variable", condition.Variable);
            writer.WriteOptional("comparison", condition.Comparison);
            writer.WriteOptional("low", condition.Low);
            writer.WriteOptional("high", condition.High);
            writer.WriteOptional("hysteresis", condition.Hysteresis);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
