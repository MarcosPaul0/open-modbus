# OpenModbus

**English** · [Português](README.pt-BR.md)

[![Quality gates](https://github.com/MarcosPaul0/open-modbus/actions/workflows/quality-gates.yml/badge.svg?event=pull_request)](https://github.com/MarcosPaul0/open-modbus/actions/workflows/quality-gates.yml)
[![Line coverage: 95%](https://img.shields.io/badge/coverage-95%25-brightgreen)](CLAUDE.md#commands)
[![Latest version](https://img.shields.io/github/v/release/MarcosPaul0/open-modbus?label=version)](https://github.com/MarcosPaul0/open-modbus/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Platforms: Windows and Linux](https://img.shields.io/badge/platform-Windows%20%7C%20Linux-lightgrey)

OpenModbus reads a Modbus TCP or RTU device, shows its values live and notifies you when a condition is met, even with its window closed.

For now it only reads: this version never writes to the device. Writing, with a confirmation and a permission for each connection, is [planned](#what-comes-next).

![Connecting to a device, watching five values change and receiving a notification when the temperature passes 82 °C](docs/images/live-values.gif)

## Why it exists

OpenModbus came from a real environment and a real pain: the data that systems exchange over Modbus was hard to see and hard to check.

When a value looked wrong, it was not clear where the problem was: in the device, in the communication, in the interpretation of the registers or in the application that showed the value. Finding out took a complete system running, or a table of raw numbers to decode by hand.

The free tools available did not solve it. They did not offer a good experience, nor the features that good observability needs, such as variables with a name and a unit, alerts with notifications, and monitoring in the background.

OpenModbus was made to give:

- **Observability:** see what each register holds now, when it was read, and be told when it changes or passes a limit.
- **Testability:** check a device and its register map on their own, without the rest of the system.
- **A better experience:** variables with a name, a unit and a readable value, in place of raw numbers.

## When to use it

| Situation | How it helps |
| --- | --- |
| Commissioning a device | Confirm that it answers, and that each address has the expected value |
| Checking a register map | Read a range and compare the type, the byte order and the scale with the documentation |
| Developing an integration | See what the device really sends, before or while the other application is built |
| Finding the cause of a wrong value | Compare the value in the register with the one that the other application shows |
| Following a long test | Leave it in the background and be notified when a value passes a limit |
| Investigating unstable communication | Be told of each loss and return, and see the time and the reason in the log |
| Learning Modbus | Explore the four data types with the simulator, without any device |

**When not to use it:** as a safety or protection system, as the only alarm of a process, or to keep a history of values, which it does not store.

## What it does

### Tells you when something happens

Create an alert on one or more variables, joined with AND and OR. It triggers when a state changes, or when a value goes above, below, inside or outside a limit. Hysteresis and minimum times avoid repeated notifications, and any alert can be silenced for a while.

![Creating an alert for a temperature above 82 °C, which then triggers and sends a notification](docs/images/alert.gif)

### Comes back by itself

When the connection drops, the last values are marked as out of date and OpenModbus keeps trying until the device answers. You can be told of the loss and of the return.

![The device stops, the values become out of date, and the connection returns without any action](docs/images/reconnection.gif)

### Explores a device

Read a range of coils, discrete inputs, holding registers or input registers, and see each value as unsigned, signed, hexadecimal and bits. Add what you find to the observed variables with one click.

![Reading twelve holding registers and seeing each one in several formats](docs/images/one-off-reading.gif)

### And also

- **Interprets the registers:** integers and floats of up to 64 bits, text and single bits, in the four byte and word orders, with scale, offset and unit.
- **Spares the device:** groups neighboring addresses in fewer requests, shows the estimated load, and isolates an invalid address without losing its neighbors.
- **Runs in the background:** stays in the system tray and can start with the system.
- **Keeps your configuration:** saves connections, variables and alerts on your computer, and exports them to a file.
- **Speaks** English and Brazilian Portuguese.

## Install

Download it from the [releases](https://github.com/MarcosPaul0/open-modbus/releases): an installer for Windows, and a `.deb` or an AppImage for Linux, all for x64. You do not need .NET.

The [installation guide](docs/Installation.md) has the steps for each system, including the access to the serial port on Linux.

## Try it without a device

The repository has a simulator. With the [.NET 10 SDK](https://dotnet.microsoft.com/download) installed, run each command in its own terminal:

```bash
dotnet run --project tests/OpenModbus.Simulator
dotnet run --project src/OpenModbus.Desktop
```

Create a connection to `127.0.0.1`, port `5020`. Holding register `340` has a temperature that goes up and down, and coil `100` changes every 10 seconds.

## Limits

- It is a Modbus master (client), and for now only reads. A serial bus accepts one master, so do not connect it to an RTU bus where another master is active. Over TCP, it can share a device that accepts more than one client.
- One connection open at a time.
- No history of the values and no charts.
- No package for macOS.

## What comes next

Ideas already planned, in no fixed order and with no date:

- alerts delivered to other applications, such as by webhook or MQTT;
- several connections at the same time;
- history and charts;
- writing to coils and registers, with a confirmation and a permission for each connection.

## Contributing

Found a problem? [Open an issue](https://github.com/MarcosPaul0/open-modbus/issues) with the version, shown in the settings, and the file of the log folder.

[CLAUDE.md](CLAUDE.md) has the commands, the architecture and the rules of the code. Every pull request must pass the tests, at least 90% of line coverage in each layer, and the checks of duplication, layers and format.

## License

[MIT](LICENSE)
