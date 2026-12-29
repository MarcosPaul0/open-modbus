namespace OpenModbus.Desktop.Screens.Connections;

internal sealed record BitReadRow(int Address, int SentAddress, ushort Value) : ReadRow(Address, SentAddress);
