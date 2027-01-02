using System.Globalization;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Notifications;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Localization;

internal sealed class PortugueseTexts : Texts
{
    public override string Connections => "Conexões";
    public override string Language => "Idioma";
    public override string OpenWindow => "Abrir";
    public override string Exit => "Sair";
    public override string GoesOnInTray => "O OpenModbus continua em execução";
    public override string GoesOnInTrayHint => "Ele fica na bandeja do sistema, lendo e avisando. Para encerrar, escolha Sair no menu do ícone";
    public override string OtherInstanceSilent => "O OpenModbus já está em execução, mas não responde. Encerre-o e tente de novo";
    public override string OpenLogFolder => "Abrir pasta do log";
    public override string LogFolderHint => "Quedas da conexão, variáveis recusadas e outros erros, sem os valores lidos";
    public override string Version(string number) => $"Versão {number}";
    public override string FolderNotOpened(string path) => $"Não foi possível abrir a pasta. Ela fica em {path}";
    public override string StartWithSystem => "Iniciar com o sistema";
    public override string StartWithSystemHint => "O OpenModbus inicia na bandeja quando você entra no sistema e continua com a conexão que estava aberta";
    public override string SystemStartNotChanged(bool isEnabled) => isEnabled
        ? "Não foi possível ativar o início com o sistema: o sistema recusou"
        : "Não foi possível desativar o início com o sistema: o sistema recusou";
    public override string SendTestNotification => "Enviar notificação de teste";
    public override string SendTestNotificationHint => "Mostra se os alertas conseguem chamar você por este sistema";
    public override string TestNotification => "Notificação de teste";
    public override string TestNotificationHint => "Os alertas do OpenModbus vão aparecer assim";
    public override string NotificationAccepted => "O sistema aceitou a notificação. Se ela não apareceu, veja as configurações de notificação do sistema";
    public override string NotificationNotSent(NotificationFailure failure) => failure switch
    {
        NotificationFailure.Unavailable => "A notificação não foi enviada: este sistema está sem serviço de notificações",
        NotificationFailure.Refused => "A notificação não foi enviada: o sistema a recusou",
        NotificationFailure.NoAnswer => "A notificação não foi enviada: o sistema não respondeu a tempo",
        _ => throw new ArgumentOutOfRangeException(nameof(failure)),
    };
    public override string NotificationsMissing => "As notificações não estão chegando até você. O que dispara continua indo para a lista abaixo";
    public override string Settings => "Configurações";
    public override string Host => "Host";
    public override string Port => "Porta";
    public override string UnitId => "Unit ID";
    public override string ConnectionType => "Tipo";
    public override string Tcp => "TCP";
    public override string Rtu => "RTU";
    public override string SerialPort => "Porta serial";
    public override string SerialPortRequired => "Informe o nome de uma porta serial";
    public override string NoSerialPort => "Nenhuma porta serial encontrada. Conecte o adaptador ou digite o nome.";
    public override string Speed => "Velocidade (bps)";
    public override string Parity => "Paridade";

    public override string ParityName(SerialParity parity) => parity switch
    {
        SerialParity.Even => "Par",
        SerialParity.Odd => "Ímpar",
        SerialParity.None => "Nenhuma",
        _ => throw new ArgumentOutOfRangeException(nameof(parity)),
    };

    public override string DataBits => "Bits de dados";
    public override string StopBits => "Bits de parada";
    public override string Timeout => "Timeout (ms)";
    public override string Connected => "Conectada";
    public override string Reconnecting => "Reconectando";
    public override string Disconnect => "Desconectar";
    public override string Connect => "Conectar";
    public override string BackToConnections => "← Conexões";
    public override string DisconnectTitle => "Desconectar?";
    public override string DisconnectWarning(string connection) => $"\"{connection}\" será desconectada.";
    public override string NotConnected(string connection, string reason) => $"Não foi possível conectar \"{connection}\". {reason}.";
    public override string Test => "Testar conexão";
    public override string TestSucceeded => "Conexão bem-sucedida";
    public override string TestFailed(string cause) => $"O teste de conexão falhou. {cause}";
    public override string TestNoAnswer(int unit, int milliseconds) => $"Conectado, mas o Unit ID {unit} não respondeu em {milliseconds} ms";
    public override string HostRequired => "Informe um nome ou endereço IP";
    public override string AcceptedRange(int min, int max) => $"De {min} a {max}";

    public override string ConnectionName => "Nome";
    public override string NewConnection => "Nova conexão";
    public override string NoConnectionSaved => "Nenhuma conexão salva ainda";
    public override string Save => "Salvar";
    public override string ConnectionSaved => "Conexão salva";
    public override string Discard => "Descartar";
    public override string DiscardTitle => "Descartar as alterações?";
    public override string DiscardWarning => "O que você digitou não foi salvo.";
    public override string KeepEditing => "Continuar editando";
    public override string EditConnection => "Editar conexão";
    public override string Edit => "Editar";
    public override string StopTest => "Parar teste";
    public override string MoreActions => "Mais ações";
    public override string Duplicate => "Duplicar";
    public override string Remove => "Remover";
    public override string CopyMarker => " (cópia)";
    public override string RemoveWarning => "Isto não pode ser desfeito.";
    protected override string VariablesRemoved(int count) => count == 1 ? "1 variável também será removida." : $"{count} variáveis também serão removidas.";
    public override string RemoveTitle(string connection) => $"Remover \"{connection}\"?";
    public override string ConfigurationNewer => "Uma versão mais nova do aplicativo salvou este arquivo";
    public override string AccessDenied => "O sistema operacional negou o acesso ao arquivo";
    public override string CannotOpenFile => "Não foi possível abrir o arquivo";
    public override string DiskFull => "O disco está cheio";
    public override string FileInUse => "Outro programa está usando o arquivo";
    public override string ChangedElsewhere => "Outra janela alterou esta conexão";
    public override string FileDamaged => "O arquivo está corrompido";
    public override string FileFailed => "Não foi possível ler ou gravar o arquivo";
    public override string NotSaved(string reason) => $"Não foi salvo. {reason}.";
    public override string ConfigurationDamaged(string copy) => $"A configuração salva estava corrompida, e o aplicativo abriu sem ela. Uma cópia está em {copy}";
    public override string ConfigurationBlocked(string reason) => $"A configuração salva não pode ser usada. {reason}. Ela foi mantida como está, e nada pode ser salvo até o aplicativo ser aberto de novo.";
    public override string Export => "Exportar…";
    public override string ExportAll => "Exportar todas…";
    public override string Import => "Importar…";
    public override string NoFilePicker => "O sistema não conseguiu oferecer um arquivo deste computador";
    public override string NotAProfileFile => "Este não é um arquivo de conexões do OpenModbus";
    public override string ProfileFileNewer => "Uma versão mais nova do aplicativo exportou este arquivo";
    public override string ProfileFileEmpty => "O arquivo não tem nenhuma conexão";
    public override string NotExported(string reason) => $"Não foi exportado. {reason}.";
    public override string NotImported(string reason) => $"Nada foi importado. {reason}.";
    public override string ProfilesExported(int count) => $"Conexões exportadas: {count}";
    public override string ProfilesImported(int count) => $"Conexões importadas: {count}";
    public override string InvalidProfile(int position, string? name) => name is null ? $"A conexão {position} do arquivo é inválida" : $"A conexão {position} do arquivo, \"{name}\", é inválida";
    public override string NameInUse => "Outra conexão já tem este nome";
    public override string NameLength(int max) => $"De 1 a {max} caracteres";

    public override string Variables => "Variáveis";
    public override string NewVariable => "Nova variável";
    public override string EditVariable => "Editar variável";
    public override string OptionalDescription => "Descrição (opcional)";
    public override string ObserveAfterSaving => "Observar esta variável";
    public override string VariableSaved => "Variável salva";
    public override string NoVariableTitle => "Nada está sendo observado ainda";
    public override string NoVariableText(int milliseconds) => $"Uma variável dá nome a um endereço do dispositivo e mostra aqui o seu valor, atualizado {(milliseconds == 1000 ? "a cada segundo" : $"a cada {milliseconds} ms")}.";
    public override string Interval => "Intervalo de leitura (ms)";
    public override string IntervalHint => "Para toda variável sem intervalo próprio";
    public override string OptionalInterval => "Intervalo de leitura (ms, opcional)";
    public override string BlankInterval(int milliseconds) => $"Vazio usa o da conexão: {milliseconds} ms";
    public override string BlankOrRange(int min, int max) => $"Vazio, ou de {min} a {max}";
    public override string EveryInterval(int milliseconds) => $"A cada {milliseconds} ms";
    public override string EveryIntervalOfConnection(int milliseconds) => $"A cada {milliseconds} ms (conexão)";
    public override string Advanced => "Avançado";
    public override string GroupNeighbors => "Ler variáveis vizinhas juntas";
    public override string LargestGap => "Maior lacuna (endereços)";
    public override string LargestGapHint => "Endereços sem uso lidos para unir duas variáveis";
    public override string MaxRegisters => "Registradores por requisição";
    public override string MaxBits => "Bits por requisição";
    public override string VariableTooLarge(string variable, int registers) => $"A variável \"{variable}\" tem {registers} registradores";
    public override string LargerThanLimit(int registers, int limit) => $"São {registers} registradores, e o limite da conexão é {limit}";
    public override string PickFromReading => "Procurar endereços em uma leitura avulsa";
    public override string WaitingForValue => "Aguardando o primeiro valor…";
    public override string OutOfDate => "Desatualizado";
    public override string LastValueAt(string time) => $"Último valor às {time}";
    public override string Paused => "Pausada";
    public override string Pause => "Pausar";
    public override string Resume => "Retomar";
    public override string PauseAll => "Pausar todas";
    public override string ResumeAll => "Retomar todas";
    public override string SearchVariables => "Buscar por nome, descrição ou endereço";
    public override string ShowVariables => "Variáveis a mostrar";
    public override string StateFilter(VariableState state) => state switch
    {
        VariableState.Observed => "Observadas",
        VariableState.WithProblem => "Com problema",
        VariableState.Paused => "Pausadas",
        _ => "Todas",
    };
    public override string ShownOf(int shown, int all) => $"{shown} de {all}";
    public override string NoMatchTitle => "Nenhuma variável para mostrar";
    public override string NoMatchText => "Nenhuma variável corresponde à busca e ao estado selecionado.";
    public override string ClearFilter => "Limpar filtro";
    public override string SortedHeader(string header, bool isDescending) => $"{header}, {(isDescending ? "ordem decrescente" : "ordem crescente")}";
    protected override string DateFormat => "dd/MM/yyyy";
    public override string Reconnect => "Reconectar";
    public override string NotReconnected(string reason) => $"Não foi possível reconectar. {reason}.";
    public override string NextAttempt(int attempt, int seconds) => $"Tentativa {attempt} em {seconds} s";
    public override string RunningAttempt(int attempt) => $"Tentativa {attempt}: aguardando o servidor…";
    public override string Dropped(string reason) => $"A conexão foi encerrada. {reason}.";
    public override string DroppedBy(string variable, string reason) => $"A conexão caiu ao ler \"{variable}\". {reason}.";
    public override string DroppedByGroup(string addresses, string reason) => $"A conexão caiu ao ler {addresses}. {reason}.";
    public override string ReadSummary(int variables, int requests) => $"{variables} {(variables == 1 ? "variável" : "variáveis")} em {requests} {(requests == 1 ? "requisição" : "requisições")}";
    public override string Load(EstimatedLoad load) => load.Share < 0.01m ? "carga abaixo de 1%" : $"carga {load.Percent}%";
    public override string? LoadWarning(LoadLevel level) => level switch
    {
        LoadLevel.MayBeLate => "As leituras podem atrasar: o dispositivo fica ocupado quase o tempo todo.",
        LoadLevel.Impossible => "O dispositivo não consegue cumprir os intervalos. Aumente-os ou pause variáveis.",
        _ => null,
    };
    protected override string AddressesOf(string area, int first, int last) => first == last ? $"{area} {first}" : $"{area} {first} a {last}";
    public override string NotObserved => "Não observada";
    public override string Observed => "Observada";
    public override string Observe => "Observar";

    public override string Alerts => "Alertas";
    public override string NewAlert => "Novo alerta";
    public override string EditAlert => "Editar alerta";
    public override string AlertSaved => "Alerta salvo";
    public override string AlertNameInUse => "Outro alerta desta conexão tem esse nome";
    public override string NoAlertTitle => "Nenhum alerta ainda";
    public override string NoAlertText => "Um alerta acompanha as variáveis observadas e avisa quando acontece o que você descreveu.";
    public override string NoComparableVariable => "Esta conexão ainda não tem uma variável que possa ser comparada. Crie uma em Variáveis.";
    public override string SessionTitle => "Disparados nesta sessão";
    public override string NoEventText => "Os alertas que disparam enquanto o aplicativo está aberto aparecem aqui. A lista começa vazia a cada abertura.";
    public override string ClearSession => "Limpar";
    public override string AlertsNotSeen(string count) => $"Alertas, {count} não vistos";
    public override string VariableLabel => "Variável";
    public override string VariableRequired => "Escolha uma variável";
    public override string ComparisonLabel => "Condição";
    public override string NoCurrentValue => "sem valor atual";
    protected override string ConditionMet => "atendida";
    protected override string ConditionNotMet => "não atendida";
    protected override string ConditionUnknown => "sem valor anterior";
    public override string ComparisonName(ComparisonKind kind) => kind switch
    {
        ComparisonKind.ChangesToTrue => "Muda para verdadeiro",
        ComparisonKind.ChangesToFalse => "Muda para falso",
        ComparisonKind.AnyChange => "Qualquer mudança",
        ComparisonKind.Greater => "Maior que",
        ComparisonKind.Less => "Menor que",
        ComparisonKind.Equal => "Igual a",
        ComparisonKind.Inside => "Dentro da faixa",
        ComparisonKind.Outside => "Fora da faixa",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public override string AddCondition => "Adicionar condição";
    public override string AddGroup => "Adicionar grupo";
    public override string RemoveCondition => "Remover condição";
    public override string AnyChangeHint => "Um alerta de qualquer mudança tem uma única condição.";
    public override string GroupLabel => "Como as condições deste grupo se combinam";
    public override string GroupsLabel => "Como os grupos se combinam";
    public override string JoiningName(Joining joining) => joining == Joining.All ? "E: tudo precisa ser verdadeiro" : "OU: basta um ser verdadeiro";
    public override string UpperLimit => "Até";
    public override string Hysteresis => "Histerese";
    public override string HysteresisHint => "Quanto o valor precisa voltar para a condição terminar";
    public override string LimitAccepted => "Um número de até 1E+27, com até 10 casas decimais";
    public override string LimitsReversed => "Precisa ser maior que o limite inferior";
    public override string HysteresisAccepted => "0 ou um número positivo, com até 10 casas decimais";
    public override string HysteresisOutside => "No máximo metade da distância entre os limites, senão a condição nunca terminaria";
    public override string TimeInCondition => "Tempo na condição (s)";
    public override string TimeInConditionHint => "O alerta só dispara depois de ficar verdadeiro por esse tempo";
    public override string TimeBetween => "Tempo entre notificações (s)";
    public override string TimeBetweenHint => "Um disparo dentro desse tempo só aparece na lista";
    public override string AlertStateName(AlertState state) => state switch
    {
        AlertState.Disabled => "Desativado",
        AlertState.Waiting => "Aguardando",
        AlertState.Normal => "Normal",
        AlertState.Active => "Ativo",
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    public override string SilenceAlert => "Silenciar";
    public override string SilenceFifteenMinutes => "Por 15 minutos";
    public override string SilenceOneHour => "Por 1 hora";
    public override string SilenceEightHours => "Por 8 horas";
    public override string SilenceOneDay => "Por 24 horas";
    public override string EndSilence => "Encerrar silêncio";
    public override string SilencedUntil(string moment) => $"Silenciado até {moment}";
    public override string Enable => "Ativar";
    public override string Disable => "Desativar";
    protected override string Reason(Unavailability reason) => reason switch
    {
        Unavailability.NotObserved => "não observada",
        Unavailability.Paused => "pausada",
        Unavailability.Waiting => "aguardando o primeiro valor",
        Unavailability.OutOfDate => "desatualizada",
        Unavailability.Refused => "o dispositivo responde com exceção",
        _ => throw new ArgumentOutOfRangeException(nameof(reason)),
    };

    protected override string InAlerts(string names) => $"Nos alertas: {names}";
    protected override string ActiveAlerts(string names) => $"Ativos: {names}";

    public override string CommunicationLost => "Comunicação perdida";
    public override string CommunicationRestored => "Comunicação restabelecida";
    public override string OtherAlerts(int count) => $"Outros {count} alertas dispararam";
    public override string OtherAlertsHint => "Veja em Alertas";
    protected override string AndMore(int count) => $"e mais {count}";
    protected override string AtTime(string fact, string time) => $"{fact} às {time}";
    public override string CommunicationAlert => "Comunicação";
    public override string EditCommunicationAlert => "Editar alerta de comunicação";
    public override string NewsLabel => "O que avisar";
    public override string NewsName(CommunicationNews news) => news switch
    {
        CommunicationNews.Both => "Perda e retorno",
        CommunicationNews.Loss => "Só a perda",
        CommunicationNews.Return => "Só o retorno",
        _ => throw new ArgumentOutOfRangeException(nameof(news)),
    };

    public override string TimeGone => "Tempo sem comunicação (s)";
    public override string TimeGoneHint => "Uma perda que termina antes disso não é avisada";
    public override string Answering => "O dispositivo voltou a responder";
    protected override string GoneFor(string time) => $"Sem comunicação por {time}";
    public override string? NotDelivered(Delivery delivery) => delivery switch
    {
        Delivery.Notified => null,
        Delivery.Silenced => "Silenciado",
        Delivery.TooSoon => "Não notificado",
        _ => throw new ArgumentOutOfRangeException(nameof(delivery)),
    };

    public override string ComparedAsShown(int decimals) => decimals == 1 ? "Comparado com 1 casa decimal, como é mostrado" : $"Comparado com {decimals} casas decimais, como é mostrado";
    protected override string LimitLabel(bool isRange) => isRange ? "De" : "Valor";
    protected override string Range(string low, string high) => $"{low} a {high}";
    protected override string UsedByAlerts(string alerts) => $"Comparada por {alerts}. Altere ou remova o alerta antes";
    protected override string AlertsRemoved(int count) => count == 1 ? "1 alerta que a usa também será removido." : $"{count} alertas que a usam também serão removidos.";
    protected override string And => "E";
    protected override string Or => "OU";

    protected override string ObservedAs(string variables) => $"Já observado: {variables}. Clique para ver";
    public override string VariableExists(string variable) => $"\"{variable}\" já lê este endereço da mesma forma";
    public override string VariableNameInUse => "Outra variável desta conexão já tem este nome";
    public override string TextLength(int max) => $"Até {max} caracteres";
    public override NumberFormatInfo Numbers { get; } = new() { NumberDecimalSeparator = "," };
    public override string TestReading => "Testar leitura";
    public override string TestResult => "Valor lido";
    public override string CannotTest => "Sem conexão para testar";
    public override string InterpretationLabel => "Interpretação";
    public override string Scale => "Escala";
    public override string ScaleAccepted => "De -1.000.000.000 a 1.000.000.000, com até 10 casas decimais e diferente de 0";
    public override string Offset => "Offset";
    public override string OffsetAccepted => "De -1.000.000.000 a 1.000.000.000, com até 10 casas decimais";
    public override string Unit => "Unidade (opcional)";
    public override string Decimals => "Casas decimais (opcional)";
    public override string AsciiText => "Texto ASCII";
    public override string SingleBit => "Um bit";
    public override string OrderLabel => "Ordem dos bytes e das palavras";
    public override string Registers => "Registradores";
    public override string RegistersHint => "2 caracteres em cada um";
    public override string SwapsBytes => "Trocar os dois bytes de cada registrador";
    public override string BitHint => "0 é o menos significativo";
    public override string StateHint => "É lido como 0 ou 1, sem interpretação.";
    public override string TextOfRegisters(int registers) => $"texto, {registers} reg.";
    protected override string UnsignedInteger(int bits) => $"Inteiro sem sinal, {bits} bits";
    protected override string SignedInteger(int bits) => $"Inteiro com sinal, {bits} bits";
    protected override string FloatingPoint(int bits) => $"Ponto flutuante, {bits} bits";
    public override string OrderDetail(RegisterOrder order) => order switch
    {
        RegisterOrder.Abcd => "Como recebido",
        RegisterOrder.Cdab => "Palavras invertidas",
        RegisterOrder.Badc => "Bytes trocados",
        RegisterOrder.Dcba => "Palavras e bytes",
        _ => throw new ArgumentOutOfRangeException(nameof(order)),
    };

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
    public override string Cancel => "Cancelar";
    public override string Running => "Aguardando o dispositivo…";
    public override string Updating(int milliseconds) => $"Atualizando a cada {milliseconds} ms";
    public override string Stop => "Parar";
    public override string ReadingPaused => "Pausada. Estes são os últimos valores lidos.";
    public override string NothingRead => "Nada foi lido ainda";

    public override string SentAddress => "Endereço enviado";
    public override string Value => "Valor";
    public override string Unsigned => "Sem sinal";
    public override string Signed => "Com sinal";
    public override string Hexadecimal => "Hex";
    public override string Bits => "Bits";
    public override string HostNotFound => "Host não encontrado";
    public override string Refused => "O servidor recusou a conexão";
    public override string NetworkUnreachable => "A rede ou o servidor está inacessível";
    public override string ConnectTimeout(int milliseconds) => $"A conexão não abriu em {milliseconds} ms";
    public override string ResponseTimeout(int milliseconds) => $"O dispositivo não respondeu em {milliseconds} ms";
    public override string ClosedByServer => "O servidor fechou a conexão";
    public override string MalformedResponse => "A resposta do dispositivo está malformada";
    public override string DeviceUnreachable => "O gateway não alcançou o dispositivo";
    public override string PortNotFound(string port) => $"A porta serial {port} não existe";
    public override string PortInUse(string port) => $"A porta serial {port} está em uso por outro programa";
    public override string PortDenied(string port) => $"Sem permissão para usar a porta serial {port}";
    public override string PortLost(string port) => $"A porta serial {port} desapareceu";
    protected override string PortGroup => "No Linux, seu usuário precisa pertencer ao grupo dono da porta";
    public override string Cancelled => "Cancelado";
    public override string ConnectionFailed => "A conexão falhou";

    public override string DeviceException(byte code) => $"Exceção {code:X2}: {ExceptionName(code)}";

    private static string ExceptionName(byte code) => code switch
    {
        0x01 => "Função inválida",
        0x02 => "Endereço de dados inválido",
        0x03 => "Valor de dados inválido",
        0x04 => "Falha no dispositivo servidor",
        0x05 => "Confirmação: o dispositivo ainda processa a requisição",
        0x06 => "Dispositivo servidor ocupado",
        0x08 => "Erro de paridade na memória",
        0x0A => "Caminho do gateway indisponível",
        0x0B => "O dispositivo atrás do gateway não respondeu",
        _ => "Exceção desconhecida",
    };
}
