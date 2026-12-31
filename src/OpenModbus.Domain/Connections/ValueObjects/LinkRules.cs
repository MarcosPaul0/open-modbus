namespace OpenModbus.Domain.Connections;

/// <summary>What a kind of connection asks of whoever uses it.</summary>
/// <param name="Repetitions">How many times a request is sent again when its answer is missing or wrong.</param>
/// <param name="ProvesDevice">Whether opening says nothing about the device, which must then answer before the connection counts as open.</param>
public sealed record LinkRules(int Repetitions, bool ProvesDevice);
