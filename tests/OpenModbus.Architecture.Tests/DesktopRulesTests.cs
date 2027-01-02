namespace OpenModbus.Architecture.Tests;

public sealed class DesktopRulesTests
{
    private static readonly DesktopRules _product = new("OpenModbus");
    private static readonly DesktopRules _samples = new("Samples");
    private static readonly Lazy<IReadOnlyList<Dependency>> _sampleDependencies =
        new(() => DesktopRules.CompiledDependencies(typeof(DesktopRulesTests).Assembly));

    [Fact(DisplayName = "FOUND-06 GATE-16 only the composition root of Desktop uses Infrastructure")]
    public void DesktopKeepsInfrastructureInCompositionRoot()
    {
        var dependencies = ProductDependencies();

        // Proves that the scan sees Desktop's code: the composition root does use Infrastructure.
        Assert.Contains(dependencies, d =>
            d.Origin == "OpenModbus.Desktop.Composition.CompositionRoot"
            && d.Target == "OpenModbus.Infrastructure.DependencyInjection");
        Violations.AssertNone(_product.InfrastructureViolations(dependencies));
    }

    [Fact(DisplayName = "FOUND-06 GATE-16 a type outside the composition root that uses Infrastructure is named")]
    public void InfrastructureUseIsNamed()
    {
        var violations = _samples.InfrastructureViolations(_sampleDependencies.Value).ToList();

        Assert.Contains("Samples.Desktop.Shell.UsesInfrastructure -> Samples.Infrastructure.Database", violations);
        Assert.Contains(violations, v => v.StartsWith("Samples.Desktop.Shell.UsesInfrastructureInLambda", StringComparison.Ordinal));
        Assert.DoesNotContain(violations, v => v.Contains("Allowed", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "FOUND-06 the failure shows a long type name in full")]
    public void FailureShowsFullName()
    {
        const string Violation = "OpenModbus.Desktop.Screens.Connections.Components.SerialPortSelect -> OpenModbus.Infrastructure.Modbus.SerialPorts";

        var failure = Assert.ThrowsAny<Exception>(() => Violations.AssertNone([Violation]));

        Assert.Contains(Violation, failure.Message);
    }

    [Fact(DisplayName = "FOUND-07 Desktop follows the interface folder rules")]
    public void DesktopFollowsFolderRules() => Violations.AssertNone(_product.FolderViolations(ProductDependencies()));

    [Fact(DisplayName = "FOUND-07 each type that breaks an interface folder rule is named, and only those")]
    public void FolderViolationsAreNamed()
    {
        string[] expected =
        [
            "Samples.Desktop.Components.Shared.SharedUsesScreen -> Samples.Desktop.Screens.Alerts.AlertsView",
            "Samples.Desktop.Components.Ui.UiUsesDomain -> Samples.Domain.Variable",
            "Samples.Desktop.Components.Ui.UiUsesShared -> Samples.Desktop.Components.Shared.AllowedShared",
            "Samples.Desktop.Screens.Variables.ScreenUsesOtherScreen -> Samples.Desktop.Screens.Alerts.Components.AlertForm",
        ];

        Assert.Equal(expected, _samples.FolderViolations(_sampleDependencies.Value).Order(StringComparer.Ordinal));
    }

    [Theory(DisplayName = "FOUND-07 a XAML file that breaks an interface folder rule is named")]
    [InlineData("Components/Ui/Card/Card.axaml", "using:Samples.Desktop.Components.Shared", true)]
    [InlineData("Components/Ui/Card/Card.axaml", "clr-namespace:Samples.Domain;assembly=Samples.Domain", true)]
    [InlineData("Components/Ui/Card/Card.axaml", "using:Samples.Desktop.Components.Ui", false)]
    [InlineData("Components/Shared/QualityBadge/QualityBadge.axaml", "avares://Samples.Desktop/Screens/Alerts/AlertsView.axaml", true)]
    [InlineData("Screens/Variables/VariablesView.axaml", "using:Samples.Desktop.Screens.Alerts.Components", true)]
    [InlineData("Screens/Alerts/AlertsView.axaml", "using:Samples.Desktop.Screens.Alerts.Components", false)]
    public void XamlViolationsAreNamed(string file, string reference, bool isViolation)
    {
        var violations = _samples.FolderViolations(_samples.XamlDependencies(file, $"<Panel xmlns:x=\"{reference}\" />")).ToList();

        Assert.Equal(isViolation, violations.Count == 1 && violations[0].Contains(file.Replace('/', '.'), StringComparison.Ordinal));
        Assert.Equal(isViolation ? 1 : 0, violations.Count);
    }

    private static List<Dependency> ProductDependencies()
    {
        var folder = Path.Combine(Repository.Root, "src", "OpenModbus.Desktop");
        var xaml = Repository.SourceFiles("src/OpenModbus.Desktop", "*.axaml").SelectMany(path =>
            _product.XamlDependencies(Path.GetRelativePath(folder, path).Replace('\\', '/'), File.ReadAllText(path)));
        return [.. DesktopRules.CompiledDependencies(System.Reflection.Assembly.Load("OpenModbus.Desktop")), .. xaml];
    }
}
