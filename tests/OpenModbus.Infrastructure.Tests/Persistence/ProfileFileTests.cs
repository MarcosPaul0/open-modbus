using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class ProfileFileTests : StoreTestBase
{
    private const string Good = """{ "name": "Pump", "type": "tcp", "host": "plc.local", "port": 502, "unitId": 1, "timeoutMs": 1000 }""";

    private const string Level = """
        { "name": "Level", "description": "", "area": "holding-registers", "address": 1, "addressBase": 0, "interpretation": "uint16",
          "order": "ABCD", "scale": "1", "offset": "0", "unit": "", "observed": true }
        """;

    private readonly JsonProfileFile _file = new();

    private string FilePath => Path.Combine(Folder.Path, "profiles.json");

    [Fact(DisplayName = "PROF-39 exported profiles are read with the same names and settings")]
    public async Task RoundTrip()
    {
        var pump = Profile("Estação \"Nº 1\" 💧", "fe80::1", 65535, 0, 60000);
        var mill = Profile("Mill", "plc.local", 1, 255, 100);

        Assert.Null(await _file.WriteAsync(FilePath, [pump, mill], Token));

        var read = Assert.IsType<ProfileFileOutcome.Read>(await _file.ReadAsync(FilePath, Token));
        Assert.Equal([(pump.Name, pump.Settings), (mill.Name, mill.Settings)], read.Profiles.Select(profile => (profile.Name, profile.Settings)));
    }

    [Fact(DisplayName = "PROF-30 VAR-63 PLAN-53 the exported file is JSON with the number of its format version")]
    public async Task WritesFormat()
    {
        await _file.WriteAsync(FilePath, [Profile("Estação", "10.0.0.5", 1502, 7, 2500)], Token);

        var text = await File.ReadAllTextAsync(FilePath, Token);
        var root = JsonDocument.Parse(text).RootElement;
        Assert.Equal("openmodbus-profiles", root.GetProperty("format").GetString());
        Assert.Equal(5, root.GetProperty("version").GetInt32());
        var profile = Assert.Single(root.GetProperty("profiles").EnumerateArray());
        Assert.Equal(
            ["name=Estação", "type=tcp", "host=10.0.0.5", "port=1502", "unitId=7", "timeoutMs=2500", "intervalMs=1000", "grouped=True", "largestGap=50", "maxRegisters=125", "maxBits=2000", "variables=[]"],
            profile.EnumerateObject().SkipLast(2).Select(property => $"{property.Name}={property.Value}"));
        Assert.Equal(["communicationAlert", "alerts"], profile.EnumerateObject().TakeLast(2).Select(property => property.Name));
        Assert.Contains("Estação", text);
    }

    [Fact(DisplayName = "PROF-33 a failed export gives the reason, keeps the file that was there and leaves nothing else behind")]
    public async Task KeepsOldFile()
    {
        var missing = Path.Combine(Folder.Path, "missing", "profiles.json");
        Assert.Equal(StorageFailure.CannotOpen, await _file.WriteAsync(missing, [Profile("Pump")], Token));

        // A folder with the name of the file lets everything happen but the last step.
        Directory.CreateDirectory(FilePath);
        Assert.NotNull(await _file.WriteAsync(FilePath, [Profile("Pump")], Token));

        Assert.Equal([FilePath], Directory.GetFileSystemEntries(Folder.Path));
    }

    [Theory(DisplayName = "PROF-36 a file that OpenModbus did not export is refused")]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{ "version": 1, "profiles": [] }""")]
    [InlineData("""{ "format": "other", "version": 1, "profiles": [] }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "profiles": [] }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": "1", "profiles": [] }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 0, "profiles": [] }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1 }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": {} }""")]
    public async Task RefusesOtherFiles(string content) => Assert.IsType<ProfileFileOutcome.NotAProfileFile>(await ReadAsync(content));

    [Theory(DisplayName = "PROF-36 a file with a property name that is no text is refused")]
    [InlineData("""{ "\ud800aaaaaaaaaaaaaaaaaaaaaaaa": 1 }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{ "\ud800aaaaaaaaaaaaaaaaaaaaaaaa": 1 }] }""")]
    public async Task RefusesInvalidPropertyName(string content) => Assert.IsNotType<ProfileFileOutcome.Read>(await ReadAsync(content));

    [Fact(DisplayName = "PROF-36 a file larger than 100 MB is refused without being read")]
    public async Task RefusesHugeFile()
    {
        await using (var stream = File.Create(FilePath))
        {
            stream.SetLength(100_000_001);
        }

        Assert.IsType<ProfileFileOutcome.NotAProfileFile>(await _file.ReadAsync(FilePath, Token));
    }

    [Fact(DisplayName = "PROF-36 a newer version, an empty list and a missing file have different reasons")]
    public async Task TellsReasonsApart()
    {
        Assert.Equal(new ProfileFileOutcome.CannotOpen(StorageFailure.CannotOpen), await _file.ReadAsync(FilePath, Token));
        Assert.IsType<ProfileFileOutcome.NewerVersion>(await ReadAsync("""{ "format": "openmodbus-profiles", "version": 6, "items": 1 }"""));
        Assert.IsType<ProfileFileOutcome.NoProfile>(await ReadAsync("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [] }"""));
    }

    [Theory(DisplayName = "PROF-36 an invalid profile is named by its position, and by its name when it has one")]
    [InlineData("\"port\": 502", "\"port\": 0", "Pump")]
    [InlineData("\"port\": 502", "\"port\": \"502\"", "Pump")]
    [InlineData("\"port\": 502", "\"port\": 5.5", "Pump")]
    [InlineData("\"unitId\": 1,", "", "Pump")]
    [InlineData("\"unitId\": 1", "\"unitId\": 256", "Pump")]
    [InlineData("\"timeoutMs\": 1000", "\"timeoutMs\": 99", "Pump")]
    [InlineData("plc.local", " ", "Pump")]
    [InlineData("\"tcp\"", "\"rtu\"", "Pump")]
    [InlineData("\"Pump\"", "\" \"", null)]
    [InlineData("\"Pump\"", "7", null)]
    [InlineData("\"Pump\"", "\"\\ud83d\"", null)]
    public async Task NamesInvalidProfile(string valid, string invalid, string? name)
    {
        Assert.Contains(valid, Good);

        var outcome = await ReadAsync(FileWith(Good, Good.Replace(valid, invalid)));

        Assert.Equal(new ProfileFileOutcome.InvalidProfile(2, name), outcome);
    }

    [Fact(DisplayName = "PROF-36 something that is not a profile is invalid too, and an unknown property is not")]
    public async Task ChecksShape()
    {
        Assert.Equal(new ProfileFileOutcome.InvalidProfile(1, null), await ReadAsync(FileWith("7")));
        Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(FileWith(Good.Replace("{", "{ \"color\": 1,"))));
    }

    [Fact(DisplayName = "VAR-63 exported variables are read equal, whatever their interpretation, with IDs of their own")]
    public async Task KeepsVariables()
    {
        List<Variable> variables =
        [
            Variable("A coil", 65_535, "Tanque de água", ModbusArea.Coils, AddressBase.One, isObserved: false, new Interpretation.State()),
            Variable("A input", area: ModbusArea.DiscreteInputs, interpretation: new Interpretation.State()),
            Variable("B bit", area: ModbusArea.InputRegisters, interpretation: new Interpretation.Bit(BitNumber.Create(15).Value!)),
            .. from type in Enum.GetValues<NumberType>() from order in Enum.GetValues<RegisterOrder>() select Variable($"C {type} {order}", interpretation: new Interpretation.Number(type, order)),
            Variable("C scaled", interpretation: new Interpretation.Number(NumberType.Int16, Conversion: Conversion.Create(-0.0000000001m, 999_999_999.9999999999m).Value, Display: NumberDisplay.Create(10, "m³/h").Value)),
            Variable("D text", interpretation: new Interpretation.Text(TextLength.Create(125).Value!, SwapsBytes: true)),
            Variable("E text", interpretation: new Interpretation.Text(TextLength.Create(1).Value!, SwapsBytes: false)),
        ];
        var boiler = Profile("Boiler") with { Variables = variables };
        await _file.WriteAsync(FilePath, [boiler, Profile("Mill")], Token);

        var read = Assert.IsType<ProfileFileOutcome.Read>(await _file.ReadAsync(FilePath, Token)).Profiles;

        Assert.Empty(read[1].Variables);
        Assert.Equal(boiler.Variables.Select(WithoutId), read[0].Variables.Select(WithoutId));
        Assert.Empty(boiler.Variables.Select(variable => variable.Id).Intersect(read[0].Variables.Select(variable => variable.Id)));
    }

    [Fact(DisplayName = "VAR-63 a variable is written with what applies to its interpretation")]
    public async Task WritesVariable()
    {
        var level = Variable("Nível", 3, interpretation: new Interpretation.Number(NumberType.Int32, RegisterOrder.Cdab, Conversion.Create(0.1m, -5).Value, NumberDisplay.Create(1, "%").Value));
        var state = Variable("Open", 7, "Valve", ModbusArea.Coils, AddressBase.One, isObserved: false, new Interpretation.State());
        await _file.WriteAsync(FilePath, [Profile("Boiler") with { Variables = [level, state] }], Token);

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(FilePath, Token));
        var written = document.RootElement.GetProperty("profiles")[0].GetProperty("variables").EnumerateArray()
            .Select(variable => variable.EnumerateObject().Select(property => $"{property.Name}={property.Value}")).ToList();

        Assert.Equal(2, written.Count);
        Assert.Equal(
            ["name=Nível", "description=", "area=holding-registers", "address=3", "addressBase=0", "interpretation=int32", "order=CDAB", "scale=0.1", "offset=-5", "decimals=1", "unit=%", "observed=True"],
            written[0]);
        Assert.Equal(["name=Open", "description=Valve", "area=coils", "address=7", "addressBase=1", "interpretation=state", "observed=False"], written[1]);
    }

    [Fact(DisplayName = "VAR-64 a file of version 1 is read with no variable")]
    public async Task ReadsFirstVersion()
    {
        var read = Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(FileWith(Good, WithVariables(Level))));

        Assert.Equal(2, read.Profiles.Count);
        Assert.All(read.Profiles, profile => Assert.Empty(profile.Variables));
    }

    [Theory(DisplayName = "VAR-66 an invalid variable makes its connection invalid")]
    [InlineData("\"Level\"", "\" \"")]
    [InlineData("\"name\": \"Level\",", "")]
    [InlineData("\"description\": \"\"", "\"description\": 7")]
    [InlineData("holding-registers", "files")]
    [InlineData("holding-registers", "coils")]
    [InlineData("\"address\": 1", "\"address\": 65536")]
    [InlineData("\"address\": 1", "\"address\": \"1\"")]
    [InlineData("\"addressBase\": 0", "\"addressBase\": 2")]
    [InlineData("uint16", "int128")]
    [InlineData("uint16", "bit")]
    [InlineData("uint16", "text")]
    [InlineData("ABCD", "DBCA")]
    [InlineData("\"scale\": \"1\"", "\"scale\": \"0\"")]
    [InlineData("\"offset\": \"0\"", "\"offset\": \"x\"")]
    [InlineData("\"unit\": \"\"", "\"unit\": \"\", \"decimals\": 11")]
    [InlineData("\"unit\": \"\"", "\"unit\": \"\", \"decimals\": \"2\"")]
    [InlineData("\"observed\": true", "\"observed\": 1")]
    public async Task RefusesInvalidVariable(string valid, string invalid)
    {
        Assert.Contains(valid, Level);
        Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(SecondVersion(Good, WithVariables(Level))));

        var outcome = await ReadAsync(SecondVersion(Good, WithVariables(Level.Replace(valid, invalid))));

        Assert.Equal(new ProfileFileOutcome.InvalidProfile(2, "Pump"), outcome);
    }

    [Theory(DisplayName = "VAR-66 variables with the same name, in any case, or that are no list make the connection invalid")]
    [InlineData("[LEVEL, OTHER]")]
    [InlineData("[7]")]
    [InlineData("{}")]
    [InlineData("null")]
    public async Task RefusesInvalidList(string variables)
    {
        var list = variables.Replace("LEVEL", Level).Replace("OTHER", Level.Replace("\"Level\"", "\"LEVEL\""));

        var outcome = await ReadAsync(SecondVersion(Good.Replace("}", $", \"variables\": {list} }}")));

        Assert.Equal(new ProfileFileOutcome.InvalidProfile(1, "Pump"), outcome);
    }

    [Fact(DisplayName = "PLAN-53 the interval and the options of each connection, and the interval of each variable, are read equal")]
    public async Task KeepsReading()
    {
        var limited = Profile("Boiler") with
        {
            Reading = new(ReadInterval.Create(3_600_000).Value!, Grouping.Create(isOn: false, 0, 1, 2).Value!),
            Variables = [Variable("Fast", interval: 100), Variable("Plain")],
        };
        await _file.WriteAsync(FilePath, [limited, Profile("Mill")], Token);

        var read = Assert.IsType<ProfileFileOutcome.Read>(await _file.ReadAsync(FilePath, Token)).Profiles;

        Assert.Equal([limited.Reading, ReadingOptions.Default], read.Select(profile => profile.Reading));
        Assert.Equal([100, null], read[0].Variables.Select(variable => variable.Interval?.Value));
    }

    [Theory(DisplayName = "PLAN-54 a file of version 1 or 2 is read every 1000 ms and grouped, with blank intervals, whatever else it has")]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public async Task ReadsOlderVersions(int version, int variables)
    {
        var profile = WithVariables(Level.Replace("}", ", \"intervalMs\": 5000 }")).Replace("\"tcp\",", "\"tcp\", \"intervalMs\": 5, \"maxRegisters\": 0,");

        var read = Assert.Single(Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(OfVersion(version, profile))).Profiles);

        Assert.Equal(ReadingOptions.Default, read.Reading);
        Assert.Equal(variables, read.Variables.Count);
        Assert.All(read.Variables, variable => Assert.Null(variable.Interval));
    }

    [Theory(DisplayName = "PLAN-55 an interval or an option out of the accepted values, or missing, makes its connection invalid")]
    [InlineData("\"intervalMs\": 100", "\"intervalMs\": 99")]
    [InlineData("\"intervalMs\": 100", "\"intervalMs\": 3600001")]
    [InlineData("\"intervalMs\": 100", "\"intervalMs\": \"100\"")]
    [InlineData("\"intervalMs\": 100,", "")]
    [InlineData("\"grouped\": true", "\"grouped\": 1")]
    [InlineData("\"grouped\": true,", "")]
    [InlineData("\"largestGap\": 125", "\"largestGap\": 126")]
    [InlineData("\"largestGap\": 125", "\"largestGap\": -1")]
    [InlineData("\"largestGap\": 125,", "")]
    [InlineData("\"maxRegisters\": 2", "\"maxRegisters\": 0")]
    [InlineData("\"maxRegisters\": 2", "\"maxRegisters\": 126")]
    [InlineData("\"maxRegisters\": 2,", "")]
    [InlineData("\"maxBits\": 2000", "\"maxBits\": 2001")]
    [InlineData("\"maxBits\": 2000", "\"maxBits\": 1.5")]
    [InlineData("\"interval of variable\"", "\"intervalMs\": 99")]
    [InlineData("\"interval of variable\"", "\"intervalMs\": \"100\"")]
    [InlineData("\"interval of variable\"", "\"intervalMs\": null")]
    [InlineData("uint16", "uint64")]
    public async Task RefusesInvalidReading(string valid, string invalid)
    {
        const string Options = "\"intervalMs\": 100, \"grouped\": true, \"largestGap\": 125, \"maxRegisters\": 2, \"maxBits\": 2000,";
        var good = WithVariables(Level.Replace("uint16", "int32"), Level.Replace("\"Level\"", "\"Other\"").Replace("}", ", \"interval of variable\": 1 }"))
            .Replace("\"tcp\",", $"\"tcp\", {Options}");
        Assert.Contains(valid, good);
        Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(OfVersion(3, good)));

        var outcome = await ReadAsync(OfVersion(3, good, good.Replace(valid == "\"interval of variable\"" ? "\"interval of variable\": 1" : valid, invalid)));

        Assert.Equal(new ProfileFileOutcome.InvalidProfile(2, "Pump"), outcome);
    }

    private static Variable WithoutId(Variable variable) => Domain.Variables.Variable.Create(
        new(Guid.Empty), variable.Name, variable.Description, variable.Range.Area, variable.Range.Start, variable.Base, variable.Interpretation, variable.Interval, variable.IsObserved).Value!;

    private static string WithVariables(params string[] variables) => Good.Replace("}", $", \"variables\": [{string.Join(",", variables)}] }}");

    private static string SecondVersion(params string[] profiles) => OfVersion(2, profiles);

    private static string OfVersion(int version, params string[] profiles) => FileWith(profiles).Replace("\"version\": 1", $"\"version\": {version}");

    private static string FileWith(params string[] profiles) =>
        $$"""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{{string.Join(",", profiles)}}] }""";

    private async Task<ProfileFileOutcome> ReadAsync(string content)
    {
        await File.WriteAllTextAsync(FilePath, content, Token);
        return await _file.ReadAsync(FilePath, Token);
    }
}
