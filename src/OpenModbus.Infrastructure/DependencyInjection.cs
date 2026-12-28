using Microsoft.Extensions.DependencyInjection;

namespace OpenModbus.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers every service of this layer.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services) => services;
}
