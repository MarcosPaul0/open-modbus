using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Desktop.Composition;

namespace OpenModbus.Desktop.Tests;

public sealed class CompositionRootTests
{
    [Fact(DisplayName = "FOUND-10 building the container fails when a dependency is not registered")]
    public void BuildRejectsMissingDependency()
    {
        var services = CompositionRoot.CreateServices(Path.GetTempPath()).AddSingleton<ServiceWithDependency>();

        var error = Assert.Throws<AggregateException>(() => CompositionRoot.Build(services));

        Assert.Contains(nameof(UnregisteredDependency), error.Message);
    }

    private sealed class UnregisteredDependency;

    private sealed class ServiceWithDependency(UnregisteredDependency dependency)
    {
        public UnregisteredDependency Dependency { get; } = dependency;
    }
}
