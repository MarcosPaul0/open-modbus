using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Domain.Connections;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class TransportFactoryTests
{
    [Fact(DisplayName = "RTU-71 every type of connection has exactly one transport factory")]
    public void EveryTypeHasOne()
    {
        var types = typeof(ConnectionSettings).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(ConnectionSettings))).ToList();
        using var services = new ServiceCollection().AddSingleton(TimeProvider.System).AddInfrastructure(new ConfigurationFolder("unused")).BuildServiceProvider();

        var served = services.GetServices<ITransportFactory>().Select(transport => transport.SettingsType);

        Assert.NotEmpty(types);
        Assert.Equal(types.Select(type => type.Name).Order(), served.Select(type => type.Name).Order());
    }
}
