using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;
using static OpenModbus.Domain.Tests.Alerts.AlertSamples;

namespace OpenModbus.Domain.Tests.Alerts;

public sealed class ComparisonTests
{
    private static readonly Variable _level = Register("Level");

    public static TheoryData<ComparisonKind> NumericKinds => [.. Enum.GetValues<ComparisonKind>().Where(kind => kind.IsOfNumber())];

    [Theory(DisplayName = "ALERT-10 Greater and Less are false at the limit, Inside is true at both limits and Outside is false at both")]
    [InlineData(ComparisonKind.Greater, "9.9", false)]
    [InlineData(ComparisonKind.Greater, "10", false)]
    [InlineData(ComparisonKind.Greater, "10.1", true)]
    [InlineData(ComparisonKind.Less, "9.9", true)]
    [InlineData(ComparisonKind.Less, "10", false)]
    [InlineData(ComparisonKind.Less, "10.1", false)]
    [InlineData(ComparisonKind.Inside, "9.9", false)]
    [InlineData(ComparisonKind.Inside, "10", true)]
    [InlineData(ComparisonKind.Inside, "15", true)]
    [InlineData(ComparisonKind.Inside, "20", true)]
    [InlineData(ComparisonKind.Inside, "20.1", false)]
    [InlineData(ComparisonKind.Outside, "9.9", true)]
    [InlineData(ComparisonKind.Outside, "10", false)]
    [InlineData(ComparisonKind.Outside, "15", false)]
    [InlineData(ComparisonKind.Outside, "20", false)]
    [InlineData(ComparisonKind.Outside, "20.1", true)]
    public void HoldsAtLimits(ComparisonKind kind, string value, bool expected) =>
        Assert.Equal(expected, Results(Than(_level, kind, 10, 20), Number(Parse(value))).Single());

    [Theory(DisplayName = "ALERT-11 Equal compares the number as the list shows it")]
    [InlineData("10.04", 1, true)]
    [InlineData("10.05", 1, false)]
    [InlineData("9.95", 1, true)]
    [InlineData("10.04", null, false)]
    [InlineData("10", null, true)]
    [InlineData("10.4", 0, true)]
    public void EqualsAsShown(string value, int? decimals, bool expected) =>
        Assert.Equal(expected, Results(Than(_level, ComparisonKind.Equal, 10), Number(Parse(value), decimals)).Single());

    [Theory(DisplayName = "ALERT-12 the other comparisons use every digit of the value, whatever the decimals shown")]
    [InlineData(ComparisonKind.Greater, "80.04", true)]
    [InlineData(ComparisonKind.Less, "79.96", true)]
    [InlineData(ComparisonKind.Inside, "79.96", false)]
    [InlineData(ComparisonKind.Outside, "79.96", true)]
    public void UsesEveryDigit(ComparisonKind kind, string value, bool expected) =>
        Assert.Equal(expected, Results(Than(_level, kind, 80, 90), Number(Parse(value), decimals: 1)).Single());

    [Theory(DisplayName = "ALERT-13 NaN and the infinities meet no numeric condition, also one that was true")]
    [MemberData(nameof(NumericKinds))]
    public void RefusesNotFinite(ComparisonKind kind)
    {
        var condition = Than(_level, kind, 10, 20, hysteresis: 1);

        Assert.All([double.NaN, double.PositiveInfinity, double.NegativeInfinity], number =>
            Assert.Equal([true, false], Results(condition, Number(kind switch { ComparisonKind.Less or ComparisonKind.Outside => 5, ComparisonKind.Greater => 30, _ => 10 }), new(new VariableValue.NotFinite(number), null))));
    }

    [Theory(DisplayName = "ALERT-10 a number too large or too small for a decimal is compared too")]
    [InlineData(ComparisonKind.Greater, 1E+30, true)]
    [InlineData(ComparisonKind.Greater, -1E+30, false)]
    [InlineData(ComparisonKind.Less, -1E+30, true)]
    [InlineData(ComparisonKind.Outside, 1E+30, true)]
    [InlineData(ComparisonKind.Inside, 1E+30, false)]
    [InlineData(ComparisonKind.Inside, 1E-30, true)]
    [InlineData(ComparisonKind.Equal, 1E-30, false)]
    public void ComparesExtremes(ComparisonKind kind, double value, bool expected) =>
        Assert.Equal(expected, Results(Than(_level, kind, 0, 20), new CurrentValue(new VariableValue.Approximate(value), null)).Single());

    [Fact(DisplayName = "ALERT-11 a very small number is equal to the zero that the list shows")]
    public void RoundsExtremes() => Assert.Equal(
        [true],
        Results(Than(_level, ComparisonKind.Equal, 0), new CurrentValue(new VariableValue.Approximate(1E-30), NumberDisplay.Create(2, "").Value)));

    [Fact(DisplayName = "ALERT-16 above 80 with hysteresis 2, the values 81, 79, 81, 78 and 81 trigger twice")]
    public void KeepsWithinHysteresis()
    {
        var watch = new AlertWatch(Alert("Hot", All(Than(_level, ComparisonKind.Greater, 80, hysteresis: 2))));

        Assert.Equal([true, false, false, false, true], new[] { 81, 79, 81, 78, 81 }.Select(value => watch.Look(_ => Number(value), default)).ToList());
    }

    [Theory(DisplayName = "ALERT-16 each comparison that is true ends only beyond its hysteresis, and starts again at its limit")]
    [InlineData(ComparisonKind.Greater, new[] { 10.1, 8.1, 8, 9, 10, 10.1 }, new[] { true, true, false, false, false, true })]
    [InlineData(ComparisonKind.Less, new[] { 9.9, 11.9, 12, 11, 10, 9.9 }, new[] { true, true, false, false, false, true })]
    [InlineData(ComparisonKind.Equal, new[] { 10, 12, 8, 12.1, 11, 10 }, new[] { true, true, true, false, false, true })]
    [InlineData(ComparisonKind.Inside, new[] { 10, 8, 22, 22.1, 21, 20 }, new[] { true, true, true, false, false, true })]
    [InlineData(ComparisonKind.Inside, new[] { 10, 7.9, 9, 10 }, new[] { true, false, false, true })]
    [InlineData(ComparisonKind.Outside, new[] { 9, 11.9, 12, 11, 9.9 }, new[] { true, true, false, false, true })]
    [InlineData(ComparisonKind.Outside, new[] { 21, 18.1, 18, 19, 20.1 }, new[] { true, true, false, false, true })]
    public void EndsBeyondHysteresis(ComparisonKind kind, double[] values, bool[] expected) =>
        Assert.Equal(expected, Results(Than(_level, kind, 10, 20, hysteresis: 2), [.. values.Select(value => Number((decimal)value))]));

    [Theory(DisplayName = "ALERT-05 ALERT-17 limits and a hysteresis that make no sense are refused")]
    [InlineData(ComparisonKind.Greater, null, null, "0", InputError.LimitInvalid)]
    [InlineData(ComparisonKind.Inside, "1", null, "0", InputError.LimitInvalid)]
    [InlineData(ComparisonKind.Less, "1000000000000000000000000001", null, "0", InputError.LimitInvalid)]
    [InlineData(ComparisonKind.Less, "-1000000000000000000000000001", null, "0", InputError.LimitInvalid)]
    [InlineData(ComparisonKind.Inside, "2", "2", "0", InputError.LimitsReversed)]
    [InlineData(ComparisonKind.Outside, "3", "2", "0", InputError.LimitsReversed)]
    [InlineData(ComparisonKind.Equal, "1", null, "-0.1", InputError.HysteresisInvalid)]
    [InlineData(ComparisonKind.Equal, "1", null, null, InputError.HysteresisInvalid)]
    [InlineData(ComparisonKind.Greater, "1", null, "1000000000000000000000000001", InputError.HysteresisInvalid)]
    [InlineData(ComparisonKind.Outside, "10", "20", "5.1", InputError.HysteresisInvalid)]
    [InlineData(ComparisonKind.Outside, "10", "20", "5", null)]
    [InlineData(ComparisonKind.Inside, "10", "20", "50", null)]
    [InlineData(ComparisonKind.Greater, "1000000000000000000000000000", null, "1000000000000000000000000000", null)]
    public void RefusesNonsense(ComparisonKind kind, string? low, string? high, string? hysteresis, InputError? expected) =>
        Assert.Equal(expected, Comparison.Create(kind, Limit(low), Limit(high), Limit(hysteresis)).Error);

    [Fact(DisplayName = "ALERT-08 a variable cannot become another kind of value while an alert compares it, and may change in any other way")]
    public void KeepsKindInUse()
    {
        var (hot, wet) = (Alert("Hot", All(Than(_level, ComparisonKind.Greater, 80))), Alert("Wet", All(Than(_level, ComparisonKind.Less, 5))));
        var free = Register("Free", 9);
        var profile = Profile(_level, free) with { Alerts = [hot, wet] };

        Assert.All([new Interpretation.Text(TextLength.Create(1).Value!, SwapsBytes: false), (Interpretation)new Interpretation.Bit(BitNumber.Create(0).Value!)], interpretation =>
        {
            Assert.Equal(InputError.UsedByAlerts, profile.With(As(_level, interpretation)).Error);
            Assert.Equal([hot, wet], profile.AlertsAgainst(As(_level, interpretation)));
            Assert.True(profile.With(As(free, interpretation)).IsValid);
        });
        Assert.Equal([hot, wet], profile.With(As(_level, new Interpretation.Number(NumberType.Int32))).Value!.Alerts);
    }

    private static Variable As(Variable variable, Interpretation interpretation) => Variable.Create(
        variable.Id, variable.Name, variable.Description, variable.Range.Area, variable.Range.Start, variable.Base, interpretation, null, isObserved: true).Value!;

    private static decimal? Limit(string? text) => text is null ? null : Parse(text);

    private static decimal Parse(string text) => decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>What the condition gives for each value, one after the other.</summary>
    private static List<bool> Results(AlertCondition condition, params CurrentValue[] values)
    {
        var watch = new AlertWatch(Alert("Alert", All(condition)));
        return [.. values.Select(value =>
        {
            watch.Look(_ => value, default);
            return watch.Results[0][0].IsTrue!.Value;
        })];
    }
}
