namespace OpenModbus.Desktop.Localization;

internal sealed class PortugueseTexts : Texts
{
    public override string Connection => "Conexão";
    public override string Host => "Host";
    public override string Port => "Porta";
    public override string UnitId => "Unit ID";
    public override string Timeout => "Timeout (ms)";
    public override string Connected => "Conectado";
    public override string Disconnected => "Desconectado";
    public override string HostRequired => "Informe um nome ou endereço IP";
    public override string AcceptedRange(int min, int max) => $"De {min} a {max}";

    public override string Reading => "Leitura avulsa";
    public override string Area => "Tipo de dado";
    public override string Coils => "Coils (FC01)";
    public override string DiscreteInputs => "Discrete inputs (FC02)";
    public override string HoldingRegisters => "Holding registers (FC03)";
    public override string InputRegisters => "Input registers (FC04)";
    public override string Address => "Endereço";
    public override string AddressBase => "Base do endereço";
    public override string BaseZero => "Base 0";
    public override string BaseOne => "Base 1";
    public override string WillSendAddress(int address) => $"Enviado: {address}";
    public override string Quantity => "Quantidade";
    public override string Read => "Ler";
    public override string NothingRead => "Nada foi lido ainda";

    public override string SentAddress => "Endereço enviado";
    public override string Value => "Valor";
    public override string Unsigned => "Sem sinal";
    public override string Signed => "Com sinal";
    public override string Hexadecimal => "Hex";
    public override string Bits => "Bits";
    public override string ReadFailed => "A leitura falhou";
}
