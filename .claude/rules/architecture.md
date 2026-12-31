# Architecture

Clean Architecture in four layers. Dependencies point inward, to Domain.

| Layer | Contains | May reference |
| --- | --- | --- |
| Domain | Entities, value objects, domain services, domain events | Nothing: no project, no package |
| Application | Use cases and ports (interfaces) | Domain |
| Infrastructure | Adapters: Modbus, files, notifications, logging | Application, Domain |
| Desktop | Views, ViewModels, composition root | Application, Domain; Infrastructure only in `Composition/` |

`OpenModbus.Architecture.Tests` enforces this table. When one of its tests fails, move the code; do not relax the rule. The packages of Domain and Application are a closed list, in `LayerRules`.

## Rules

- **Ports belong to the inner layer.** Application declares the interface in its own words; Infrastructure implements it. No library type appears in a port.
- **FluentModbus stays in Infrastructure**, behind a port, so that it can be replaced.
- **Each layer registers itself** in its `DependencyInjection.cs`. `CompositionRoot` joins the layers and adds the Desktop services. The container is validated at startup, before any window opens.
- **Constructor injection only.** Do not pass `IServiceProvider` around; only `App` uses it, to create the main window.
- **ViewModels call use cases.** They hold no business rule and never touch a file, a socket or a serial port.
- **Expected failures are results, not crashes.** A timeout or a Modbus exception becomes a variable's quality or a connection state.

## Path of a reading

1. The reader of the active connection builds the read plan and requests what is due, one request at a time.
2. The response is decoded into the current state of each variable.
3. The alert engine hears of the answer, evaluates the alerts that use those variables and adds an `AlertEvent` to the list of the session.
4. Channels deliver the events. The operating system notification is the first channel; webhook or MQTT come later as new channels, with no change to reading or rules.

Keep each connection in its own reader with no static state. The MVP has one active connection, but several are planned.

## Concurrency

- Device and file access is asynchronous and accepts a `CancellationToken`.
- Never block the interface thread. Desktop moves updates to it; inner layers do not know that it exists.
- Take the time from `TimeProvider`, so that tests control the clock.
