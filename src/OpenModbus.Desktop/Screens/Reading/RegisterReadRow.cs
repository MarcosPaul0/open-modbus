using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Screens.Reading;

internal sealed record RegisterReadRow(int Address, int SentAddress, RegisterValue Value) : ReadRow(Address, SentAddress);
