using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Application.Notifications;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Diagnostics;

public sealed class LogEntryTests
{
    [Fact(DisplayName = "LIVE-64 no entry of the log has a place for a value of the device or for free text")]
    public void HasNoPlaceForValues()
    {
        Type[] allowed =
        [
            typeof(ProfileName), typeof(ConnectionSettings), typeof(ConnectionFailure), typeof(VariableName), typeof(ModbusArea), typeof(ModbusAddress),
            typeof(StorageFailure), typeof(NotificationFailure), typeof(int), typeof(bool), typeof(byte), typeof(Exception),
        ];
        var entries = typeof(LogEntry).GetNestedTypes();

        Assert.Equal(10, entries.Length);
        Assert.Empty(entries.SelectMany(entry => entry.GetProperties()).Where(property => !allowed.Contains(property.PropertyType)).Select(property => $"{property.DeclaringType!.Name}.{property.Name}"));
    }
}
