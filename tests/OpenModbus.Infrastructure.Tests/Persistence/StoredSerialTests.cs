using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class StoredSerialTests : StoreTestBase
{
    private const string Good = """
        { "name": "Meter", "type": "rtu", "serialPort": "/dev/ttyUSB0", "baudRate": 9600, "parity": "none", "stopBits": 2, "unitId": 247, "timeoutMs": 300,
          "intervalMs": 1000, "grouped": true, "largestGap": 10, "maxRegisters": 125, "maxBits": 2000, "variables": [] }
        """;

    private readonly JsonProfileFile _file = new();

    private string FilePath => Path.Combine(Folder.Path, "profiles.json");

    public static TheoryData<string, int, SerialParity, StopBits, int, int> Lines => new()
    {
        { "/dev/ttyUSB0", 1200, SerialParity.Even, StopBits.One, 1, 100 },
        { "COM12", 115200, SerialParity.Odd, StopBits.Two, 247, 60000 },
        { "/dev/porta série", 9600, SerialParity.None, StopBits.Two, 17, 300 },
    };

    [Theory(DisplayName = "RTU-50 a serial connection has the same type and settings after reopening")]
    [MemberData(nameof(Lines))]
    public async Task KeepsSettings(string port, int speed, SerialParity parity, StopBits stop, int unit, int timeout)
    {
        var meter = Meter(port, speed, parity, stop, unit, timeout) with { Reading = new(Domain.Reading.ReadInterval.Create(200).Value!, Domain.Reading.Grouping.Create(true, 10, 125, 2000).Value!) };
        var pump = Profile("Pump");
        Assert.Null(await Open().WriteAsync(new() { Put = [meter, pump] }, Token));

        Assert.Equal([meter, pump], await LoadAsync());
    }

    [Fact(DisplayName = "RTU-08 RTU-50 another type takes the place of the previous one, keeps the variables and leaves nothing of it behind")]
    public async Task ChangesType()
    {
        var tcp = Profile("Meter");
        var level = Variable("Level", interval: 700);
        await Open().WriteAsync(new() { Put = [tcp], PutVariables = [new(tcp.Id, level)] }, Token);
        var rtu = tcp with { Settings = Meter().Settings };

        Assert.Null(await Open().WriteAsync(new() { Put = [rtu] }, Token));
        var loaded = Assert.Single(await LoadAsync());
        Assert.Equal((rtu.Id, rtu.Name, rtu.Settings), (loaded.Id, loaded.Name, loaded.Settings));
        Assert.Equal([level], loaded.Variables);
        Assert.Equal("0 1", Query("SELECT (SELECT count(*) FROM tcp_server) || ' ' || (SELECT count(*) FROM serial_line)"));

        Assert.Null(await Open().WriteAsync(new() { Put = [tcp] }, Token));
        Assert.Equal(tcp.Settings, Assert.Single(await LoadAsync()).Settings);
        Assert.Equal("1 0", Query("SELECT (SELECT count(*) FROM tcp_server) || ' ' || (SELECT count(*) FROM serial_line)"));
        Assert.Null(await Open().WriteAsync(new() { Removed = tcp.Id }, Token));
        Assert.Equal(0L, Query("SELECT count(*) FROM tcp_server"));
    }

    [Theory(DisplayName = "RTU-50 PROF-26 stored serial settings that make no sense count as a damaged configuration, which is put aside")]
    [InlineData("UPDATE serial_line SET port = ' '")]
    [InlineData("UPDATE serial_line SET baud_rate = 9601")]
    [InlineData("UPDATE serial_line SET parity = 'mark'")]
    [InlineData("UPDATE serial_line SET stop_bits = 3")]
    [InlineData("UPDATE profile SET unit_id = 0")]
    [InlineData("UPDATE profile SET type = 'tcp'")]
    [InlineData("DELETE FROM serial_line")]
    public async Task RefusesInvalidSettings(string damage)
    {
        await Open().WriteAsync(new() { Put = [Meter()] }, Token);
        Query(damage);

        Assert.IsType<LoadOutcome.Replaced>(await Create().LoadAsync(Token));
    }

    [Theory(DisplayName = "RTU-53 an exported serial connection is read with the same settings and variables")]
    [MemberData(nameof(Lines))]
    public async Task ExportsSettings(string port, int speed, SerialParity parity, StopBits stop, int unit, int timeout)
    {
        var meter = Meter(port, speed, parity, stop, unit, timeout) with { Variables = [Variable("Level", interval: 700)] };
        Assert.Null(await _file.WriteAsync(FilePath, [meter], Token));

        var read = Assert.Single(Assert.IsType<ProfileFileOutcome.Read>(await _file.ReadAsync(FilePath, Token)).Profiles);

        Assert.Equal((meter.Name, meter.Settings, meter.Reading), (read.Name, read.Settings, read.Reading));
        Assert.Equal(("Level", 700), (Assert.Single(read.Variables).Name.Value, read.Variables[0].Interval!.Value));
    }

    [Fact(DisplayName = "RTU-53 ALERT-73 the file has format version 5, and only what applies to a serial connection")]
    public async Task WritesFormat()
    {
        await _file.WriteAsync(FilePath, [Meter()], Token);

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(FilePath, Token));
        Assert.Equal(5, document.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(
            ["name=Meter", "type=rtu", "serialPort=/dev/ttyUSB0", "baudRate=19200", "parity=even", "stopBits=1", "unitId=1", "timeoutMs=1000"],
            document.RootElement.GetProperty("profiles")[0].EnumerateObject().Take(8).Select(property => $"{property.Name}={property.Value}"));
    }

    [Theory(DisplayName = "RTU-55 a serial connection with a value that the form does not accept makes the file invalid, and is named")]
    [InlineData("/dev/ttyUSB0", "  ")]
    [InlineData("\"serialPort\": \"/dev/ttyUSB0\",", "")]
    [InlineData("9600", "9601")]
    [InlineData("9600", "\"9600\"")]
    [InlineData("\"none\"", "\"mark\"")]
    [InlineData("\"none\"", "\"None\"")]
    [InlineData("\"parity\": \"none\",", "")]
    [InlineData("\"stopBits\": 2", "\"stopBits\": 0")]
    [InlineData("\"stopBits\": 2", "\"stopBits\": 3")]
    [InlineData("\"stopBits\": 2,", "")]
    [InlineData("247", "248")]
    [InlineData("247", "0")]
    [InlineData("300", "99")]
    public async Task RefusesInvalidFile(string valid, string invalid)
    {
        Assert.Contains(valid, Good);
        Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(4, Good));

        Assert.Equal(new ProfileFileOutcome.InvalidProfile(2, "Meter"), await ReadAsync(4, $"{Good}, {Good.Replace(valid, invalid)}"));
    }

    [Theory(DisplayName = "RTU-54 a file of an earlier version gives TCP connections, and has no serial ones")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task ReadsEarlierVersions(int version)
    {
        var tcp = Good.Replace("\"rtu\"", "\"tcp\", \"host\": \"plc.local\", \"port\": 1502");

        var read = Assert.Single(Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(version, tcp)).Profiles);

        Assert.Equal(Profile("Meter", "plc.local", 1502, 247, 300).Settings, read.Settings);
        Assert.Equal(version == 3 ? 10 : 50, read.Reading.Grouping.LargestGap);
        Assert.Equal(new ProfileFileOutcome.InvalidProfile(1, "Meter"), await ReadAsync(version, Good));
    }

    private static ConnectionProfile Meter(string port = "/dev/ttyUSB0", int speed = 19200, SerialParity parity = SerialParity.Even, StopBits stop = StopBits.One, int unit = 1, int timeout = 1000) => new(
        ProfileId.New(),
        ProfileName.Create("Meter").Value!,
        RtuSettings.Create(new(SerialPortName.Create(port).Value!, BaudRate.Create(speed).Value!, parity, stop), UnitId.Create(unit).Value!, ResponseTimeout.Create(timeout).Value!).Value!);

    private async Task<IEnumerable<ConnectionProfile>> LoadAsync() =>
        Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token)).Profiles.OrderBy(profile => profile.Name.Value);

    private async Task<ProfileFileOutcome> ReadAsync(int version, string profiles)
    {
        await File.WriteAllTextAsync(FilePath, $$"""{ "format": "openmodbus-profiles", "version": {{version}}, "profiles": [{{profiles}}] }""", Token);
        return await _file.ReadAsync(FilePath, Token);
    }
}
