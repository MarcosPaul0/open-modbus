namespace OpenModbus.Architecture.Tests;

public sealed class LayerTests
{
    [Fact(DisplayName = "FOUND-03 Domain references no project and no package")]
    public void DomainReferencesNothing()
    {
        var domain = Repository.Evaluated["OpenModbus.Domain"];

        Assert.Empty(domain.ProjectReferences);
        Assert.Empty(domain.PackageReferences);
    }

    [Fact(DisplayName = "FOUND-04 Application references only Domain, and neither Avalonia nor FluentModbus")]
    public void ApplicationReferencesOnlyDomain()
    {
        var application = Repository.Evaluated["OpenModbus.Application"];

        Assert.Equal(["OpenModbus.Domain"], application.ProjectReferences);
        Assert.DoesNotContain(application.PackageReferences, package => IsFrom(package, "Avalonia") || IsFrom(package, "FluentModbus"));
    }

    [Fact(DisplayName = "FOUND-05 Infrastructure references only Application and Domain, and not Avalonia")]
    public void InfrastructureReferencesOnlyInnerLayers()
    {
        var infrastructure = Repository.Evaluated["OpenModbus.Infrastructure"];

        Assert.Equal(["OpenModbus.Application", "OpenModbus.Domain"], infrastructure.ProjectReferences);
        Assert.DoesNotContain(infrastructure.PackageReferences, package => IsFrom(package, "Avalonia"));
    }

    private static bool IsFrom(string package, string family) =>
        package.StartsWith(family, StringComparison.OrdinalIgnoreCase);
}
