using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;

namespace OpenModbus.Application;

public static class DependencyInjection
{
    /// <summary>Registers every service of this layer.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services
            .AddSingleton<DeviceSession>()
            .AddSingleton<Workspace>();
}
