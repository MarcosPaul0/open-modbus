namespace OpenModbus.Application.Reading;

/// <summary>What the list of variables shows, and in which order. It never changes what is read.</summary>
/// <param name="Search">Text of the name, the description or the address. Blank finds everything.</param>
public sealed record VariableFilter(string Search, VariableState State, VariableOrder Order, bool IsDescending);
