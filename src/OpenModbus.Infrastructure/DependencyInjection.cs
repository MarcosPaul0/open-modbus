using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers every service of this layer.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, ConfigurationFolder configurationFolder) =>
        services
            .AddSingleton(configurationFolder)
            .AddSingleton<IConfigurationStore, SqliteConfigurationStore>()
            .AddSingleton<IProfileFile, JsonProfileFile>()
            .AddSingleton<IModbusConnector, FluentModbusConnector>();
}
