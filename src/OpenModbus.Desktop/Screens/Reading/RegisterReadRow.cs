using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Screens.Reading;

internal sealed class RegisterReadRow(int address, int sentAddress, RegisterValue value, ReadingViewModel table) : ReadRow(address, sentAddress, table)
{
    public RegisterValue Value => value;
}
