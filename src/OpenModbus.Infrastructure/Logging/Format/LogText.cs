using System.Globalization;
using System.Text;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Logging;

/// <summary>Writes an entry as text, in English whatever the language of the interface.</summary>
internal static class LogText
{
    // Both keep an entry far smaller than a file.
    private const int LongestName = 300;
    private const int LongestDetails = 16 * 1024;

    /// <param name="at">In the zone of the user.</param>
    public static string Of(LogEntry entry, DateTimeOffset at)
    {
        var text = entry switch
        {
            LogEntry.Dropped(var connection, var server, var cause) => $"ERROR connection-dropped {Of(connection, server)} reason={cause}",
            LogEntry.AttemptFailed(var connection, var server, var reason) => $"ERROR reconnection-failed {Of(connection, server)} reason={reason}",
            LogEntry.Reopened(var connection, var server, var attempts) => $"INFO connection-reopened {Of(connection, server)} attempts={attempts}",
            LogEntry.AttemptsEnded(var connection, var server, var attempts, var isByUser) => $"ERROR reconnection-ended {Of(connection, server)} attempts={attempts} by={(isByUser ? "user" : "limit")}",
            LogEntry.VariableRefused(var connection, var variable, var area, var address, var code) => $"ERROR variable-refused {Of(connection, variable, area, address)} exception={code:X2}",
            LogEntry.VariableRecovered(var connection, var variable, var area, var address) => $"INFO variable-recovered {Of(connection, variable, area, address)}",
            LogEntry.ConfigurationNotRead(var reason) => $"ERROR configuration-not-read reason={reason}",
            LogEntry.ConfigurationNotStored(var reason) => $"ERROR configuration-not-stored reason={reason}",
            LogEntry.NotificationNotSent(var reason) => $"ERROR notification-not-sent reason={reason}",
            LogEntry.Crashed(var error) => $"ERROR crashed{DetailsOf(error)}",
            _ => throw new ArgumentOutOfRangeException(nameof(entry)),
        };
        return $"{at.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture)} {text}\n";
    }

    private static string Of(ProfileName connection, ConnectionSettings server) => $"connection={Quote(connection.Value)} {Of(server)}";

    private static string Of(ConnectionSettings server) => server switch
    {
        TcpSettings tcp => $"server={Quote($"{tcp.Endpoint.Host.Value}:{tcp.Endpoint.Port.Value}")}",
        RtuSettings { Line: var line } => $"port={Quote(line.Port.Value)} line={Quote($"{line.Speed.Value} {line.Format}")}",
        _ => throw new ArgumentOutOfRangeException(nameof(server)),
    };

    private static string Of(ProfileName connection, VariableName variable, ModbusArea area, ModbusAddress address) =>
        $"connection={Quote(connection.Value)} variable={Quote(variable.Value)} type={area} address={address.Value}";

    /// <summary>The types and the stack of an error, in lines that no entry starts like. A message may repeat a value, so none is here.</summary>
    private static string DetailsOf(Exception error)
    {
        var details = new StringBuilder();
        Queue<Exception> errors = new([error]);
        while (errors.TryDequeue(out var next) && details.Length < LongestDetails)
        {
            details.Append("\n  ").Append(next.GetType().FullName);
            foreach (var line in (next.StackTrace ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                details.Append("\n    ").Append(line);
            }

            foreach (var inner in next is AggregateException several ? several.InnerExceptions : next.InnerException is { } one ? [one] : Enumerable.Empty<Exception>())
            {
                errors.Enqueue(inner);
            }
        }

        return details.ToString(0, Math.Min(details.Length, LongestDetails));
    }

    /// <summary>Keeps a text of the user in one line and inside its quotes.</summary>
    private static string Quote(string text)
    {
        var quoted = new StringBuilder("\"");
        foreach (var letter in text.Length > LongestName ? text[..LongestName] : text)
        {
            _ = letter is '"' or '\\' ? quoted.Append('\\').Append(letter)
                : MayBreak(letter) ? quoted.Append(CultureInfo.InvariantCulture, $"\\u{(int)letter:x4}")
                : quoted.Append(letter);
        }

        return quoted.Append('"').ToString();
    }

    private static bool MayBreak(char letter) => CharUnicodeInfo.GetUnicodeCategory(letter)
        is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
