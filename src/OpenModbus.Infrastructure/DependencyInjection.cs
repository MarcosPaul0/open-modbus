using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Background;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Application.Notifications;
using OpenModbus.Infrastructure.Logging;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Infrastructure.Notifications;
using OpenModbus.Infrastructure.Persistence;
using OpenModbus.Infrastructure.Platform;
using Tmds.DBus.Protocol;

namespace OpenModbus.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers every service of this layer.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, ConfigurationFolder configurationFolder) =>
        services
            .AddSingleton(configurationFolder)
            .AddSingleton<IErrorLog, FileErrorLog>()
            .AddSingleton<IConfigurationStore, SqliteConfigurationStore>()
            .AddSingleton<IProfileFile, JsonProfileFile>()
            .AddSingleton<ITransportFactory, TcpTransportFactory>()
            .AddSingleton<ITransportFactory, SerialTransportFactory>()
            .AddSingleton<ISerialPortList, SystemSerialPorts>()
            .AddSingleton<IModbusConnector, ModbusConnector>()
            .AddSingleton<INotificationService>(_ => new LinuxNotificationService())
            .AddSingleton(_ => SystemStarts.OfThisSystem())
            .AddSingleton<IInstanceGuard, InstanceGuard>()
            .AddSingleton<ITrayPresence>(services => OperatingSystem.IsLinux()
                ? new LinuxTrayPresence(DBusAddress.Session, services.GetRequiredService<TimeProvider>())
                : new AlwaysPresentTray());
}
