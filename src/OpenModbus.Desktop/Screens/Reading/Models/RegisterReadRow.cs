using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Screens.Reading;

internal sealed class RegisterReadRow(int address, int sentAddress, RegisterValue value, ReadingViewModel table) : ReadRow(address, sentAddress, table)
{
    public RegisterValue Value { get; private set; } = value;

    // Drawing the bits again is slow, so it happens only for another value.
    public override void Receive(ushort value)
    {
        if (value != Value.Unsigned)
        {
            Value = new(value);
            OnPropertyChanged(nameof(Value));
        }
    }
}
