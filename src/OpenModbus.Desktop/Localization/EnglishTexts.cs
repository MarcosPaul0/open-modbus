namespace OpenModbus.Desktop.Localization;

internal sealed class EnglishTexts : Texts
{
    public override string Connection => "Connection";
    public override string Host => "Host";
    public override string Port => "Port";
    public override string UnitId => "Unit ID";
    public override string Timeout => "Timeout (ms)";

    public override string Reading => "One-off reading";
    public override string Area => "Data type";
    public override string Coils => "Coils (FC01)";
    public override string DiscreteInputs => "Discrete inputs (FC02)";
    public override string HoldingRegisters => "Holding registers (FC03)";
    public override string InputRegisters => "Input registers (FC04)";
    public override string Address => "Address";
    public override string Quantity => "Quantity";
    public override string Read => "Read";

    public override string SentAddress => "Sent address";
    public override string Value => "Value";
    public override string ReadFailed => "The read failed";
}
