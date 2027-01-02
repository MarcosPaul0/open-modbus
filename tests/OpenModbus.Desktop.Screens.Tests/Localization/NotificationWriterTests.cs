using Microsoft.Extensions.Time.Testing;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Tests.Localization;

public sealed class NotificationWriterTests
{
    private static readonly TcpSettings _server = new(new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(250).Value!);
    private static readonly NumberDisplay _bar = NumberDisplay.Create(1, "bar").Value!;

    [Theory(DisplayName = "BACK-01 a notification has the name of the alert, the connection, the values that met a condition and the local time, in the language of the application")]
    [InlineData(Language.English, "Boiler 1 · Pressure = 8.5 bar at 14:03:22")]
    [InlineData(Language.BrazilianPortuguese, "Boiler 1 · Pressure = 8,5 bar às 14:03:22")]
    public void TellsValue(Language language, string body)
    {
        var alert = Triggered(Condition("Pressure", 8.5m, true), Condition("Level", 1, false), Condition("Flow", null, null));

        Assert.Equal(new("High pressure", body, IsAlert: true), Write(alert, language));
    }

    [Theory(DisplayName = "BACK-02 above three variables the others are only counted, each variable once and in the order of the alert")]
    [InlineData(3, "Boiler 1 · V1 = 1.0 bar, V2 = 2.0 bar, V3 = 3.0 bar at 14:03:22")]
    [InlineData(5, "Boiler 1 · V1 = 1.0 bar, V2 = 2.0 bar, V3 = 3.0 bar and 2 more at 14:03:22")]
    public void NamesThree(int variables, string body)
    {
        var conditions = Enumerable.Range(1, variables).Select(number => Condition($"V{number}", number, true));

        Assert.Equal(body, Write(Triggered([Condition("V1", 1, true), .. conditions]), Language.English).Body);
    }

    [Theory(DisplayName = "BACK-03 a loss and a return have their own title, with the connection, the reason of the drop and the local time")]
    [InlineData(Language.English, "Communication lost", "Communication restored", "Boiler 1 · The device did not answer within 250 ms at 14:03:22")]
    [InlineData(Language.BrazilianPortuguese, "Comunicação perdida", "Comunicação restabelecida", "Boiler 1 · O dispositivo não respondeu em 250 ms às 14:03:22")]
    public void TellsCommunication(Language language, string loss, string back, string body)
    {
        Assert.Equal(new(loss, body, IsAlert: true), Write(Event(null, new AlertCause.Loss(ConnectionFailure.ResponseTimeout, _server, TimeSpan.Zero)), language));
        Assert.Equal(new(back, body, IsAlert: true), Write(Event(null, new AlertCause.Return(ConnectionFailure.ResponseTimeout, _server, TimeSpan.Zero)), language));
    }

    [Fact(DisplayName = "BACK-15 the characters of markup in a name stay as they were typed")]
    public void KeepsMarkup()
    {
        var written = Write(Event("<b>A</b>", new AlertCause.Conditions(Joining.All, [new(Joining.All, [Condition("P & <i>Q</i>", 1, true)])])), Language.English);

        Assert.Equal(("<b>A</b>", "Boiler 1 · P & <i>Q</i> = 1.0 bar at 14:03:22"), (written.Title, written.Body));
    }

    [Theory(DisplayName = "BACK-06 the summary counts the others and tells where they are, in the language of the application")]
    [InlineData(Language.English, "12 other alerts triggered", "See them in Alerts")]
    [InlineData(Language.BrazilianPortuguese, "Outros 12 alertas dispararam", "Veja em Alertas")]
    public void CountsOthers(Language language, string title, string body) =>
        Assert.Equal(new(title, body, IsAlert: true), new NotificationWriter(new(language), TimeProvider.System).WriteOthers(12));

    private static Application.Notifications.Notification Write(AlertEvent alert, Language language)
    {
        var time = new FakeTimeProvider();
        time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(-3), "test", "test"));
        return new NotificationWriter(new(language), time).Write(alert);
    }

    private static AlertEvent Triggered(params ConditionSnapshot[] conditions) => Event("High pressure", new AlertCause.Conditions(Joining.Any, [new(Joining.Any, conditions)]));

    private static AlertEvent Event(string? name, AlertCause cause) => new(new(2027, 1, 1, 17, 3, 22, TimeSpan.Zero), name, "Boiler 1", Delivery.Notified, cause);

    private static ConditionSnapshot Condition(string variable, decimal? value, bool? isTrue) =>
        new(variable, Comparison.Create(ComparisonKind.Greater, 0, null, 0).Value!, value is { } number ? new VariableValue.Exact(number) : null, _bar, isTrue);
}
