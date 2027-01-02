using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class UpgradeTests : StoreTestBase
{
    private const string FirstVersion = """
        CREATE TABLE profile (
          id TEXT PRIMARY KEY, name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE,
          type TEXT NOT NULL, host TEXT NOT NULL, port INTEGER NOT NULL,
          unit_id INTEGER NOT NULL, timeout_ms INTEGER NOT NULL) STRICT;
        CREATE TABLE preference (
          id INTEGER PRIMARY KEY CHECK (id = 1),
          selected_profile TEXT REFERENCES profile(id) ON DELETE SET NULL,
          language TEXT) STRICT;
        INSERT INTO profile VALUES
          ('0f8fad5b-d9cb-469f-a165-70867728950e', 'Caldeira', 'CALDEIRA', 'tcp', '10.0.0.5', 1502, 7, 2500),
          ('7c9e6679-7425-40de-944b-e07fc1f90ae7', 'Bomba', 'BOMBA', 'tcp', 'plc.local', 502, 1, 1000);
        INSERT INTO preference VALUES (1, '7c9e6679-7425-40de-944b-e07fc1f90ae7', 'pt-BR');
        PRAGMA user_version = 1;
        """;

    private const string SecondVersion = FirstVersion + """
        CREATE TABLE variable (
          id TEXT PRIMARY KEY,
          profile_id TEXT NOT NULL REFERENCES profile (id) ON DELETE CASCADE,
          name TEXT NOT NULL, name_key TEXT NOT NULL, description TEXT NOT NULL,
          area TEXT NOT NULL, address INTEGER NOT NULL, address_base INTEGER NOT NULL,
          interpretation TEXT NOT NULL,
          register_order TEXT, bit INTEGER, registers INTEGER, swaps_bytes INTEGER,
          scale TEXT, value_offset TEXT, decimals INTEGER, unit TEXT,
          is_observed INTEGER NOT NULL,
          UNIQUE (profile_id, name_key)) STRICT;
        INSERT INTO variable VALUES
          ('3f2504e0-4f89-41d3-9a0c-0305e82c3301', '0f8fad5b-d9cb-469f-a165-70867728950e', 'Nível', 'NÍVEL', 'Tanque 2', 'holding-registers', 300, 1, 'float32',
            'CDAB', NULL, NULL, NULL, '0.1', '-5', 2, 'm', 1),
          ('9b2d1f7a-52a3-4b8e-8f61-1c0d2e3f4a5b', '0f8fad5b-d9cb-469f-a165-70867728950e', 'Válvula', 'VÁLVULA', '', 'coils', 7, 0, 'state',
            NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 0);
        PRAGMA user_version = 2;
        """;

    // Nothing here has its default value, so that a value that is not read shows.
    private const string ThirdVersion = SecondVersion + """
        ALTER TABLE profile ADD COLUMN interval_ms INTEGER NOT NULL DEFAULT 1000;
        ALTER TABLE profile ADD COLUMN is_grouped INTEGER NOT NULL DEFAULT 1;
        ALTER TABLE profile ADD COLUMN largest_gap INTEGER NOT NULL DEFAULT 50;
        ALTER TABLE profile ADD COLUMN max_registers INTEGER NOT NULL DEFAULT 125;
        ALTER TABLE profile ADD COLUMN max_bits INTEGER NOT NULL DEFAULT 2000;
        ALTER TABLE variable ADD COLUMN interval_ms INTEGER;
        UPDATE profile SET interval_ms = 250, is_grouped = 0, largest_gap = 7, max_registers = 60, max_bits = 800;
        UPDATE variable SET interval_ms = 5000 WHERE name = 'Nível';
        PRAGMA user_version = 3;
        """;

    private const string FourthVersion = ThirdVersion + """
        CREATE TABLE tcp_server (
          profile_id TEXT PRIMARY KEY REFERENCES profile (id) ON DELETE CASCADE,
          host TEXT NOT NULL, port INTEGER NOT NULL) STRICT;
        CREATE TABLE serial_line (
          profile_id TEXT PRIMARY KEY REFERENCES profile (id) ON DELETE CASCADE,
          port TEXT NOT NULL, baud_rate INTEGER NOT NULL,
          parity TEXT NOT NULL, stop_bits INTEGER NOT NULL) STRICT;
        INSERT INTO tcp_server SELECT id, host, port FROM profile;
        ALTER TABLE profile DROP COLUMN host;
        ALTER TABLE profile DROP COLUMN port;
        PRAGMA user_version = 4;
        """;

    private const string FifthVersion = FourthVersion + """
        CREATE TABLE alert (
          id TEXT PRIMARY KEY,
          profile_id TEXT NOT NULL REFERENCES profile (id) ON DELETE CASCADE,
          name TEXT NOT NULL, name_key TEXT NOT NULL, joined_by TEXT NOT NULL,
          seconds_in_condition INTEGER NOT NULL, seconds_between INTEGER NOT NULL,
          is_enabled INTEGER NOT NULL, silenced_until TEXT,
          UNIQUE (profile_id, name_key)) STRICT;
        CREATE TABLE alert_group (
          alert_id TEXT NOT NULL REFERENCES alert (id) ON DELETE CASCADE,
          position INTEGER NOT NULL, joined_by TEXT NOT NULL,
          PRIMARY KEY (alert_id, position)) STRICT;
        CREATE TABLE alert_condition (
          alert_id TEXT NOT NULL, group_position INTEGER NOT NULL, position INTEGER NOT NULL,
          variable_id TEXT NOT NULL REFERENCES variable (id),
          comparison TEXT NOT NULL, low TEXT, high TEXT, hysteresis TEXT,
          PRIMARY KEY (alert_id, group_position, position),
          FOREIGN KEY (alert_id, group_position) REFERENCES alert_group (alert_id, position) ON DELETE CASCADE) STRICT;
        CREATE TABLE communication_alert (
          profile_id TEXT PRIMARY KEY REFERENCES profile (id) ON DELETE CASCADE,
          news TEXT NOT NULL,
          seconds_in_condition INTEGER NOT NULL, seconds_between INTEGER NOT NULL,
          is_enabled INTEGER NOT NULL, silenced_until TEXT) STRICT;
        INSERT INTO alert VALUES ('5f0c6a52-0d0e-4b43-9a55-3f0f7f7c2b11', '0f8fad5b-d9cb-469f-a165-70867728950e', 'Mudou', 'MUDOU', 'all', 4, 30, 0, NULL);
        INSERT INTO alert_group VALUES ('5f0c6a52-0d0e-4b43-9a55-3f0f7f7c2b11', 0, 'all');
        INSERT INTO alert_condition VALUES ('5f0c6a52-0d0e-4b43-9a55-3f0f7f7c2b11', 0, 0, '3f2504e0-4f89-41d3-9a0c-0305e82c3301', 'any-change', NULL, NULL, NULL);
        PRAGMA user_version = 5;
        """;

    private string CopyPath => CopyOf(1);

    [Fact(DisplayName = "VAR-61 PLAN-51 PLAN-52 a configuration of version 1 becomes version 6 with every connection and the language, and a copy of it stays")]
    public async Task Upgrades()
    {
        Query(FirstVersion);
        var store = Create();

        AssertComplete(await store.LoadAsync(Token));

        Assert.Equal(6L, Query("PRAGMA user_version"));
        Assert.Equal([DatabasePath, CopyPath], Directory.GetFiles(Folder.Path).Order());
        Assert.Equal("1 2 1 pt-BR", In(CopyPath, "SELECT (SELECT user_version FROM pragma_user_version) || ' ' || (SELECT count(*) FROM profile) || ' ' || (SELECT count(*) FROM preference) || ' ' || (SELECT language FROM preference)"));

        // It is in use from now on, and the next opening copies nothing more.
        var level = Variable("Level", interval: 5000);
        var owner = Assert.IsType<LoadOutcome.Loaded>(await store.LoadAsync(Token)).Profiles[0].Id;
        Assert.Null(await store.WriteAsync(new() { PutVariables = [new(owner, level)] }, Token));
        var loaded = Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token));
        Assert.Equal([level], loaded.Profiles.Single(profile => profile.Id == owner).Variables);
        Assert.Equal(2, Directory.GetFiles(Folder.Path).Length);
    }

    [Fact(DisplayName = "PLAN-51 PLAN-52 a configuration of version 2 becomes version 6 with every connection, variable and the language, read every 1000 ms and grouped, and a copy of it stays")]
    public async Task UpgradesSecondVersion()
    {
        Query(SecondVersion);

        AssertSecond(await Create().LoadAsync(Token));

        Assert.Equal(6L, Query("PRAGMA user_version"));
        Assert.Equal([DatabasePath, CopyOf(2)], Directory.GetFiles(Folder.Path).Order());
        Assert.Equal("2 2 2", In(CopyOf(2), "SELECT (SELECT user_version FROM pragma_user_version) || ' ' || (SELECT count(*) FROM profile) || ' ' || (SELECT count(*) FROM variable)"));

        // What was given while upgrading is what is on the disk.
        AssertSecond(await Create().LoadAsync(Token));
        Assert.Equal(2, Directory.GetFiles(Folder.Path).Length);
    }

    [Fact(DisplayName = "RTU-51 a configuration of version 3 becomes version 6 with every connection, variable, interval, option and the language, and a copy of it stays")]
    public async Task UpgradesThirdVersion()
    {
        Query(ThirdVersion);

        AssertThird(await Create().LoadAsync(Token));

        Assert.Equal(6L, Query("PRAGMA user_version"));
        Assert.Equal([DatabasePath, CopyOf(3)], Directory.GetFiles(Folder.Path).Order());
        Assert.Equal("3 2 2 250", In(CopyOf(3), "SELECT (SELECT user_version FROM pragma_user_version) || ' ' || (SELECT count(host) FROM profile) || ' ' || (SELECT count(*) FROM variable) || ' ' || (SELECT max(interval_ms) FROM profile)"));

        AssertThird(await Create().LoadAsync(Token));
        Assert.Equal(2, Directory.GetFiles(Folder.Path).Length);
    }

    [Fact(DisplayName = "ALERT-71 a configuration of version 4 becomes version 6 with every connection, variable, interval, option and the language, and a copy of it stays")]
    public async Task UpgradesFourthVersion()
    {
        Query(FourthVersion);

        AssertThird(await Create().LoadAsync(Token));

        Assert.Equal(6L, Query("PRAGMA user_version"));
        Assert.Equal([DatabasePath, CopyOf(4)], Directory.GetFiles(Folder.Path).Order());
        Assert.Equal("4 2 2 0", In(CopyOf(4), "SELECT (SELECT user_version FROM pragma_user_version) || ' ' || (SELECT count(*) FROM tcp_server) || ' ' || (SELECT count(*) FROM variable) || ' ' || (SELECT count(*) FROM sqlite_schema WHERE name LIKE '%alert%')"));

        AssertThird(await Create().LoadAsync(Token));
        Assert.Equal(2, Directory.GetFiles(Folder.Path).Length);
    }

    [Fact(DisplayName = "BACK-47 a configuration of version 5 becomes version 6 with every connection, variable, alert and the language, and a copy of it stays")]
    public async Task UpgradesFifthVersion()
    {
        Query(FifthVersion);

        AssertFifth(await Create().LoadAsync(Token));

        Assert.Equal(6L, Query("PRAGMA user_version"));
        Assert.Equal([DatabasePath, CopyOf(5)], Directory.GetFiles(Folder.Path).Order());
        Assert.Equal("5 2 2 1", In(CopyOf(5), "SELECT (SELECT user_version FROM pragma_user_version) || ' ' || (SELECT count(*) FROM tcp_server) || ' ' || (SELECT count(*) FROM variable) || ' ' || (SELECT count(*) FROM alert_condition)"));

        AssertFifth(await Create().LoadAsync(Token));
        Assert.Equal(2, Directory.GetFiles(Folder.Path).Length);
    }

    [Fact(DisplayName = "BACK-47 when the upgrade of version 5 fails at its end the configuration stays as it was, and no copy is left")]
    public async Task ReportsFailedFifthUpgrade()
    {
        Query(FifthVersion);

        // The last column is there already, so adding it fails after the first one was added.
        Query("ALTER TABLE preference ADD COLUMN told_background INTEGER");

        Assert.IsType<LoadOutcome.Blocked>(await Create().LoadAsync(Token));

        Assert.Equal(5L, Query("PRAGMA user_version"));
        Assert.Equal(0L, Query("SELECT count(*) FROM pragma_table_info('preference') WHERE name = 'open_profile'"));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    [Fact(DisplayName = "ALERT-71 when the upgrade of version 4 fails at its end the configuration stays as it was, and no copy is left")]
    public async Task ReportsFailedFourthUpgrade()
    {
        Query(FourthVersion);

        // Something else took the name of the last table.
        Query("CREATE TABLE communication_alert (text TEXT)");

        Assert.IsType<LoadOutcome.Blocked>(await Create().LoadAsync(Token));

        Assert.Equal(4L, Query("PRAGMA user_version"));
        Assert.Equal(0L, Query("SELECT count(*) FROM sqlite_schema WHERE name IN ('alert', 'alert_group', 'alert_condition')"));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    [Fact(DisplayName = "RTU-52 when the upgrade of version 3 fails at its end the configuration stays as it was, and no copy is left")]
    public async Task ReportsFailedThirdUpgrade()
    {
        Query(ThirdVersion);

        // The last statement removes this column, and an index on it forbids that.
        Query("CREATE INDEX by_port ON profile (port)");

        Assert.IsType<LoadOutcome.Blocked>(await Create().LoadAsync(Token));

        Assert.Equal(3L, Query("PRAGMA user_version"));
        Assert.Equal(2L, Query("SELECT count(host) FROM profile"));
        Assert.Equal(0L, Query("SELECT count(*) FROM sqlite_schema WHERE name IN ('tcp_server', 'serial_line')"));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    [Theory(DisplayName = "PLAN-51 RTU-51 ALERT-71 BACK-47 an upgraded configuration has the same tables as a new one")]
    [InlineData(FirstVersion)]
    [InlineData(SecondVersion)]
    [InlineData(ThirdVersion)]
    [InlineData(FourthVersion)]
    [InlineData(FifthVersion)]
    public async Task HasTheTablesOfNewOne(string version)
    {
        const string Columns = "SELECT group_concat(t.name || '.' || c.name || ' ' || c.type || ' ' || c.\"notnull\" || ' ' || coalesce(c.dflt_value, '')) FROM sqlite_schema t, pragma_table_info(t.name) c WHERE t.type = 'table' AND c.name <> 'selected_profile'";
        Query(version);
        await Create().LoadAsync(Token);
        using var folder = new TemporaryFolder();
        var fresh = new SqliteConfigurationStore(new(folder.Path), Time);
        await fresh.LoadAsync(Token);
        Assert.Null(await fresh.WriteAsync(new() { Language = Language.English }, Token));

        Assert.Equal(
            $"{In(Path.Combine(folder.Path, "openmodbus.db"), Columns)}".Split(',').Order(),
            $"{Query(Columns)}".Split(',').Order());
    }

    [Theory(DisplayName = "VAR-61 PLAN-51 RTU-51 ALERT-71 BACK-47 what a crash leaves in the middle of the upgrade opens as the complete previous configuration")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task SurvivesCrash(int version)
    {
        Query(OfVersion(version));
        using var crashed = new TemporaryFolder();
        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            Run(connection, "PRAGMA cache_size = 1");
            using var transaction = connection.BeginTransaction();

            // Enough of it to leave the memory, so that the file itself is half changed.
            Run(connection, "CREATE TABLE half (text TEXT); ALTER TABLE profile ADD COLUMN half INTEGER NOT NULL DEFAULT 5; PRAGMA user_version = 6; INSERT INTO half SELECT hex(randomblob(2000)) FROM pragma_function_list");

            // The files as they are now are what a process that ends here leaves behind.
            foreach (var file in Directory.GetFiles(Folder.Path))
            {
                File.Copy(file, Path.Combine(crashed.Path, Path.GetFileName(file)));
            }
        }

        Assert.True(File.Exists(Path.Combine(crashed.Path, "openmodbus.db-journal")));

        var outcome = await new SqliteConfigurationStore(new(crashed.Path), Time).LoadAsync(Token);
        Action<LoadOutcome> assert = version switch { 1 => AssertComplete, 2 => AssertSecond, 5 => AssertFifth, _ => AssertThird };
        assert(outcome);
    }

    [Theory(DisplayName = "VAR-62 PLAN-57 RTU-52 ALERT-71 BACK-47 when the copy cannot be made the configuration stays as it was, and the reason is given")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task NeedsCopy(int version)
    {
        Query(OfVersion(version));
        Directory.CreateDirectory(CopyOf(version) + ".tmp");

        var outcome = await Create().LoadAsync(Token);

        Assert.Equal(new LoadOutcome.Blocked(StorageFailure.CannotOpen), outcome);
        Assert.Equal((long)version, Query("PRAGMA user_version"));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    [Fact(DisplayName = "PLAN-57 when the upgrade of version 2 fails halfway the configuration stays as it was, and no copy is left")]
    public async Task ReportsFailedSecondUpgrade()
    {
        Query(SecondVersion);

        // The columns of the profile are added first, and undone when this one fails.
        Query("ALTER TABLE variable ADD COLUMN interval_ms INTEGER");

        Assert.IsType<LoadOutcome.Blocked>(await Create().LoadAsync(Token));

        Assert.Equal(2L, Query("PRAGMA user_version"));
        Assert.Equal(0L, Query("SELECT count(*) FROM pragma_table_info('profile') WHERE name = 'interval_ms'"));
        Assert.Equal(2L, Query("SELECT count(*) FROM variable"));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    [Fact(DisplayName = "VAR-62 when the upgrade fails the configuration stays as it was, and no copy is left")]
    public async Task ReportsFailedUpgrade()
    {
        Query(FirstVersion);

        // Something else took the name of the new table, so creating it fails after the copy.
        Query("CREATE TABLE variable (text TEXT)");

        var outcome = await Create().LoadAsync(Token);

        Assert.IsType<LoadOutcome.Blocked>(outcome);
        Assert.Equal(1L, Query("PRAGMA user_version"));
        Assert.Equal(2L, Query("SELECT count(*) FROM profile"));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    private string CopyOf(int version) => Path.Combine(Folder.Path, $"openmodbus.version{version}-20261229-150405.db");

    private static string OfVersion(int version) => version switch { 1 => FirstVersion, 2 => SecondVersion, 3 => ThirdVersion, 4 => FourthVersion, _ => FifthVersion };

    private static void AssertThird(LoadOutcome outcome)
    {
        var loaded = Assert.IsType<LoadOutcome.Loaded>(outcome);
        Assert.Equal(Language.BrazilianPortuguese, loaded.Language);
        Assert.Equal(
            ["Bomba plc.local 502 1 1000 0", "Caldeira 10.0.0.5 1502 7 2500 2"],
            loaded.Profiles.Select(Describe).Order());
        Assert.All(loaded.Profiles, profile => Assert.Equal(new(ReadInterval.Create(250).Value!, Grouping.Create(false, 7, 60, 800).Value!), profile.Reading));
        Assert.Equal(["Nível 5000", "Válvula "], loaded.Profiles.SelectMany(profile => profile.Variables).Select(variable => $"{variable.Name.Value} {variable.Interval?.Value}").Order());
    }

    private static void AssertFifth(LoadOutcome outcome)
    {
        AssertThird(outcome);
        var loaded = (LoadOutcome.Loaded)outcome;
        var alert = Assert.Single(loaded.Profiles.SelectMany(profile => profile.Alerts));
        Assert.Equal(("Mudou", false, 1), (alert.Name.Value, alert.IsEnabled, alert.Groups.Count));
        Assert.Equal((null, false), (loaded.LastOpen, loaded.HasToldBackground));
    }

    private static string Describe(ConnectionProfile profile)
    {
        var server = ((TcpSettings)profile.Settings).Endpoint;
        return $"{profile.Name.Value} {server.Host.Value} {server.Port.Value} {profile.Settings.Unit.Value} {profile.Settings.Timeout.Value} {profile.Variables.Count}";
    }

    private static void AssertSecond(LoadOutcome outcome)
    {
        var loaded = Assert.IsType<LoadOutcome.Loaded>(outcome);
        Assert.Equal(Language.BrazilianPortuguese, loaded.Language);
        Assert.Equal(["Bomba 0", "Caldeira 2"], loaded.Profiles.Select(profile => $"{profile.Name.Value} {profile.Variables.Count}").Order());
        Assert.All(loaded.Profiles, AssertDefaults);
        var variables = loaded.Profiles.Single(profile => profile.Name.Value == "Caldeira").Variables;
        Assert.Equal(("Nível", "Tanque 2", 300, true), (variables[0].Name.Value, variables[0].Description.Value, variables[0].Range.Start.Value, variables[0].IsObserved));
        var number = Assert.IsType<Interpretation.Number>(variables[0].Interpretation);
        Assert.Equal((NumberType.Float32, RegisterOrder.Cdab, 0.1m, -5m, 2, "m"), (number.Type, number.Order, number.Conversion.Scale, number.Conversion.Offset, number.Display.Decimals, number.Display.Unit));
        Assert.Equal(("Válvula", ModbusArea.Coils, false), (variables[1].Name.Value, variables[1].Range.Area, variables[1].IsObserved));
        Assert.All(variables, variable => Assert.Null(variable.Interval));
    }

    private static void AssertDefaults(ConnectionProfile profile)
    {
        var (interval, grouping) = profile.Reading;
        Assert.Equal((1000, true, 50, 125, 2000), (interval.Value, grouping.IsOn, grouping.LargestGap, grouping.MaxRegisters, grouping.MaxBits));
    }

    private static void AssertComplete(LoadOutcome outcome)
    {
        var loaded = Assert.IsType<LoadOutcome.Loaded>(outcome);
        Assert.Equal(Language.BrazilianPortuguese, loaded.Language);
        Assert.All(loaded.Profiles, AssertDefaults);
        Assert.Equal(
            ["Bomba plc.local 502 1 1000 0", "Caldeira 10.0.0.5 1502 7 2500 0"],
            loaded.Profiles.Select(Describe).Order());
    }

    private static object? In(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void Run(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
