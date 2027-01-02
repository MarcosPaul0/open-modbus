using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Time.Testing;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Application.Notifications;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Logging;
using OpenModbus.Infrastructure.Persistence;
using OpenModbus.Infrastructure.Tests.Modbus;
using OpenModbus.Infrastructure.Tests.Persistence;

namespace OpenModbus.Infrastructure.Tests.Logging;

public sealed partial class FileErrorLogTests : IDisposable
{
    private const string At = "2026-12-30T14:32:05.120-03:00";

    private static readonly ProfileName _boiler = ProfileName.Create("Boiler").Value!;
    private static readonly TcpSettings _server = new(
        new(ServerHost.Create("10.0.0.5").Value!, TcpPort.Create(502).Value!),
        UnitId.Create(1).Value!,
        ResponseTimeout.Create(1000).Value!);

    private readonly TemporaryFolder _folder = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 30, 17, 32, 5, 120, TimeSpan.Zero));
    private readonly FileErrorLog _log;

    public FileErrorLogTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(-3), null, null));
        _log = new(new ConfigurationFolder(_folder.Path), _time);
    }

    private string Current => Path.Combine(_log.Folder, "openmodbus.log");

    public void Dispose()
    {
        _log.Dispose();
        _folder.Dispose();
    }

    [Fact(DisplayName = "LIVE-60 LIVE-62 LIVE-63 LIVE-66 each entry is one line in English, in the folder logs, with the local time, its offset and every field")]
    public void WritesEntries()
    {
        var (level, address) = (VariableName.Create("Nível").Value!, ModbusAddress.Create(7, AddressBase.Zero).Value!);
        LogEntry[] entries =
        [
            new LogEntry.Dropped(_boiler, _server, ConnectionFailure.ResponseTimeout),
            new LogEntry.AttemptFailed(_boiler, _server, ConnectionFailure.Refused),
            new LogEntry.Reopened(_boiler, _server, 3),
            new LogEntry.AttemptsEnded(_boiler, _server, 20, IsByUser: false),
            new LogEntry.AttemptsEnded(_boiler, _server, 2, IsByUser: true),
            new LogEntry.VariableRefused(_boiler, level, ModbusArea.HoldingRegisters, address, 2),
            new LogEntry.VariableRecovered(_boiler, level, ModbusArea.HoldingRegisters, address),
            new LogEntry.ConfigurationNotRead(StorageFailure.NewerVersion),
            new LogEntry.ConfigurationNotStored(StorageFailure.DiskFull),
        ];

        Array.ForEach(entries, _log.Write);

        Assert.Equal(Path.Combine(_folder.Path, "logs"), _log.Folder);
        Assert.Equal(
            [
                $"{At} ERROR connection-dropped connection=\"Boiler\" server=\"10.0.0.5:502\" reason=ResponseTimeout",
                $"{At} ERROR reconnection-failed connection=\"Boiler\" server=\"10.0.0.5:502\" reason=Refused",
                $"{At} INFO connection-reopened connection=\"Boiler\" server=\"10.0.0.5:502\" attempts=3",
                $"{At} ERROR reconnection-ended connection=\"Boiler\" server=\"10.0.0.5:502\" attempts=20 by=limit",
                $"{At} ERROR reconnection-ended connection=\"Boiler\" server=\"10.0.0.5:502\" attempts=2 by=user",
                $"{At} ERROR variable-refused connection=\"Boiler\" variable=\"Nível\" type=HoldingRegisters address=7 exception=02",
                $"{At} INFO variable-recovered connection=\"Boiler\" variable=\"Nível\" type=HoldingRegisters address=7",
                $"{At} ERROR configuration-not-read reason=NewerVersion",
                $"{At} ERROR configuration-not-stored reason=DiskFull",
            ],
            File.ReadAllLines(Current));
    }

    [Fact(DisplayName = "BACK-12 a notification that was not sent leaves only its reason")]
    public void WritesNotification()
    {
        _log.Write(new LogEntry.NotificationNotSent(NotificationFailure.NoAnswer));

        Assert.Equal([$"{At} ERROR notification-not-sent reason=NoAnswer"], File.ReadAllLines(Current));
    }

    [Fact(DisplayName = "RTU-37 an entry of a serial connection has the port and its settings in place of the server")]
    public void WritesSerialEntries()
    {
        var line = SerialSamples.Settings("/dev/ttyUSB0");

        _log.Write(new LogEntry.Dropped(_boiler, line, ConnectionFailure.PortLost));
        _log.Write(new LogEntry.AttemptFailed(_boiler, line, ConnectionFailure.PortNotFound));
        _log.Write(new LogEntry.Reopened(_boiler, line, 3));
        _log.Write(new LogEntry.AttemptsEnded(_boiler, line, 20, IsByUser: false));

        const string Line = "connection=\"Boiler\" port=\"/dev/ttyUSB0\" line=\"19200 8E1\"";
        Assert.Equal(
            [
                $"{At} ERROR connection-dropped {Line} reason=PortLost",
                $"{At} ERROR reconnection-failed {Line} reason=PortNotFound",
                $"{At} INFO connection-reopened {Line} attempts=3",
                $"{At} ERROR reconnection-ended {Line} attempts=20 by=limit",
            ],
            File.ReadAllLines(Current));
    }

    [Fact(DisplayName = "LIVE-66 a line break or a quote in a name does not start another entry or another field")]
    public void EscapesNames()
    {
        var name = ProfileName.Create("A\r\nB\u2028C\"D\\E\u0085F").Value!;

        _log.Write(new LogEntry.Dropped(name, _server, ConnectionFailure.Refused));

        Assert.Equal(
            $@"{At} ERROR connection-dropped connection=""A\u000d\u000aB\u2028C\""D\\E\u0085F"" server=""10.0.0.5:502"" reason=Refused" + "\n",
            File.ReadAllText(Current));
    }

    [Fact(DisplayName = "LIVE-63 LIVE-64 LIVE-66 an unexpected error leaves its types and stack in lines of their own, and never its message")]
    public void WritesCrash()
    {
        _log.Write(new LogEntry.Crashed(new AggregateException("secret 41", Thrown(new InvalidOperationException("secret 42", Thrown(new FormatException("secret 43")))))));

        var text = File.ReadAllText(Current);
        Assert.DoesNotContain("secret", text, StringComparison.Ordinal);
        Assert.StartsWith($"{At} ERROR crashed\n  System.AggregateException\n  System.InvalidOperationException\n    at ", text, StringComparison.Ordinal);
        Assert.Contains("\n  System.FormatException\n    at ", text, StringComparison.Ordinal);
        Assert.Contains(nameof(Thrown), text, StringComparison.Ordinal);
        Assert.Single(EntryStart().Matches(text));
    }

    [Fact(DisplayName = "LIVE-65 a file takes entries up to exactly 1,048,576 bytes, and the next one starts another file")]
    public void FillsFile()
    {
        var entry = new LogEntry.Dropped(_boiler, _server, ConnectionFailure.Refused);
        _log.Write(entry);
        var length = (int)new FileInfo(Current).Length;
        File.WriteAllText(Current, new string('x', 1_048_576 - length));

        _log.Write(entry);
        Assert.Equal(1_048_576, new FileInfo(Current).Length);
        Assert.Single(Directory.GetFiles(_log.Folder));

        _log.Write(entry);
        Assert.Equal(length, new FileInfo(Current).Length);
        Assert.Equal(1_048_576, new FileInfo(Path.Combine(_log.Folder, "openmodbus.1.log")).Length);
    }

    [Fact(DisplayName = "LIVE-65 there are never more than 5 files, and the oldest one is removed")]
    public void RemovesOldest()
    {
        Directory.CreateDirectory(_log.Folder);
        for (var file = 1; file <= 7; file++)
        {
            File.WriteAllText(Current, $"{file}".PadRight(1_048_576));
            _log.Write(new LogEntry.ConfigurationNotStored(StorageFailure.Other));
        }

        string[] names = ["openmodbus.1.log", "openmodbus.2.log", "openmodbus.3.log", "openmodbus.4.log"];
        Assert.Equal([.. names, "openmodbus.log"], Directory.GetFiles(_log.Folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("7654", string.Concat(names.Select(name => File.ReadAllText(Path.Combine(_log.Folder, name))[0])));
    }

    [Fact(DisplayName = "LIVE-65 the longest entries still fit in a file")]
    public void LimitsEntry()
    {
        var host = ServerHost.Create(new string('\u2028', 1) + new string('é', 2_000_000)).Value!;
        Exception error = new InvalidOperationException();
        for (var depth = 0; depth < 2000; depth++)
        {
            error = new InvalidOperationException(null, error);
        }

        _log.Write(new LogEntry.Dropped(_boiler, _server with { Endpoint = new(host, _server.Endpoint.Port) }, ConnectionFailure.HostNotFound));
        _log.Write(new LogEntry.Crashed(error));

        Assert.Equal(2, EntryStart().Matches(File.ReadAllText(Current)).Count);
        Assert.InRange(new FileInfo(Current).Length, 1, 100_000);
    }

    [Fact(DisplayName = "LIVE-67 a log that cannot be written is given up in silence, and works again when it can")]
    public void SurvivesDisk()
    {
        var entry = new LogEntry.ConfigurationNotStored(StorageFailure.Other);
        File.WriteAllText(_log.Folder, "a file where the folder should be");
        _log.Write(entry);
        Assert.False(_log.CreateFolder());

        File.Delete(_log.Folder);
        Assert.True(_log.CreateFolder());
        using (new FileStream(Current, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            _log.Write(entry);
        }

        _log.Write(entry);
        Assert.Single(File.ReadAllLines(Current));
    }

    [Fact(DisplayName = "LIVE-65 LIVE-66 entries of several threads do not mix")]
    public void KeepsLinesWhole()
    {
        Parallel.For(0, 200, _ => _log.Write(new LogEntry.Dropped(_boiler, _server, ConnectionFailure.Refused)));

        var lines = File.ReadAllLines(Current, Encoding.UTF8);
        Assert.Equal(200, lines.Length);
        Assert.Single(lines.Distinct());
    }

    [Fact(DisplayName = "LIVE-67 what still runs when the application ends does not write to the log any more")]
    public void StopsAtEnd()
    {
        _log.Dispose();

        _log.Write(new LogEntry.ConfigurationNotStored(StorageFailure.Other));

        Assert.False(Directory.Exists(_log.Folder));
    }

    private static T Thrown<T>(T error)
        where T : Exception
    {
        try
        {
            throw error;
        }
        catch (T caught)
        {
            return caught;
        }
    }

    [GeneratedRegex(@"^\d{4}-", RegexOptions.Multiline)]
    private static partial Regex EntryStart();
}
