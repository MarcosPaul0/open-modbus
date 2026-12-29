namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>One address of a finished read.</summary>
internal sealed record ReadRow(int Address, int SentAddress, ushort Value);
