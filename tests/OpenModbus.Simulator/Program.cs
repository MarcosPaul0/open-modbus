using OpenModbus.Simulator;

using var server = SimulatorCommand.Start(args, Console.Out);
if (server is null)
{
    return 1;
}

await ProcessValues.RunAsync(server);
return 0;
