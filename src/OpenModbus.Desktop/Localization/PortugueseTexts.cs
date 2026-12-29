namespace OpenModbus.Desktop.Localization;

internal sealed class PortugueseTexts : Texts
{
    public override string Connection => "Conexão";
    public override string Host => "Host";
    public override string Port => "Porta";
    public override string UnitId => "Unit ID";
    public override string Timeout => "Timeout (ms)";

    public override string Reading => "Leitura avulsa";
    public override string Area => "Tipo de dado";
    public override string Coils => "Coils (FC01)";
    public override string DiscreteInputs => "Discrete inputs (FC02)";
    public override string HoldingRegisters => "Holding registers (FC03)";
    public override string InputRegisters => "Input registers (FC04)";
    public override string Address => "Endereço";
    public override string Quantity => "Quantidade";
    public override string Read => "Ler";

    public override string SentAddress => "Endereço enviado";
    public override string Value => "Valor";
    public override string ReadFailed => "A leitura falhou";
}
