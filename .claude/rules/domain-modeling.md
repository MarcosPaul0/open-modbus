---
paths:
  - "src/OpenModbus.Domain/**"
  - "src/OpenModbus.Application/**"
  - "tests/OpenModbus.Domain.Tests/**"
  - "tests/OpenModbus.Application.Tests/**"
---

# Domain modeling

## Contexts

The contexts are folders in Domain and Application, not separate projects.

| Context | Owns | Requirements |
| --- | --- | --- |
| Connections | Connection profiles, TCP and RTU settings, connection state | RF-01 to RF-07 |
| Variables | Address, data type, byte and word order, scale, current value, quality | RF-08 to RF-16, RF-18 to RF-20 |
| Reading | Read plan, grouping, limits, schedule, estimated load | RF-17, RF-21 |
| Alerts | Rules, conditions, hysteresis, silencing, alert events | RF-23 to RF-28, RF-30, RF-31 |
| Notifications | What the operating system tells the user of an alert; only in Application | RF-29 |
| Background | What the application needs to go on without a window; only in Application | RF-32 to RF-35 |

## Building blocks

- **Value object:** the default choice. An immutable `record` that validates itself on creation, so an invalid one cannot exist. Use one for a port number, a Unit ID or a register address instead of a bare `int`.
- **Entity:** has an identity and changes over time through methods that protect its rules. No public setters.
- **Aggregate:** a connection profile is the root of its variables and alerts, because each profile has its own. Refer to another aggregate by ID.
- **Domain service:** a rule that belongs to no single object, such as building the read plan. It is a pure function where possible.
- **Domain event:** a past-tense fact, such as `AlertEvent`. It carries data and does not know who delivers it.

Add a building block when a rule needs it. A repository interface, a base class or an event with no user is dead code.

## Rules

- Domain does no input or output and reads no clock: the current time arrives as a parameter.
- Creation that can fail because of user input returns a result with the reason. An exception means a programming error.
- Keep the protocol address (base 0) in the domain. Base 1 is only a way to enter and show it (RF-13).

## Vocabulary

Use one word per concept, in code and in specs.

| Requirements (Portuguese) | Code |
| --- | --- |
| Perfil de conexão | `ConnectionProfile` |
| Tipo de dado do Modbus: coils, discrete inputs, holding e input registers | `ModbusArea` |
| Variável | `Variable` |
| Plano de leitura | `ReadPlan` |
| Carga estimada | `EstimatedLoad` |
| Qualidade: boa, desatualizada, com erro | `Quality`: `Good`, `Stale`, `Error` |
| Regra de alerta | `AlertRule` |
| Condição de um alerta, e o grupo que a contém | `AlertCondition`, `ConditionGroup` |
| Alerta de comunicação | `CommunicationAlert` |
| E, OU | `Joining`: `All`, `Any` |
| Disparo na lista da sessão | `AlertEvent` |
| Histerese | `Hysteresis` |
| Silenciar | `Silence` |
