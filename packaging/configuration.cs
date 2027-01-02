#:project ../src/OpenModbus.Infrastructure/OpenModbus.Infrastructure.csproj
#:project ../src/OpenModbus.Application/OpenModbus.Application.csproj
#:package Microsoft.Extensions.DependencyInjection
#:property PublishAot=false

// Lets the checks of the packages compare a configuration before and after an update:
//   configuration.cs create <configuration folder> <file of exported profiles>
//   configuration.cs show <configuration folder> <file to export to>
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application;
using OpenModbus.Application.Configuration;
using OpenModbus.Infrastructure;
using OpenModbus.Infrastructure.Persistence;

if (args is not [var action and ("create" or "show"), var folder, var file])
{
    Console.Error.WriteLine("usage: create|show <configuration folder> <file>");
    return 2;
}

await using var services = new ServiceCollection()
    .AddApplication()
    .AddInfrastructure(new ConfigurationFolder(Path.GetFullPath(folder)))
    .AddSingleton(TimeProvider.System)
    .BuildServiceProvider();
T Get<T>() where T : class => ActivatorUtilities.GetServiceOrCreateInstance<T>(services);

var workspace = Get<Workspace>();
await Get<LoadConfiguration>().ExecuteAsync(CancellationToken.None);
if (action == "create")
{
    var imported = await Get<ImportProfiles>().ExecuteAsync(file, CancellationToken.None);
    var failure = await Get<SetLanguage>().ExecuteAsync(Language.BrazilianPortuguese);
    Console.WriteLine($"{imported} {failure}");
    return imported is ImportOutcome.Imported && failure is null ? 0 : 1;
}

var unwritten = await Get<ExportProfiles>().ExecuteAsync(file, null, CancellationToken.None);
Console.WriteLine($"language={workspace.Language} connections={workspace.Profiles.Count} variables={workspace.Profiles.Sum(p => p.Variables.Count)} alerts={workspace.Profiles.Sum(p => p.Alerts.Count)}");
return unwritten is null ? 0 : 1;
