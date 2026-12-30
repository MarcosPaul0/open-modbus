namespace OpenModbus.Architecture.Tests;

public sealed class LayerRulesTests
{
    public static TheoryData<string> Layers =>
        [.. Repository.Projects("src").Select(path => Path.GetFileNameWithoutExtension(path))];

    [Theory(DisplayName = "GATE-14 each layer references only the projects that the architecture allows")]
    [MemberData(nameof(Layers))]
    public void LayersReferenceAllowedProjects(string layer) =>
        Violations.AssertNone(LayerRules.ProjectViolations(layer, Repository.Evaluated[layer].ProjectReferences));

    [Theory(DisplayName = "GATE-14 a project reference that is not allowed is named with its layer")]
    [InlineData("OpenModbus.Domain", "OpenModbus.Application")]
    [InlineData("OpenModbus.Application", "OpenModbus.Infrastructure")]
    [InlineData("OpenModbus.Application", "OpenModbus.Desktop")]
    [InlineData("OpenModbus.Infrastructure", "OpenModbus.Desktop")]
    [InlineData("OpenModbus.Desktop", "OpenModbus.Simulator")]
    public void ForbiddenProjectIsNamed(string layer, string reference) =>
        Assert.Equal([$"{layer} -> {reference}"], LayerRules.ProjectViolations(layer, [reference]));

    [Theory(DisplayName = "GATE-15 the inner layers reference only the packages that they are allowed")]
    [MemberData(nameof(Layers))]
    public void LayersReferenceAllowedPackages(string layer) =>
        Violations.AssertNone(LayerRules.PackageViolations(layer, Repository.Evaluated[layer].PackageReferences));

    [Theory(DisplayName = "GATE-15 a package that Application may not reference is named")]
    [InlineData("Microsoft.Data.Sqlite")]
    [InlineData("Microsoft.Extensions.DependencyInjection")]
    public void ForbiddenPackageIsNamed(string package) =>
        Assert.Equal(
            [$"OpenModbus.Application -> {package}"],
            LayerRules.PackageViolations("OpenModbus.Application", ["Microsoft.Extensions.DependencyInjection.Abstractions", package]));
}
