using OpenModbus.Simulator;

using var server = SimulatedServer.Start(5020);
Console.WriteLine($"{SimulatedServer.Host}:{server.Port}");
Console.ReadLine();
