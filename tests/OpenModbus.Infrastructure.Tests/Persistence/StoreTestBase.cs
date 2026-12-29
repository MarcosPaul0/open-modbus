using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using OpenModbus.Domain.Connections;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public abstract class StoreTestBase : IDisposable
{
    private protected TemporaryFolder Folder { get; } = new();

    protected FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 29, 15, 4, 5, TimeSpan.Zero));

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected string DatabasePath => Path.Combine(Folder.Path, "openmodbus.db");

    public void Dispose()
    {
        Folder.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>The store as a new run of the application gets it. It is loaded first, as the application does.</summary>
    private protected SqliteConfigurationStore Open()
    {
        var store = Create();
        store.LoadAsync(Token).GetAwaiter().GetResult();
        return store;
    }

    private protected SqliteConfigurationStore Create() => new(new ConfigurationFolder(Folder.Path), Time);

    protected static ConnectionProfile Profile(string name, string host = "10.0.0.5", int port = 502, int unit = 1, int timeout = 1000) => new(
        ProfileId.New(),
        ProfileName.Create(name).Value!,
        new(new(ServerHost.Create(host).Value!, TcpPort.Create(port).Value!), UnitId.Create(unit).Value!, ResponseTimeout.Create(timeout).Value!));

    /// <summary>Runs SQL on the database directly, without the code under test.</summary>
    protected object? Query(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
