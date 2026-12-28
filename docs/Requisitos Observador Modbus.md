# Requisitos: Observador Modbus

28 de dez. de 2026 · @Marcos

O Observador Modbus é um aplicativo desktop multiplataforma que lê registros de um servidor Modbus, TCP ou RTU, mostra os valores ao vivo e notifica o usuário quando uma condição é atingida.

## Escopo do MVP

O MVP apenas lê: nenhuma função de escrita Modbus é exposta ao usuário.

**Incluído**

- Conexão com um servidor Modbus por vez, TCP ou RTU
- Leitura dos quatro tipos de dado do Modbus
- Seleção de variáveis para observação, com intervalo configurável
- Alertas por condição, com notificação do sistema operacional
- Monitoramento com a janela fechada, pela bandeja do sistema
- Windows, Linux e macOS

**Fora do MVP**

- Conexões simultâneas com vários servidores
- Gráfico ao vivo
- Escrita em coils ou registros
- Histórico persistente de leituras e de alertas
- Envio de notificações a outras aplicações
- Modbus ASCII e RTU sobre TCP

## Decisões técnicas

A stack é C# de ponta a ponta, com .NET 10 e Avalonia, com componentes próprios compostos no estilo do shadcn/ui. Ela aproveita a experiência existente em C# e evita empacotar um navegador junto com o aplicativo.

| Tema | Escolha | Motivo | Ponto de atenção |
| --- | --- | --- | --- |
| Linguagem e runtime | C# com .NET 10 | Linguagem em que o desenvolvedor tem mais experiência | Nenhum relevante |
| Interface | [Avalonia 12](https://avaloniaui.net/avalonia) | Um só processo e uma só linguagem; roda em Windows, Linux e macOS; licença MIT | Usa XAML, não HTML |
| Componentes | Componentes próprios, no código do projeto | Peças pequenas que se combinam, com controle total do código, como no shadcn/ui | Exige criar a base antes das telas; começar só pelo que o MVP usa |
| Protocolo | [FluentModbus](https://www.nuget.org/packages/FluentModbus) | Cliente TCP e RTU com FC01 a FC04; licença MIT | Última versão é de março de 2025, então fica atrás de uma interface própria |
| Configuração | Arquivo JSON local | Fácil de exportar, versionar e copiar | Precisa de número de versão para migração |

## Arquitetura

Cada alerta vira um evento interno, e a notificação do sistema é só o primeiro canal que o entrega. Novas integrações entram como canais adicionais, sem alterar leitura nem regras.

![Diagram: O núcleo emite eventos; cada canal só os entrega (arquitetura · tracejado = após o MVP)](images/chart-470e4a7d943112b4.png)

+ Núcleo .NET
  + Leitor da conexão ativa · Monta o plano de leitura, agenda e reconecta
  + Decodificação e estado atual · Tipo, ordem de bytes, escala e qualidade de cada variável
  + Motor de alertas (highlighted) · Avalia as regras e emite eventos
+ Servidor Modbus TCP · Rede Ethernet
+ ou servidor Modbus RTU · Porta serial
+ Interface desktop · Valores ao vivo
+ Notificação do sistema · Canal do MVP
+ Webhook, MQTT (dashed) · Canais futuros
+ Servidor Modbus TCP → Leitor da conexão ativa
+ ou servidor Modbus RTU → Leitor da conexão ativa
+ Leitor da conexão ativa → Decodificação e estado atual
+ Decodificação e estado atual → Motor de alertas
+ Decodificação e estado atual → Interface desktop
+ Motor de alertas → Notificação do sistema
+ Motor de alertas ⇢ Webhook, MQTT

## Organização da interface

A interface segue a forma de composição do shadcn/ui: uma pasta de componentes base serve o projeto inteiro, e cada tela tem sua própria pasta de componentes específicos.

```text
src/
  ObservadorModbus.Core/          leitura, plano e alertas
  ObservadorModbus.Desktop/
    Components/
      Ui/                         base, usada no projeto inteiro
        Button/
        Card/
        Dialog/
        Input/
        Select/
        Table/
        Badge/
      Shared/                     do domínio, usados em várias telas
        QualityBadge/
    Screens/
      Connections/
        ConnectionsView.axaml
        ConnectionsViewModel.cs
        Components/               só desta tela
          ConnectionForm/
          SerialPortSelect/
      Variables/
        VariablesView.axaml
        VariablesViewModel.cs
        Components/
          VariablesTable/
          VariableForm/
          LoadIndicator/
      Alerts/
        AlertsView.axaml
        AlertsViewModel.cs
        Components/
          AlertRuleForm/
          SessionAlertList/
```

| Pasta | O que contém | Pode usar |
| --- | --- | --- |
| Components/Ui | Peças genéricas, sem conhecer Modbus, telas ou ViewModels | Só outras peças de Ui |
| Components/Shared | Componentes do domínio usados em duas ou mais telas | Ui |
| Screens/(tela)/Components | Componentes de uma única tela | Ui e Shared |

- **Composição:** componentes maiores são formados por partes. Um Card, por exemplo, reúne CardHeader, CardContent e CardFooter, e a tela decide o que colocar em cada uma.
- **Variações:** estilo e tamanho são opções do mesmo componente, como um Button padrão, contornado ou destrutivo. Não se cria um componente novo para cada variação.
- **Promoção:** um componente nasce na pasta da tela. Quando uma segunda tela precisa dele, vai para Shared ou, se for genérico, para Ui.
- **Isolamento:** uma tela nunca usa componentes da pasta de outra tela.

## Requisitos funcionais

Todos os requisitos abaixo pertencem ao MVP.

### Conexões

| ID | Requisito |
| --- | --- |
| RF-01 | Cadastrar, editar, duplicar e remover perfis de conexão TCP e RTU, cada um com nome e com suas próprias variáveis e alertas. |
| RF-02 | Configurar em TCP: host, porta (padrão 502), Unit ID e timeout. |
| RF-03 | Configurar em RTU: porta serial (escolhida em lista), velocidade, paridade, bits de dados, bits de parada, Unit ID e timeout. |
| RF-04 | Manter um único perfil ativo por vez; ativar outro encerra a leitura do anterior. |
| RF-05 | Enviar uma requisição por vez ao servidor, em TCP e em RTU. |
| RF-06 | Mostrar o estado da conexão e reconectar sozinho, com espera crescente entre tentativas. |
| RF-07 | Testar uma conexão antes de salvá-la. |

### Leitura e interpretação

| ID | Requisito |
| --- | --- |
| RF-08 | Ler coils (FC01), discrete inputs (FC02), holding registers (FC03) e input registers (FC04). |
| RF-09 | Fazer leitura avulsa de uma faixa de endereços e escolher nela o que observar. |
| RF-10 | Interpretar registros como inteiro de 16, 32 ou 64 bits (com e sem sinal), float de 32 ou 64 bits, texto ASCII ou bit individual. |
| RF-11 | Escolher a ordem de bytes e de words nos valores que ocupam mais de um registro. |
| RF-12 | Aplicar escala, offset, unidade e casas decimais ao valor exibido. |
| RF-13 | Aceitar endereços com base 0 ou base 1 e mostrar o endereço enviado ao dispositivo. |
| RF-14 | Exibir exceções Modbus com código e descrição, sem encerrar a conexão. |

### Observação

| ID | Requisito |
| --- | --- |
| RF-15 | Definir livremente variáveis com nome, tipo, endereço e interpretação, e escolher quais delas serão observadas. |
| RF-16 | Definir um intervalo padrão por conexão e um intervalo próprio por variável. |
| RF-17 | Montar sozinho as requisições para qualquer combinação de variáveis, conforme a seção Algoritmo de leitura, com opção de desativar o agrupamento. |
| RF-18 | Mostrar valor atual, horário da última leitura válida e qualidade: boa, desatualizada ou com erro. |
| RF-19 | Pausar e retomar uma variável ou todas de uma vez. |
| RF-20 | Filtrar e ordenar a lista de variáveis. |
| RF-21 | Mostrar a carga estimada da configuração e avisar quando os intervalos pedidos não puderem ser cumpridos. |
| RF-22 | Salvar a configuração, restaurá-la na abertura e permitir exportar e importar. |

### Alertas

| ID | Requisito |
| --- | --- |
| RF-23 | Em valores booleanos, alertar ao mudar para true, ao mudar para false ou em qualquer mudança. |
| RF-24 | Em valores numéricos, alertar quando for maior, menor, igual, dentro ou fora de uma faixa. |
| RF-25 | Disparar uma vez quando a condição passa a ser verdadeira; só disparar de novo depois que ela deixar de ser. |
| RF-26 | Disparar também se a condição já for verdadeira na primeira leitura após abrir o aplicativo. |
| RF-27 | Configurar por alerta: histerese, tempo mínimo na condição e tempo mínimo entre notificações. |
| RF-28 | Alertar sobre perda e retorno de comunicação. |
| RF-29 | Enviar notificação nativa com nome do alerta, variável, valor e horário. |
| RF-30 | Ativar, desativar ou silenciar um alerta por um período. |
| RF-31 | Listar os alertas da sessão atual, mantidos só em memória e apagados ao sair. |

### Segundo plano

| ID | Requisito |
| --- | --- |
| RF-32 | Continuar lendo e alertando com a janela fechada, com ícone na bandeja para abrir, pausar e sair. |
| RF-33 | Onde não houver bandeja, minimizar a janela em vez de escondê-la. |
| RF-34 | Oferecer início automático com o sistema, desativado por padrão. |
| RF-35 | Permitir uma única instância por usuário, para evitar disputa pela porta serial. |

## Algoritmo de leitura

O aplicativo transforma as variáveis escolhidas em um plano com poucas requisições e só o recalcula quando a configuração muda. O custo que mais pesa no Modbus é o número de requisições, não o de registros lidos.

### Como o plano é montado

1. **Normalizar:** converter cada variável em função Modbus, endereço inicial, tamanho e intervalo. Variáveis que usam o mesmo endereço compartilham a leitura.
2. **Separar:** agrupar por função (FC01 a FC04), pois uma requisição lê um só tipo de dado.
3. **Ordenar e juntar:** percorrer os endereços em ordem e unir vizinhos enquanto a lacuna compensar e o limite não for excedido. O custo é O(n log n).
4. **Respeitar limites:** no máximo 2.000 bits ou 125 registros por requisição, com limite menor configurável para servidores mais restritos.
5. **Não dividir valores:** um valor de 32 ou 64 bits ou um texto é sempre lido em uma única requisição, para não misturar instantes diferentes. Textos que passam do limite são recusados no cadastro.

**Quando uma lacuna compensa:** ler endereços não usados vale a pena se custar menos que abrir outra requisição. Em RTU, uma requisição extra custa cerca de 20 caracteres na linha, o equivalente a 10 registros, mais o tempo de resposta do servidor. O padrão proposto é aceitar lacunas de até 10 registros em RTU e 50 em TCP, ambos configuráveis.

### Como o plano é executado

- **Intervalos diferentes:** a cada ciclo, o plano reúne só as variáveis vencidas. Os ciclos partem de uma base comum, então leituras de 1 s e 5 s coincidem e são agrupadas.
- **Atraso:** a requisição com prazo mais próximo sai primeiro. Ciclos perdidos são descartados, nunca enfileirados.
- **Carga estimada:** é a soma de tempo médio da requisição ÷ intervalo. O aplicativo avisa acima de 80%; acima de 100%, os intervalos não podem ser cumpridos.
- **Endereço inválido:** se um bloco agrupado receber a exceção 02, ele é dividido ao meio até isolar o endereço recusado. O plano memoriza o resultado, e as variáveis válidas seguem sendo lidas.

### Exemplo

Sete variáveis em TCP viram três requisições por ciclo de 1 s, em vez de seis. A variável de 5 s não acrescenta nenhuma.

| Variáveis | Intervalo | Requisição gerada |
| --- | --- | --- |
| Holding 100 (uint16), 101 (float de 32 bits) e 106 (uint16) | 1 s | FC03, endereços 100 a 106 |
| Holding 103 (uint16) | 5 s | Incluída na requisição acima |
| Holding 400 (int32) | 1 s | FC03, endereços 400 e 401 |
| Coils 5 e 20 | 1 s | FC01, endereços 5 a 20 |

## Requisitos não funcionais

Os números são metas iniciais propostas, a confirmar com um protótipo.

| ID | Tema | Requisito |
| --- | --- | --- |
| RNF-01 | Capacidade | Observar 500 variáveis em um servidor TCP com intervalo de 1 s, sempre que a carga estimada ficar abaixo de 80%. |
| RNF-02 | Intervalo | Aceitar no mínimo 100 ms em TCP; em RTU, o mínimo real depende da velocidade serial e do número de requisições. |
| RNF-03 | Tempo de alerta | Emitir a notificação em até 500 ms após a leitura que a causou, sem contar o tempo mínimo na condição. |
| RNF-04 | Estabilidade | Rodar 72 h seguidas sem travar e sem crescimento contínuo de memória. |
| RNF-05 | Interface | Continuar respondendo durante timeouts e reconexões. |
| RNF-06 | Plataformas | Rodar em Windows, Linux e macOS, com um instalador para cada um. |
| RNF-07 | Arquitetura | Manter o núcleo de leitura e alertas sem dependência da interface e testável com um servidor Modbus simulado. |
| RNF-08 | Segurança | Não enviar escrita Modbus e não abrir portas de rede no MVP. |
| RNF-09 | Diagnóstico | Gravar log local de erros com rotação e tamanho limitado, sem registrar o histórico de valores. |
| RNF-10 | Composição | Montar as telas com os componentes base de Ui e respeitar as dependências entre pastas da seção Organização da interface, verificadas por teste automatizado. |
| RNF-11 | Planejamento | Recalcular o plano de leitura de 10.000 variáveis em até 100 ms, sem travar a interface. |

## Critérios de aceite

O MVP está pronto quando todos os cenários abaixo passam nos três sistemas.

- [ ] Uma conexão TCP e uma RTU, testadas uma de cada vez, leem os quatro tipos de dado.
- [ ] Um float de 32 bits conhecido aparece correto nas quatro combinações de ordem de bytes e words.
- [ ] Em milhares de configurações geradas ao acaso, o plano lê todas as variáveis observadas, respeita os limites e não divide nenhum valor.
- [ ] As sete variáveis do exemplo do algoritmo geram exatamente três requisições por ciclo de 1 s.
- [ ] Um endereço inválido no meio de um bloco marca só a própria variável com erro.
- [ ] Uma coil que passa de false para true gera uma única notificação, mesmo que continue em true por várias leituras.
- [ ] A mesma coil volta a false e depois a true, e gera uma nova notificação.
- [ ] Um valor que oscila perto do limite, dentro da histerese, não gera notificações repetidas.
- [ ] Ao desligar o servidor, as variáveis ficam desatualizadas e o alerta de comunicação dispara.
- [ ] Ao religar o servidor, a leitura volta sem ação do usuário.
- [ ] Com a janela fechada, um alerta ainda gera notificação.
- [ ] Ao reabrir o aplicativo, perfis, variáveis e alertas são restaurados.

## Evolução após o MVP

A ordem abaixo é uma sugestão; cada item exige requisitos próprios.

1. **Integração de notificações:** entregar os eventos de alerta a outras aplicações, por exemplo via webhook ou MQTT.
2. **Várias conexões simultâneas:** ler mais de um servidor ao mesmo tempo. O núcleo do MVP já deve isolar cada conexão em um leitor próprio, para que isso não exija reescrita.
3. **Histórico e gráficos:** guardar leituras e alertas depois de definir uma estratégia eficiente. Pontos a decidir: gravar só mudanças ou toda leitura, período de retenção, compactação e banco local.
4. **Escrita:** alterar coils e registros, com confirmação e permissão explícita por conexão.

## Questões em aberto

- [ ] Um Unit ID por perfil basta, ou haverá gateway com vários dispositivos atrás do mesmo endereço?
- [ ] Quais dispositivos reais, TCP e RTU, estarão disponíveis para teste?
- [ ] Como enviar notificações nativas nos três sistemas? Validar cedo com um protótipo, junto com a bandeja no Linux.

## Fontes

- [Avalonia: plataformas e licença](https://avaloniaui.net/avalonia)
- [FluentModbus no NuGet: funções, transportes e versão](https://www.nuget.org/packages/FluentModbus)
