using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Desktop.Composition;

namespace OpenModbus.Desktop.Tests;

public sealed class CrashTests
{
    [Fact(DisplayName = "LIVE-63 LIVE-64 an unexpected error that ends the application leaves its type in the log, without its message")]
    public void WritesCause()
    {
        var folder = Directory.CreateTempSubdirectory("openmodbus-test-");
        try
        {
            using var services = CompositionRoot.Build(CompositionRoot.CreateServices(folder.FullName));

            Program.Tell(services.GetRequiredService<IErrorLog>(), new(new InvalidOperationException("the value was 42"), isTerminating: true));

            var text = File.ReadAllText(Path.Combine(folder.FullName, "logs", "openmodbus.log"));
            Assert.Contains(" ERROR crashed\n  System.InvalidOperationException", text, StringComparison.Ordinal);
            Assert.DoesNotContain("42", text[text.IndexOf(" ERROR", StringComparison.Ordinal)..], StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
