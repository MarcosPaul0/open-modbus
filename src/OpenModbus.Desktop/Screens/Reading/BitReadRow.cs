namespace OpenModbus.Desktop.Screens.Reading;

internal sealed record BitReadRow(int Address, int SentAddress, ushort Value) : ReadRow(Address, SentAddress);
