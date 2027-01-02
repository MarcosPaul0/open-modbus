using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;
using static OpenModbus.Domain.Tests.Alerts.AlertSamples;

namespace OpenModbus.Domain.Tests.Alerts;

public sealed class AlertRuleTests
{
    private static readonly Variable _pump = Coil("Pump");
    private static readonly Variable _valve = Coil("Valve", 1);

    [Fact(DisplayName = "ALERT-03 one variable may be in several conditions and in several alerts")]
    public void SharesVariable()
    {
        var (both, one) = (Alert("Both", Any(ToTrue(_pump), ToFalse(_pump))), Alert("One", All(ToTrue(_pump))));

        var profile = Profile(_pump).With(both).Value!.With(one).Value!;

        Assert.Equal([both, one], profile.Alerts);
        Assert.Equal([both, one], profile.AlertsOn(_pump.Id));
        Assert.Equal([_pump.Id], both.Variables);
    }

    [Fact(DisplayName = "ALERT-03 an alert is refused on a text, on a number where a state is expected, and on a variable of another connection")]
    public void RefusesOtherVariables()
    {
        var text = Register("Text", 5, new Interpretation.Text(TextLength.Create(1).Value!, SwapsBytes: false));
        var bit = Register("Bit", 6, new Interpretation.Bit(BitNumber.Create(3).Value!));
        var number = Register("Number", 7);
        var profile = Profile(text, bit, number);

        Assert.All([text, number, _pump], variable => Assert.Equal(InputError.ConditionMismatch, profile.With(Alert("Alert", All(ToTrue(variable)))).Error));
        Assert.True(profile.With(Alert("Alert", All(ToTrue(bit)))).IsValid);
    }

    [Fact(DisplayName = "ALERT-05 the name of an alert is its own in the connection, whatever the case, and it keeps it when it changes")]
    public void KeepsNamesApart()
    {
        var stored = Alert("Pump on", All(ToTrue(_pump)));
        var profile = Profile(_pump, _valve).With(stored).Value!;

        Assert.Equal(InputError.NameInUse, profile.With(Alert(" PUMP ON ", All(ToTrue(_valve)))).Error);

        var changed = AlertRule.Create(stored.Id, AlertName.Create("pump ON").Value!, Joining.All, [All(ToFalse(_pump))], AlertTiming.None, isEnabled: true).Value!;
        Assert.Equal([changed], profile.With(changed).Value!.Alerts);
        Assert.NotEqual(profile, profile.With(changed).Value);
    }

    [Fact(DisplayName = "ALERT-07 a variable that goes away takes each whole alert that uses it, and no other")]
    public void GoesWithVariable()
    {
        var (both, pump, valve) = (Alert("A", All(ToTrue(_pump), ToTrue(_valve))), Alert("B", All(ToTrue(_pump))), Alert("C", All(ToTrue(_valve))));
        var profile = Profile(_pump, _valve) with { Alerts = [both, pump, valve] };

        var without = profile.Without(_pump.Id);

        Assert.Equal([_valve], without.Variables);
        Assert.Equal([valve], without.Alerts);
        Assert.Equal([both, valve], profile.Without(pump.Id).Alerts);
    }

    [Fact(DisplayName = "ALERT-02 an alert has from 1 to 20 conditions, and no empty group")]
    public void LimitsConditions()
    {
        AlertCondition[] Many(int count) => [.. Enumerable.Repeat(ToTrue(_pump), count)];

        Assert.Equal(InputError.ConditionsOutOfRange, Create());
        Assert.Equal(InputError.ConditionsOutOfRange, Create(All(Many(1)), All()));
        Assert.Equal(InputError.ConditionsOutOfRange, Create(All(Many(20)), All(Many(1))));
        Assert.Null(Create(All(Many(1))));
        Assert.Null(Create(All(Many(10)), All(Many(10))));

        static InputError? Create(params ConditionGroup[] groups) => AlertRule.Create(AlertId.New(), AlertName.Create("Alert").Value!, Joining.All, groups, AlertTiming.None, isEnabled: true).Error;
    }

    [Fact(DisplayName = "ALERT-15 any change is accepted only as the single condition, on a state or a number and never on a text")]
    public void KeepsChangeAlone()
    {
        var (number, text) = (Register("Number", 7), Register("Text", 5, new Interpretation.Text(TextLength.Create(1).Value!, SwapsBytes: false)));

        Assert.Equal(InputError.AnyChangeNotAlone, Create(All(Changes(_pump), ToTrue(_valve))).Error);
        Assert.Equal(InputError.AnyChangeNotAlone, Create(All(ToTrue(_valve)), All(Changes(_pump))).Error);
        Assert.All([_pump, number], variable => Assert.True(Profile(variable).With(Create(All(Changes(variable))).Value!).IsValid));
        Assert.Equal(InputError.ConditionMismatch, Profile(text).With(Create(All(Changes(text))).Value!).Error);

        static Result<AlertRule> Create(params ConditionGroup[] groups) => AlertRule.Create(AlertId.New(), AlertName.Create("Alert").Value!, Joining.Any, groups, AlertTiming.None, isEnabled: true);
    }

    [Fact(DisplayName = "ALERT-27 ALERT-54 a silence makes another alert, which goes on with what the first one remembers, and any other change does not")]
    public void ComparesWithoutSilence()
    {
        var alert = Alert("Pump", All(ToTrue(_pump)));
        var silenced = alert.WithSilence(DateTimeOffset.UnixEpoch);

        Assert.NotEqual(alert, silenced);
        Assert.True(alert.EvaluatesTheSameAs(silenced));
        Assert.Equal(alert, silenced.WithSilence(null));
        Assert.False(alert.EvaluatesTheSameAs(silenced.WithEnabled(false)));

        var communication = CommunicationAlert.Default with { SilencedUntil = DateTimeOffset.UnixEpoch };
        Assert.True(communication.EvaluatesTheSameAs(CommunicationAlert.Default));
        Assert.False(communication.EvaluatesTheSameAs(CommunicationAlert.Default with { News = CommunicationNews.Loss }));
    }

    [Theory(DisplayName = "ALERT-05 each time goes from 0 to 86400 seconds")]
    [InlineData(0, 0, true)]
    [InlineData(86400, 86400, true)]
    [InlineData(-1, 0, false)]
    [InlineData(0, -1, false)]
    [InlineData(86401, 0, false)]
    [InlineData(0, 86401, false)]
    public void LimitsTimes(int inCondition, int between, bool isValid) => Assert.Equal(isValid, AlertTiming.Create(inCondition, between).IsValid);
}
