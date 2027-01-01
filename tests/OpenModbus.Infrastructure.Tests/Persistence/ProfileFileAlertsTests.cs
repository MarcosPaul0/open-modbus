using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class ProfileFileAlertsTests : StoreTestBase
{
    private const string Communication = """ "communicationAlert": { "news": "loss", "secondsInCondition": 5, "secondsBetween": 60, "enabled": true } """;

    private const string Risk = """
        { "name": "Risk", "joinedBy": "any", "secondsInCondition": 1, "secondsBetween": 2, "enabled": true, "groups": [
          { "joinedBy": "all", "conditions": [{ "variable": "Pump", "comparison": "changes-to-true" }, { "variable": "Level", "comparison": "outside", "low": "10", "high": "20", "hysteresis": "5" }] }] }
        """;

    private readonly JsonProfileFile _file = new();
    private readonly Variable _pump = Variable("Pump", 1, area: ModbusArea.Coils, interpretation: new Interpretation.State());
    private readonly Variable _level = Variable("Level", 7);

    private string FilePath => Path.Combine(Folder.Path, "profiles.json");

    [Fact(DisplayName = "ALERT-73 exported alerts are read equal, on the variables of the file, with IDs of their own and without the silence")]
    public async Task KeepsAlerts()
    {
        var until = DateTimeOffset.UnixEpoch;
        var boiler = Profile("Boiler") with
        {
            Variables = [_pump, _level],
            Alerts =
            [
                Alert("Bomba \"1\"", AlertTiming.Create(10, 86400).Value!, isEnabled: false, new(Joining.All, [new(_pump.Id, new Comparison.OfState(ComparisonKind.ChangesToFalse)), Than(ComparisonKind.Greater, 80.0000000001m, null, 2)]), new(Joining.Any, [Than(ComparisonKind.Inside, -1E+27m, 0.5m, 0)])).WithSilence(until),
                Alert("Change", AlertTiming.None, isEnabled: true, new ConditionGroup(Joining.Any, [new(_level.Id, new Comparison.OfChange())])),
            ],
            Communication = new CommunicationAlert(CommunicationNews.Return, AlertTiming.Create(3, 4).Value!, IsEnabled: false) { SilencedUntil = until },
        };
        Assert.Null(await _file.WriteAsync(FilePath, [boiler, Profile("Mill")], Token));

        var read = Assert.IsType<ProfileFileOutcome.Read>(await _file.ReadAsync(FilePath, Token)).Profiles;

        // The same alerts, with the variables of the file in the place of the ones that it came from.
        var ids = boiler.Variables.Zip(read[0].Variables).ToDictionary(pair => pair.First.Id, pair => pair.Second.Id);
        Assert.Equal(boiler.Alerts.Select(alert => Shape(alert.CopyTo(ids))), read[0].Alerts.Select(Shape));
        Assert.Empty(boiler.Alerts.Select(alert => alert.Id).Intersect(read[0].Alerts.Select(alert => alert.Id)));
        Assert.Equal(boiler.Communication with { SilencedUntil = null }, read[0].Communication);
        Assert.Empty(read[1].Alerts);
        Assert.Equal(CommunicationAlert.Default, read[1].Communication);
    }

    [Fact(DisplayName = "ALERT-73 the file has format version 5, its conditions name their variables, and it tells no silence")]
    public async Task WritesFormat()
    {
        var alert = Alert("Risk", AlertTiming.None, isEnabled: true, new(Joining.All, [new(_pump.Id, new Comparison.OfState(ComparisonKind.ChangesToTrue)), Than(ComparisonKind.Greater, 80, null, 2)]), new(Joining.Any, [Than(ComparisonKind.Outside, 10, 20, 0)]));
        await _file.WriteAsync(FilePath, [Profile("Boiler") with { Variables = [_pump, _level], Alerts = [alert.WithSilence(DateTimeOffset.UnixEpoch)], Communication = CommunicationAlert.Default with { SilencedUntil = DateTimeOffset.UnixEpoch } }], Token);

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(FilePath, Token));
        Assert.Equal(5, document.RootElement.GetProperty("version").GetInt32());
        var profile = document.RootElement.GetProperty("profiles")[0];
        Assert.Equal("""{"news":"both","secondsInCondition":0,"secondsBetween":0,"enabled":true}""", Compact(profile.GetProperty("communicationAlert")));
        Assert.Equal(
            """[{"name":"Risk","joinedBy":"any","secondsInCondition":0,"secondsBetween":0,"enabled":true,"groups":[{"joinedBy":"all","conditions":[{"variable":"Pump","comparison":"changes-to-true"},{"variable":"Level","comparison":"greater","low":"80","hysteresis":"2"}]},{"joinedBy":"any","conditions":[{"variable":"Level","comparison":"outside","low":"10","high":"20","hysteresis":"0"}]}]}]""",
            Compact(profile.GetProperty("alerts")));
    }

    [Theory(DisplayName = "ALERT-74 a connection of format version 1, 2, 3 or 4 has only the initial communication alert, whatever else the file has")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task ReadsOlderVersions(int version)
    {
        var read = Assert.Single(Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(version, $"{Communication}, \"alerts\": 7")).Profiles);

        Assert.Empty(read.Alerts);
        Assert.Equal(CommunicationAlert.Default, read.Communication);
    }

    [Fact(DisplayName = "ALERT-73 a file of version 5 without alerts has none, and the initial communication alert")]
    public async Task ReadsWithoutAlerts()
    {
        var read = Assert.Single(Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(5, "\"color\": 1")).Profiles);

        Assert.Empty(read.Alerts);
        Assert.Equal(CommunicationAlert.Default, read.Communication);
    }

    [Theory(DisplayName = "ALERT-75 an alert with an unknown variable or a value that the form does not accept makes its connection invalid, and nothing is read")]
    [InlineData("\"Risk\"", "\" \"")]
    [InlineData("\"name\": \"Risk\",", "")]
    [InlineData("\"any\"", "\"xor\"")]
    [InlineData("\"joinedBy\": \"all\",", "")]
    [InlineData("\"secondsInCondition\": 1", "\"secondsInCondition\": 86401")]
    [InlineData("\"secondsInCondition\": 1,", "")]
    [InlineData("\"secondsBetween\": 2", "\"secondsBetween\": -1")]
    [InlineData("\"secondsBetween\": 2", "\"secondsBetween\": 1.5")]
    [InlineData("\"secondsBetween\": 2", "\"secondsBetween\": \"2\"")]
    [InlineData("\"enabled\": true, \"groups\"", "\"enabled\": 1, \"groups\"")]
    [InlineData("\"variable\": \"Pump\"", "\"variable\": \"Fan\"")]
    [InlineData("\"variable\": \"Pump\"", "\"variable\": \"Level\"")]
    [InlineData("\"variable\": \"Level\"", "\"variable\": \"Pump\"")]
    [InlineData("\"variable\": \"Level\"", "\"variable\": \"Text\"")]
    [InlineData("\"variable\": \"Pump\", ", "")]
    [InlineData("changes-to-true", "close-to")]
    [InlineData("changes-to-true", "any-change")]
    [InlineData("changes-to-true", "greater")]
    [InlineData("\"low\": \"10\"", "\"low\": \"x\"")]
    [InlineData("\"low\": \"10\"", "\"low\": 10")]
    [InlineData("\"low\": \"10\"", "\"low\": \"20\"")]
    [InlineData("\"low\": \"10\"", "\"low\": \"-1000000000000000000000000001\"")]
    [InlineData("\"high\": \"20\", ", "")]
    [InlineData("\"hysteresis\": \"5\"", "\"hysteresis\": \"5.1\"")]
    [InlineData("\"hysteresis\": \"5\"", "\"hysteresis\": \"-1\"")]
    [InlineData("\"news\": \"loss\"", "\"news\": \"none\"")]
    [InlineData("\"secondsBetween\": 60", "\"secondsBetween\": 86401")]
    [InlineData("{ \"news\": \"loss\", \"secondsInCondition\": 5, \"secondsBetween\": 60, \"enabled\": true }", "null")]
    public async Task RefusesInvalidAlert(string valid, string invalid)
    {
        var good = $"{Communication}, \"alerts\": [{Risk}]";
        Assert.Contains(valid, good);
        Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(5, good));

        Assert.Equal(new ProfileFileOutcome.InvalidProfile(2, "Boiler"), await ReadAsync(5, good, good.Replace(valid, invalid)));
    }

    [Theory(DisplayName = "ALERT-75 alerts with one name in any case, without a condition, with more than 20, or that are no list make the connection invalid")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[7]")]
    [InlineData("[RISK, OTHER]")]
    [InlineData("""[{ "name": "A", "joinedBy": "all", "secondsInCondition": 0, "secondsBetween": 0, "enabled": true }]""")]
    [InlineData("""[{ "name": "A", "joinedBy": "all", "secondsInCondition": 0, "secondsBetween": 0, "enabled": true, "groups": [] }]""")]
    [InlineData("""[{ "name": "A", "joinedBy": "all", "secondsInCondition": 0, "secondsBetween": 0, "enabled": true, "groups": [{ "joinedBy": "all", "conditions": [] }] }]""")]
    [InlineData("""[{ "name": "A", "joinedBy": "all", "secondsInCondition": 0, "secondsBetween": 0, "enabled": true, "groups": [{ "joinedBy": "all", "conditions": [MANY] }] }]""")]
    public async Task RefusesInvalidList(string alerts)
    {
        var many = string.Join(",", Enumerable.Repeat("""{ "variable": "Pump", "comparison": "changes-to-true" }""", AlertRule.MaxConditions + 1));
        var list = alerts.Replace("RISK", Risk).Replace("OTHER", Risk.Replace("\"Risk\"", "\"RISK\"")).Replace("MANY", many);

        Assert.Equal(new ProfileFileOutcome.InvalidProfile(1, "Boiler"), await ReadAsync(5, $"\"alerts\": {list}"));
    }

    /// <param name="alerts">The properties about alerts of each connection, which has the variables Pump, Level and Text.</param>
    private async Task<ProfileFileOutcome> ReadAsync(int version, params string[] alerts)
    {
        var text = Variable("Text", 9, interpretation: new Interpretation.Text(TextLength.Create(1).Value!, SwapsBytes: false));
        await _file.WriteAsync(FilePath, [Profile("Boiler") with { Variables = [_pump, _level, text] }], Token);
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(FilePath, Token));
        var kept = string.Join(",", document.RootElement.GetProperty("profiles")[0].EnumerateObject().SkipLast(2).Select(property => property.ToString()));
        var profiles = string.Join(",", alerts.Select(more => $"{{ {kept}, {more} }}"));
        await File.WriteAllTextAsync(FilePath, $$"""{ "format": "openmodbus-profiles", "version": {{version}}, "profiles": [{{profiles}}] }""", Token);
        return await _file.ReadAsync(FilePath, Token);
    }

    private static string Compact(JsonElement element) => JsonSerializer.Serialize(element);

    private static (string, Joining, AlertTiming, bool, DateTimeOffset?, string) Shape(AlertRule alert) =>
        (alert.Name.Value, alert.Joined, alert.Timing, alert.IsEnabled, alert.SilencedUntil, string.Join("|", alert.Groups.Select(group => $"{group.Joined}: {string.Join(", ", group.Conditions)}")));

    private AlertCondition Than(ComparisonKind kind, decimal low, decimal? high, decimal hysteresis) => new(_level.Id, Comparison.Create(kind, low, high, hysteresis).Value!);

    private static AlertRule Alert(string name, AlertTiming timing, bool isEnabled, params ConditionGroup[] groups) =>
        AlertRule.Create(AlertId.New(), AlertName.Create(name).Value!, Joining.Any, groups, timing, isEnabled).Value!;
}
