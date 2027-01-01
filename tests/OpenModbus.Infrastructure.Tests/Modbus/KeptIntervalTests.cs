using System.Collections.Concurrent;
using System.Diagnostics;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Logging;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Infrastructure.Persistence;
using OpenModbus.Infrastructure.Tests.Persistence;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

/// <summary>The observation with the real clock and a real connection. Another program may take the processor for a moment, so one good try is enough.</summary>
public sealed class KeptIntervalTests
{
    private const int Tries = 4;
    private static readonly TimeSpan _soon = TimeSpan.FromMilliseconds(500);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "LIVE-56 each of 500 variables of a TCP server is read in every cycle of 1 s while the load is below 80%")]
    public Task Reads500() => KeepsAsync(
        cycles: 3,
        interval: 1000,
        delay: 5,
        watched: [.. Enumerable.Range(0, 500).Select(index => Of(index, index % 200 + index / 200 * 1000, 1000))],
        others: []);

    [Fact(DisplayName = "ALERT-29 500 variables of 1 s that feed 500 alerts are still read in every cycle, and each event is in the list within 500 ms of its answer")]
    public Task Feeds500Alerts() => KeepsAsync(
        cycles: 3,
        interval: 1000,
        delay: 5,
        watched: [.. Enumerable.Range(0, 500).Select(index => Of(index, index % 200 + index / 200 * 1000, 1000))],
        others: [],
        hasAlerts: true);

    [Fact(DisplayName = "LIVE-57 a variable of 100 ms is read in every cycle while the device takes up to 50 ms and others have longer intervals")]
    public Task ReadsFast() => KeepsAsync(
        cycles: 25,
        interval: 100,
        delay: 40,
        watched: [Of(0, 9000, 100)],
        others: [.. Enumerable.Range(1, 12).Select(index => Of(index, index * 200, 2000))]);

    private static async Task KeepsAsync(int cycles, int interval, int delay, Variable[] watched, Variable[] others, bool hasAlerts = false)
    {
        List<string> misses = [];
        for (var attempt = 0; attempt < Tries; attempt++)
        {
            if (await MissedAsync(cycles, interval, delay, watched, others, hasAlerts) is not { } missed)
            {
                return;
            }

            misses.Add(missed);
        }

        Assert.Fail(string.Join("; ", misses));
    }

    /// <returns>What went wrong, or null when every watched variable was asked for in every cycle after the first one.</returns>
    private static async Task<string?> MissedAsync(int cycles, int interval, int delay, Variable[] watched, Variable[] others, bool hasAlerts)
    {
        using var folder = new TemporaryFolder();
        using var server = SimulatedServer.Start();
        ConcurrentQueue<(TimeSpan At, SimulatedRequest Request)> sent = new();
        ConcurrentDictionary<int, long> answered = new();
        ConcurrentQueue<TimeSpan> waits = new();
        long start = 0;
        foreach (var variable in watched.Concat(others))
        {
            server.Set(3, variable.Range.Start.Value, 1);
        }

        server.Behavior = async request =>
        {
            sent.Enqueue((Stopwatch.GetElapsedTime(Volatile.Read(ref start)), request));
            await Task.Delay(delay);
            foreach (var address in Enumerable.Range(request.Address, hasAlerts ? request.Quantity : 0))
            {
                // Another value at each cycle, which triggers every alert.
                server.Set(3, address, (ushort)sent.Count);
                answered[address] = Stopwatch.GetTimestamp();
            }

            return new SimulatedReply.Normal();
        };
        var settings = new TcpSettings(
            new(ServerHost.Create(SimulatedServer.Host).Value!, TcpPort.Create(server.Port).Value!),
            UnitId.Create(1).Value!,
            ResponseTimeout.Create(1000).Value!);
        using var session = new DeviceSession(new ModbusConnector([new TcpTransportFactory()], TimeProvider.System));
        Assert.Null(await session.ConnectAsync(settings, Token));
        using var log = new FileErrorLog(new ConfigurationFolder(folder.Path), TimeProvider.System);
        using var observer = new VariableObserver(session, TimeProvider.System, log);

        var alerts = new SessionAlerts();
        using var engine = new AlertEngine(session, observer, alerts, TimeProvider.System);
        var addresses = watched.ToDictionary(variable => variable.Name.Value, variable => variable.Range.Start.Value);
        alerts.Changed += (_, _) =>
        {
            if (alerts.Events[0].Alert is { } alert)
            {
                waits.Enqueue(Stopwatch.GetElapsedTime(answered[addresses[alert]]));
            }
        };
        var connection = new ConnectionProfile(ProfileId.New(), ProfileName.Create("Plant").Value!, settings)
        {
            Variables = [.. watched, .. others],
            Alerts = [.. watched.Where(_ => hasAlerts).Select(AnyChangeOf)],
        };

        Volatile.Write(ref start, Stopwatch.GetTimestamp());
        engine.Start(connection);
        observer.Start(connection);
        await Task.Delay((cycles + 1) * interval, Token);
        var load = observer.Load;
        engine.Stop();
        await observer.StopAsync();

        // The clock of the test starts a little before the one of the observation, so no request looks earlier than it is.
        var asked = sent.Select(one => ((int)(one.At.TotalMilliseconds / interval), one.Request)).ToList();
        var missing = Enumerable.Range(1, cycles - 1)
            .SelectMany(cycle => watched.Where(variable => !asked.Any(one => one.Item1 == cycle && Covers(one.Request, variable))).Select(_ => cycle))
            .ToList();
        if (hasAlerts && (waits.Count < watched.Length * (cycles - 1) || waits.Max() > _soon))
        {
            return $"{waits.Count} events, the slowest after {waits.DefaultIfEmpty().Max().TotalMilliseconds} ms";
        }

        return load is not { Share: < 0.80m } ? $"the load is {load?.Share}" : missing.Count > 0 ? $"{missing.Count} misses in cycles {string.Join(",", missing.Distinct())} at {load.Percent}%" : null;
    }

    private static bool Covers(SimulatedRequest request, Variable variable) =>
        request.Address <= variable.Range.Start.Value && variable.Range.Start.Value < request.Address + request.Quantity;

    private static AlertRule AnyChangeOf(Variable variable) => AlertRule.Create(
        AlertId.New(),
        AlertName.Create(variable.Name.Value).Value!,
        Joining.All,
        [new(Joining.All, [new(variable.Id, new Comparison.OfChange())])],
        AlertTiming.None,
        isEnabled: true).Value!;

    private static Variable Of(int number, int address, int interval) => Variable.Create(
        VariableId.New(),
        VariableName.Create($"Sensor {number}").Value!,
        VariableDescription.Create("").Value!,
        ModbusArea.HoldingRegisters,
        ModbusAddress.Create(address, AddressBase.Zero).Value!,
        AddressBase.Zero,
        new Interpretation.Number(NumberType.UInt16),
        ReadInterval.Create(interval).Value!,
        isObserved: true).Value!;
}
