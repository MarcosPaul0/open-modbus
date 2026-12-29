using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Connections;
using OpenModbus.Infrastructure.Modbus;

namespace OpenModbus.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers every service of this layer.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services) =>
        services.AddSingleton<IModbusConnector, FluentModbusConnector>();
}
