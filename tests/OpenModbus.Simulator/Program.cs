using OpenModbus.Simulator;

using var server = SimulatorCommand.Start(args, Console.Out);
if (server is null)
{
    return 1;
}

await Task.Delay(Timeout.Infinite);
return 0;
