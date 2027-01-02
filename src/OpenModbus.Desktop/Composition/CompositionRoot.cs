using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Alerts;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Screens.Reading;
using OpenModbus.Desktop.Screens.Settings;
using OpenModbus.Desktop.Screens.Variables;
using OpenModbus.Desktop.Shell;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Desktop.Composition;

/// <summary>The only place in Desktop that may use Infrastructure.</summary>
internal static class CompositionRoot
{
    /// <summary>Where the configuration of the user of this computer lives.</summary>
    public static string UserConfigurationFolder => ConfigurationFolder.OfUser.Path;

    /// <summary>Where the library of the interface talks to the system, it takes the place of the service of Linux.</summary>
    private static IServiceCollection AddNotifications(this IServiceCollection services) =>
        OperatingSystem.IsLinux() ? services : services.AddSingleton<INotificationService, LibraryNotificationService>();

    /// <param name="configurationFolder">It has no default, so that no test reaches the configuration of the user by omission.</param>
    public static IServiceCollection CreateServices(string configurationFolder) =>
        new ServiceCollection()
            .AddApplication()
            .AddInfrastructure(new ConfigurationFolder(configurationFolder))
            .AddNotifications()
            .AddSingleton(TimeProvider.System)
            .AddSingleton(services => new Localizer(
                services.GetRequiredService<Workspace>().Language ?? Localizer.LanguageOf(CultureInfo.CurrentUICulture)))
            .AddSingleton<NotificationWriter>()
            .AddSingleton(services => new NotificationTexts(
                services.GetRequiredService<NotificationWriter>().Write,
                services.GetRequiredService<NotificationWriter>().WriteOthers))
            .AddSingleton<IFilePicker, WindowFilePicker>()
            .AddSingleton<IFolderOpener, WindowFolderOpener>()
            .AddSingleton<ExitRequest>()
            .AddTransient<OperationMessage>()
            .AddSingleton<Questions>()
            .AddSingleton<Func<ConnectionProfile?, ConnectionEditorViewModel>>(services => connection => new(
                connection,
                services.GetRequiredService<Workspace>(),
                services.GetRequiredService<SaveProfile>(),
                services.GetRequiredService<DeviceSession>(),
                services.GetRequiredService<ISerialPortList>(),
                services.GetRequiredService<Questions>(),
                services.GetRequiredService<Localizer>()))
            .AddSingleton<Func<ConnectionProfile, Variable?, (ModbusArea Area, ModbusAddress Address, AddressBase Base)?, VariableEditorViewModel>>(services => (owner, variable, start) => new(
                owner,
                variable,
                start,
                services.GetRequiredService<SaveVariable>(),
                services.GetRequiredService<DeviceSession>(),
                services.GetRequiredService<Questions>(),
                services.GetRequiredService<Localizer>()))
            .AddSingleton<Func<ConnectionProfile, AlertRule?, AlertEditorViewModel>>(services => (owner, alert) => new(
                owner,
                alert,
                services.GetRequiredService<SaveAlert>(),
                services.GetRequiredService<Questions>(),
                services.GetRequiredService<Localizer>()))
            .AddSingleton<ConnectionsViewModel>()
            .AddSingleton<VariablesViewModel>()
            .AddSingleton<SessionViewModel>()
            .AddSingleton<Func<ConnectionProfile, CommunicationEditorViewModel>>(services => owner => new(
                owner,
                services.GetRequiredService<SaveCommunicationAlert>(),
                services.GetRequiredService<Questions>(),
                services.GetRequiredService<Localizer>()))
            .AddSingleton<AlertChanges>()
            .AddSingleton<AlertsViewModel>()
            .AddSingleton<OpenConnectionViewModel>()
            .AddSingleton<ReadingViewModel>()
            .AddSingleton<SettingsViewModel>()
            .AddSingleton<MainWindowViewModel>()
            .AddSingleton<BackgroundExplanation>()
            .AddSingleton<WindowPresence>()
            .AddSingleton<SingleInstance>()
            .AddSingleton<StartupConnection>()
            .AddSingleton<NotificationClicks>()
            .AddSingleton<TrayMenu>()
            .AddSingleton<IExitDeadline, ProcessExitDeadline>()
            .AddSingleton<ApplicationExit>();

    /// <summary>Fails here, before any window opens, when a registration is incomplete.</summary>
    public static ServiceProvider Build(IServiceCollection services) =>
        services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
}
