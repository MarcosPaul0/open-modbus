using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Screens.Connections;

internal sealed record RegisterReadRow(int Address, int SentAddress, RegisterValue Value) : ReadRow(Address, SentAddress);
