using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Notifications;
using OpenModbus.Application.Reading;

namespace OpenModbus.Application;

public static class DependencyInjection
{
    /// <summary>Registers every service of this layer.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services
            .AddSingleton<DeviceSession>()
            .AddSingleton<Reconnector>()
            .AddSingleton<VariableObserver>()
            .AddSingleton<RangeReader>()
            .AddSingleton<SessionAlerts>()
            .AddSingleton<AlertEngine>()
            .AddSingleton<NotificationSender>()
            .AddSingleton<AlertNotifier>()
            .AddSingleton<Workspace>()
            .AddSingleton<LoadConfiguration>()
            .AddSingleton<SetLanguage>()
            .AddSingleton<RememberOpenConnection>()
            .AddSingleton<RememberToldBackground>()
            .AddSingleton<FinishWriting>()
            .AddSingleton<SaveProfile>()
            .AddSingleton<DuplicateProfile>()
            .AddSingleton<RemoveProfile>()
            .AddSingleton<ImportProfiles>()
            .AddSingleton<ExportProfiles>()
            .AddSingleton<SaveVariable>()
            .AddSingleton<RemoveVariable>()
            .AddSingleton<SaveAlert>()
            .AddSingleton<RemoveAlert>()
            .AddSingleton<SaveCommunicationAlert>()
            .AddSingleton<SilenceAlert>()
            .AddSingleton<ObserveVariables>();
}
