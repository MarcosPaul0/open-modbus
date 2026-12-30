namespace OpenModbus.Desktop.Screens.Reading;

internal sealed class BitReadRow(int address, int sentAddress, ushort value, ReadingViewModel table) : ReadRow(address, sentAddress, table)
{
    public ushort Value => value;
}
