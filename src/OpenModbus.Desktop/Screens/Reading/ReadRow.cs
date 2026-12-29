namespace OpenModbus.Desktop.Screens.Reading;

/// <summary>One address of a finished read, with the address in the base of that read.</summary>
internal abstract record ReadRow(int Address, int SentAddress);
