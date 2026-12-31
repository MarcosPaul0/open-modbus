using System.Text.RegularExpressions;

namespace OpenModbus.Architecture.Tests;

public sealed partial class ConnectionKindTests
{
    // Everything of Application that reads, observes, reconnects and tells what happened.
    private static readonly string[] _neutral =
    [
        "src/OpenModbus.Application/Connections/", "src/OpenModbus.Application/Reading/", "src/OpenModbus.Application/Diagnostics/",
    ];

    // The factories and what they create are the only ones that belong to one kind.
    private const string Modbus = "src/OpenModbus.Infrastructure/Modbus/";
    private const string Transports = Modbus + "Transports/";

    [Fact(DisplayName = "RTU-70 the code that reads, observes and reconnects refers to no kind of connection")]
    public void ApplicationKnowsNoKind()
    {
        var files = Files(path => _neutral.Any(path.StartsWith) && !path.Contains("/Ports/ISerialPortList", StringComparison.Ordinal));

        Assert.NotEmpty(files);
        Violations.AssertNone(files.Where(file => NamesKind(file.Code)).Select(file => file.Path));
    }

    [Theory(DisplayName = "RTU-70 code that refers to a kind of connection is detected")]
    [InlineData("private TcpSettings? _settings;")]
    [InlineData("if (settings is RtuSettings rtu)")]
    [InlineData("new SerialLine(port, speed);")]
    [InlineData("var port = new SerialPort(name);")]
    public void KindIsDetected(string code) => Assert.True(NamesKind(code));

    [Fact(DisplayName = "RTU-70 code over the settings of any connection is accepted")]
    public void NeutralIsAccepted() => Assert.False(NamesKind("private ConnectionSettings? _settings; // not a TCP one"));

    [Fact(DisplayName = "RTU-71 outside the transport factories, nothing of the Modbus adapter chooses by the type of the settings")]
    public void OnlyConnectorChooses()
    {
        var files = Files(path => path.StartsWith(Modbus, StringComparison.Ordinal) && !path.StartsWith(Transports, StringComparison.Ordinal));

        Assert.NotEmpty(files);
        Violations.AssertNone(files.Where(file => SettingsOfKind().IsMatch(file.Code)).Select(file => file.Path));
        Assert.Equal([Modbus + "Adapters/ModbusConnector.cs"], files.Where(file => file.Code.Contains("SettingsType", StringComparison.Ordinal)).Select(file => file.Path));
    }

    private static List<(string Path, string Code)> Files(Func<string, bool> isWanted) =>
        [.. Repository.SourceFiles("src", "*.cs")
            .Select(path => (Path: Path.GetRelativePath(Repository.Root, path).Replace('\\', '/'), File: path))
            .Where(file => isWanted(file.Path))
            .Select(file => (file.Path, File.ReadAllText(file.File)))];

    private static bool NamesKind(string code) => Kind().IsMatch(code);

    [GeneratedRegex(@"\b(Tcp|Rtu|Serial)[A-Z]\w*")]
    private static partial Regex Kind();

    [GeneratedRegex(@"\b(Tcp|Rtu)Settings\b")]
    private static partial Regex SettingsOfKind();
}
