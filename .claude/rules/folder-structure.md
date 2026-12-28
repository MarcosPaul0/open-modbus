# Folder structure

Folders marked *planned* do not exist yet. Create one when a feature adds the first file to it; never commit an empty folder or a placeholder class.

```text
OpenModbus.slnx
Directory.Build.props             compiler settings shared by every project
Directory.Packages.props          every NuGet version; a .csproj never states one
docs/                             product requirements
.specs/                           roadmap, decisions and feature specs; local, ignored by git
.claude/rules/                    these rules
src/
  OpenModbus.Domain/              business rules, no dependencies
    Connections/                  planned: profiles, transport settings
    Variables/                    planned: address, data type, byte order, scale, quality
    Reading/                      planned: read plan, grouping, estimated load
    Alerts/                       planned: rules, conditions, alert events
  OpenModbus.Application/         use cases and the ports they need
    DependencyInjection.cs        registers this layer
    Connections/ Variables/ Reading/ Alerts/    planned: same contexts as Domain
  OpenModbus.Infrastructure/      adapters that implement the ports
    DependencyInjection.cs        registers this layer
    Modbus/                       planned: FluentModbus client, TCP and RTU
    Persistence/                  planned: versioned JSON configuration file
    Notifications/                planned: operating system notifications
    Logging/                      planned: rotating error log
  OpenModbus.Desktop/             Avalonia interface
    Program.cs                    entry point
    App.axaml                     theme and main window creation
    Composition/                  composition root, the only user of Infrastructure
    Shell/                        main window
    Components/
      Ui/                         planned: generic parts, one folder per component
      Shared/                     planned: domain parts used by two or more screens
    Screens/                      planned
      <Screen>/                   Connections, Variables, Alerts
        <Screen>View.axaml
        <Screen>ViewModel.cs
        Components/               parts of this screen only
tests/
  OpenModbus.Architecture.Tests/  layers, folder rules, read-only rule and these documents
  OpenModbus.Desktop.Tests/       composition root and interface, without a display
```

## Where does it go?

| You are adding | Place |
| --- | --- |
| A rule that is true without a screen, file or device | `Domain/<Context>/` |
| A use case, or an interface for something external | `Application/<Context>/` |
| Code that uses a library, the disk, the network or a serial port | `Infrastructure/<Technology>/` |
| A screen | `Desktop/Screens/<Screen>/` |
| A visual part | Start in the screen's `Components/`, then see [UI components](ui-components.md) |
| A test | `tests/OpenModbus.<Layer>.Tests/`, in the same folders as the code it tests |

For example, an alert rule with hysteresis goes in `Domain/Alerts/`. The use case that silences it goes in `Application/Alerts/`, and its form goes in `Desktop/Screens/Alerts/Components/`.

A new project must be added to `OpenModbus.slnx` and to the tree above. Tests check the four `src` projects and this document.
