# Folder structure

Folders marked *planned* do not exist yet. Create one when a feature adds the first file to it; never commit an empty folder or a placeholder class.

```text
OpenModbus.slnx
Directory.Build.props             compiler settings shared by every project
Directory.Packages.props          every NuGet version; a .csproj never states one
.jscpd.json                       limits of duplicated code
.github/workflows/                quality gates of the pull requests
docs/                             product requirements
.specs/                           roadmap, decisions and feature specs; local, ignored by git
.claude/rules/                    these rules
src/
  OpenModbus.Domain/              business rules, no dependencies
    Connections/                  connection profiles and transport settings
    Variables/                    variable, address, interpretation of its registers, value, quality
    Reading/                      range of a request, read plan and its grouping; planned: estimated load
    Alerts/                       planned: rules, conditions, alert events
  OpenModbus.Application/         use cases and the ports they need
    DependencyInjection.cs        registers this layer
    Configuration/                profiles and preferences in memory as they are stored, and the ports to store them
    Connections/                  session with a device and its ports, one request at a time
    Reading/                      observation: reads what is due in the background, a batch at a time
    Alerts/                       planned: same context as in Domain
  OpenModbus.Infrastructure/      adapters that implement the ports
    DependencyInjection.cs        registers this layer
    Modbus/                       FluentModbus client for TCP; planned: RTU
    Persistence/                  versioned SQLite database of the configuration
    Notifications/                planned: operating system notifications
    Logging/                      planned: rotating error log
  OpenModbus.Desktop/             Avalonia interface
    Program.cs                    entry point
    App.axaml                     theme and main window creation
    Composition/                  composition root, the only user of Infrastructure
    Shell/                        main window: which screen it shows, questions and the file picker
      OpenConnection/             frame of the open connection, around its screens
    Interaction/                  what several screens use to talk to the user: fields, messages and questions
    Localization/                 every text, in pt-BR and en-US
    Components/
      Ui/                         generic parts, one folder per component
        Tokens.axaml              every color, in the light and the dark theme
        Fonts/                    fonts shipped with the app, with their license
      Shared/                     planned: domain parts used by two or more screens
    Screens/
      <Screen>/                   Connections, Variables, Reading, Settings; planned: Alerts
        <Screen>View.axaml
        <Screen>ViewModel.cs
        Components/               parts of this screen only
tests/
  OpenModbus.Architecture.Tests/  layers, folder rules, read-only rule and these documents
  OpenModbus.Domain.Tests/        rules, boundaries and edge cases
  OpenModbus.Application.Tests/   use cases, with fakes for the ports
  OpenModbus.Infrastructure.Tests/ adapters, against the simulator
  OpenModbus.Desktop.Tests/       composition root and the life of the application
  OpenModbus.Desktop.Screens.Tests/ screens, used through mouse and keyboard, without a display
  OpenModbus.QualityGates/        limits of coverage, a program that the pull requests run
  OpenModbus.Simulator/           simulated Modbus server, a program that the tests also use
```

## Where does it go?

| You are adding | Place |
| --- | --- |
| A rule that is true without a screen, file or device | `Domain/<Context>/` |
| A use case, or an interface for something external | `Application/<Context>/` |
| Code that uses a library, the disk, the network or a serial port | `Infrastructure/<Technology>/` |
| A screen | `Desktop/Screens/<Screen>/` |
| A visual part | Start in the screen's `Components/`, then see [UI components](ui-components.md) |
| A text of the interface | `Desktop/Localization/`, in both languages |
| A color | `Desktop/Components/Ui/Tokens.axaml`, in both themes |
| A test | `tests/OpenModbus.<Layer>.Tests/`, in the same folders as the code it tests |

For example, an alert rule with hysteresis goes in `Domain/Alerts/`. The use case that silences it goes in `Application/Alerts/`, and its form goes in `Desktop/Screens/Alerts/Components/`.

A new project must be added to `OpenModbus.slnx` and to the tree above. Tests check the four `src` projects and this document.
