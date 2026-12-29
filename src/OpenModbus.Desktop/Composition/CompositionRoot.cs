using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Shell;
using OpenModbus.Infrastructure;

namespace OpenModbus.Desktop.Composition;

/// <summary>The only place in Desktop that may use Infrastructure.</summary>
internal static class CompositionRoot
{
    public static IServiceCollection CreateServices() =>
        new ServiceCollection()
            .AddApplication()
            .AddInfrastructure()
            .AddSingleton(TimeProvider.System)
            .AddSingleton(_ => new Localizer(Localizer.LanguageOf(CultureInfo.CurrentUICulture)))
            .AddSingleton<ConnectionsViewModel>()
            .AddSingleton<MainWindowViewModel>();

    /// <summary>Fails here, before any window opens, when a registration is incomplete.</summary>
    public static ServiceProvider Build(IServiceCollection services) =>
        services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
}
