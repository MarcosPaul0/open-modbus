using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Connections;

/// <summary>An open connection. It only reads, because the product never writes to a device.</summary>
public interface IModbusConnection : IDisposable
{
    Task<ReadOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken);
}
