# OpenModbus

[English](README.md) · **Português**

[![Verificações de qualidade](https://github.com/MarcosPaul0/open-modbus/actions/workflows/quality-gates.yml/badge.svg?event=pull_request)](https://github.com/MarcosPaul0/open-modbus/actions/workflows/quality-gates.yml)
[![Cobertura de linhas: 95%](https://img.shields.io/badge/cobertura-95%25-brightgreen)](CLAUDE.md#commands)
[![Última versão](https://img.shields.io/github/v/release/MarcosPaul0/open-modbus?label=vers%C3%A3o)](https://github.com/MarcosPaul0/open-modbus/releases)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue)](LICENSE)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Plataformas: Windows e Linux](https://img.shields.io/badge/plataforma-Windows%20%7C%20Linux-lightgrey)

O OpenModbus lê um dispositivo Modbus TCP ou RTU, mostra os valores ao vivo e avisa quando uma condição acontece, mesmo com a janela fechada.

Por enquanto, ele só lê: esta versão nunca escreve no dispositivo. A escrita, com confirmação e permissão para cada conexão, está [planejada](#o-que-vem-depois).

![Conexão com um dispositivo, cinco valores mudando e uma notificação quando a temperatura passa de 82 °C](docs/images/live-values.gif)

## Por que ele existe

O OpenModbus surgiu de um ambiente e de uma dor reais: os dados que os sistemas trocam por Modbus eram difíceis de ver e de verificar.

Quando um valor parecia errado, não ficava claro onde estava o problema: no dispositivo, na comunicação, na interpretação dos registros ou na aplicação que mostrava o valor. Para descobrir, era preciso ter o sistema completo funcionando ou decodificar à mão uma tabela de números crus.

As ferramentas gratuitas disponíveis não resolviam isso. Elas não ofereciam uma boa experiência nem as funcionalidades necessárias para uma boa observabilidade, como variáveis com nome e unidade, alertas com notificação e monitoramento em segundo plano.

O OpenModbus foi feito para dar:

- **Observabilidade:** ver o que cada registro contém agora, quando foi lido, e ser avisado quando ele muda ou passa de um limite.
- **Testabilidade:** verificar um dispositivo e seu mapa de registros isoladamente, sem o resto do sistema.
- **Uma experiência melhor:** variáveis com nome, unidade e valor legível, no lugar de números crus.

## Quando usar

| Situação | Como ele ajuda |
| --- | --- |
| Colocar um dispositivo em operação | Confirma que ele responde e que cada endereço tem o valor esperado |
| Conferir um mapa de registros | Lê uma faixa para comparar o tipo, a ordem de bytes e a escala com a documentação |
| Desenvolver uma integração | Mostra o que o dispositivo realmente envia, antes ou durante a construção da outra aplicação |
| Achar a causa de um valor errado | Permite comparar o valor no registro com o que a outra aplicação mostra |
| Acompanhar um teste longo | Fica em segundo plano e avisa quando um valor passa de um limite |
| Investigar uma comunicação instável | Avisa de cada queda e retorno, e registra no log a hora e o motivo |
| Aprender Modbus | Permite explorar os quatro tipos de dado com o simulador, sem nenhum dispositivo |

**Quando não usar:** como sistema de segurança ou proteção, como único alarme de um processo ou para guardar o histórico dos valores, que ele não armazena.

## O que ele faz

### Avisa quando algo acontece

Crie um alerta com uma ou mais variáveis, combinadas com E e OU. Ele dispara quando um estado muda ou quando um valor fica acima, abaixo, dentro ou fora de um limite. Histerese e tempos mínimos evitam notificações repetidas, e qualquer alerta pode ser silenciado por um período.

![Criação de um alerta para temperatura acima de 82 °C, que depois dispara e envia uma notificação](docs/images/alert.gif)

### Volta sozinho

Quando a conexão cai, os últimos valores são marcados como desatualizados e o OpenModbus continua tentando até o dispositivo responder. Você pode ser avisado da queda e do retorno.

![O dispositivo para, os valores ficam desatualizados e a conexão volta sem nenhuma ação](docs/images/reconnection.gif)

### Explora um dispositivo

Leia uma faixa de coils, discrete inputs, holding registers ou input registers e veja cada valor sem sinal, com sinal, em hexadecimal e em bits. Com um clique, o que você encontrar vira uma variável observada.

![Leitura de doze holding registers, cada um em vários formatos](docs/images/one-off-reading.gif)

### E também

- **Interpreta os registros:** inteiros e floats de até 64 bits, texto e bits isolados, nas quatro ordens de bytes e words, com escala, offset e unidade.
- **Poupa o dispositivo:** agrupa endereços vizinhos em menos requisições, mostra a carga estimada e isola um endereço inválido sem perder os vizinhos.
- **Roda em segundo plano:** fica na bandeja do sistema e pode iniciar com ele.
- **Guarda sua configuração:** salva conexões, variáveis e alertas no seu computador e os exporta para um arquivo.
- **Fala** português do Brasil e inglês.

## Instalar

Baixe na página de [releases](https://github.com/MarcosPaul0/open-modbus/releases): um instalador para Windows, e um `.deb` ou um AppImage para Linux, todos para x64. Não é preciso ter o .NET.

O [guia de instalação](docs/Instalação.md) traz os passos de cada sistema, inclusive o acesso à porta serial no Linux.

## Experimentar sem um dispositivo

O repositório tem um simulador. Com o [SDK do .NET 10](https://dotnet.microsoft.com/download) instalado, rode cada comando em um terminal:

```bash
dotnet run --project tests/OpenModbus.Simulator
dotnet run --project src/OpenModbus.Desktop
```

Crie uma conexão com `127.0.0.1`, porta `5020`. O holding register `340` tem uma temperatura que sobe e desce, e a coil `100` muda a cada 10 segundos.

## Limites

- Ele é um mestre (cliente) Modbus e, por enquanto, só lê. Um barramento serial aceita um único mestre, então não o conecte a um barramento RTU em que outro mestre esteja ativo. Por TCP, ele pode dividir o dispositivo com outros, se este aceitar mais de um cliente.
- Uma conexão aberta por vez.
- Sem histórico dos valores e sem gráficos.
- Sem pacote para macOS.

## O que vem depois

Ideias já planejadas, sem ordem fixa nem data:

- alertas entregues a outras aplicações, por exemplo via webhook ou MQTT;
- várias conexões ao mesmo tempo;
- histórico e gráficos;
- escrita em coils e registros, com confirmação e permissão para cada conexão.

## Contribuir

Encontrou um problema? [Abra uma issue](https://github.com/MarcosPaul0/open-modbus/issues) com a versão, que aparece nas configurações, e o arquivo da pasta de log.

O [CLAUDE.md](CLAUDE.md) tem os comandos, a arquitetura e as regras do código, em inglês. Todo pull request precisa passar nos testes, em pelo menos 90% de cobertura de linhas em cada camada e nas verificações de duplicação, camadas e formatação.

## Licença

[MIT](LICENSE)
