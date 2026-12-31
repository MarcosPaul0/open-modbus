using System.Collections.Concurrent;
using System.Diagnostics;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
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

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "LIVE-56 each of 500 variables of a TCP server is read in every cycle of 1 s while the load is below 80%")]
    public Task Reads500() => KeepsAsync(
        cycles: 3,
        interval: 1000,
        delay: 5,
        watched: [.. Enumerable.Range(0, 500).Select(index => Of(index, index % 200 + index / 200 * 1000, 1000))],
        others: []);

    [Fact(DisplayName = "LIVE-57 a variable of 100 ms is read in every cycle while the device takes up to 50 ms and others have longer intervals")]
    public Task ReadsFast() => KeepsAsync(
        cycles: 25,
        interval: 100,
        delay: 40,
        watched: [Of(0, 9000, 100)],
        others: [.. Enumerable.Range(1, 12).Select(index => Of(index, index * 200, 2000))]);

    private static async Task KeepsAsync(int cycles, int interval, int delay, Variable[] watched, Variable[] others)
    {
        List<string> misses = [];
        for (var attempt = 0; attempt < Tries; attempt++)
        {
            if (await MissedAsync(cycles, interval, delay, watched, others) is not { } missed)
            {
                return;
            }

            misses.Add(missed);
        }

        Assert.Fail(string.Join("; ", misses));
    }

    /// <returns>What went wrong, or null when every watched variable was asked for in every cycle after the first one.</returns>
    private static async Task<string?> MissedAsync(int cycles, int interval, int delay, Variable[] watched, Variable[] others)
    {
        using var folder = new TemporaryFolder();
        using var server = SimulatedServer.Start();
        ConcurrentQueue<(TimeSpan At, SimulatedRequest Request)> sent = new();
        long start = 0;
        foreach (var variable in watched.Concat(others))
        {
            server.Set(3, variable.Range.Start.Value, 1);
        }

        server.Behavior = async request =>
        {
            sent.Enqueue((Stopwatch.GetElapsedTime(Volatile.Read(ref start)), request));
            await Task.Delay(delay);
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

        Volatile.Write(ref start, Stopwatch.GetTimestamp());
        observer.Start(new(ProfileId.New(), ProfileName.Create("Plant").Value!, settings) { Variables = [.. watched, .. others] });
        await Task.Delay((cycles + 1) * interval, Token);
        var load = observer.Load;
        await observer.StopAsync();

        // The clock of the test starts a little before the one of the observation, so no request looks earlier than it is.
        var asked = sent.Select(one => ((int)(one.At.TotalMilliseconds / interval), one.Request)).ToList();
        var missing = Enumerable.Range(1, cycles - 1)
            .SelectMany(cycle => watched.Where(variable => !asked.Any(one => one.Item1 == cycle && Covers(one.Request, variable))).Select(_ => cycle))
            .ToList();
        return load is not { Share: < 0.80m } ? $"the load is {load?.Share}" : missing.Count > 0 ? $"{missing.Count} misses in cycles {string.Join(",", missing.Distinct())} at {load.Percent}%" : null;
    }

    private static bool Covers(SimulatedRequest request, Variable variable) =>
        request.Address <= variable.Range.Start.Value && variable.Range.Start.Value < request.Address + request.Quantity;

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
