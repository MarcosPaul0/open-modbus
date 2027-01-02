namespace OpenModbus.Desktop.Screens.Reading;

internal sealed class BitReadRow(int address, int sentAddress, ushort value, ReadingViewModel table) : ReadRow(address, sentAddress, table)
{
    public ushort Value { get; private set; } = value;

    public override void Receive(ushort value)
    {
        if (value != Value)
        {
            Value = value;
            OnPropertyChanged(nameof(Value));
        }
    }
}
