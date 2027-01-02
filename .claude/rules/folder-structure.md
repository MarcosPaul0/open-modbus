# Folder structure

Folders marked *planned* do not exist yet. Create one when a feature adds the first file to it; never commit an empty folder or a placeholder class.

```text
OpenModbus.slnx
Directory.Build.props             compiler settings shared by every project
Directory.Packages.props          every NuGet version; a .csproj never states one
.jscpd.json                       limits of duplicated code
.github/workflows/                quality gates of the pull requests, and the release
README.md, README.pt-BR.md        what the product is, for who finds the repository
docs/                             product requirements, installation guide and the images of both
LICENSE                           MIT, also in every package
packaging/                        what creates and checks the packages of a release
  linux/                          AppImage and .deb
  windows/                        installer
.specs/                           roadmap, decisions and feature specs; local, ignored by git
.claude/rules/                    these rules
src/
  OpenModbus.Domain/              business rules, no dependencies
    *.cs                          what every context uses: results, input errors, rules of names
    Connections/                  connection profiles and transport settings
      Entities/
      ValueObjects/
      Enums/
      Services/
    Variables/                    variable, address, interpretation of its registers, value, quality
      Entities/
      ValueObjects/
      Enums/
      Services/
    Reading/                      range of a request, read plan and its grouping, estimated load
      ValueObjects/
      Enums/
      Services/
    Alerts/                       alert, its groups of conditions, what each comparison means and when it triggers
      Entities/
      ValueObjects/
      Enums/
  OpenModbus.Application/         use cases and the ports they need
    DependencyInjection.cs        registers this layer
    Configuration/                profiles and preferences in memory as they are stored, and the ports to store them
      UseCases/                   one operation per class: load, save, duplicate, remove, import, export
      Services/
      Ports/
      Outcomes/
      Models/
      Enums/
    Connections/                  session with a device and its ports, one request at a time; reconnection after a drop
      Services/
      Ports/
      Outcomes/
      Models/
      Enums/
    Reading/                      observation: reads what is due in the background, a batch at a time; which variables the list shows
      Services/
      Models/
      Enums/
    Diagnostics/                  what goes to the error log, and the port to write it
      Ports/
      Models/
    Alerts/                       evaluation of the alerts at each answer, and the list of what triggered in the session
      UseCases/
      Services/
      Outcomes/
      Models/
      Enums/
    Notifications/                what goes to the user of what triggered, and the port to send it
      Services/
      Ports/
      Models/
      Enums/
    Background/                   what the application needs from the desktop to go on without a window
      Ports/
      Models/
  OpenModbus.Infrastructure/      adapters that implement the ports
    DependencyInjection.cs        registers this layer
    Modbus/                       connections over FluentModbus
      Adapters/                   what implements the ports, for any kind of connection
      Transports/                 one factory per kind: its channel, its frames and the meaning of its errors
      Protocol/                   frames, deadlines and the meaning of each failure
      Exceptions/
    Persistence/                  configuration on the disk; beside the folders, what both formats share
      Sqlite/                     versioned database of the configuration
      Json/                       file of exported profiles
    Notifications/                operating system notifications
      Adapters/                   the notification service of the Linux desktops
    Platform/                     what else each operating system offers
      Tray/                       whether the desktop shows icons in a tray
      Startup/                    the start with the session of the user, as each system registers it
      Instance/                   the application running only once for each user
    Logging/                      error log in a few files of limited size
      Adapters/
      Format/                     each entry as text
  OpenModbus.Desktop/             Avalonia interface
    Program.cs                    entry point
    App.axaml                     theme and main window creation
    Composition/                  composition root, the only user of Infrastructure
    Shell/                        main window: which screen it shows, questions, the file picker and the folder opener
      Background/                 the hidden window, the icon in the tray and the way out
      Notifications/              notifications of Windows and macOS, over a library of Avalonia
      OpenConnection/             frame of the open connection, around its screens
    Interaction/                  what several screens use to talk to the user: fields, messages, questions and the exit
    Localization/                 every text, in pt-BR and en-US
    Components/
      Ui/                         generic parts, one folder per component
        Tokens.axaml              every color, in the light and the dark theme
        Fonts/                    fonts shipped with the app, with their license
      Shared/                     planned: domain parts used by two or more screens
    Screens/
      <Screen>/                   Connections, Variables, Reading, Alerts, Settings
        <Screen>View.axaml        the only file beside the folders, with its code-behind
        ViewModels/               state and commands of the screen and of its modals
        Models/                   what the ViewModels show: rows, options and forms
        Enums/
        Components/               parts of this screen only
tests/
  OpenModbus.Architecture.Tests/  layers, folder rules, read-only rule and these documents
  OpenModbus.Domain.Tests/        rules, boundaries and edge cases
  OpenModbus.Application.Tests/   use cases, with fakes for the ports
  OpenModbus.Infrastructure.Tests/ adapters, against the simulator
  OpenModbus.Desktop.Tests/       composition root and the life of the application
  OpenModbus.Desktop.Screens.Tests/ screens, used through mouse and keyboard, without a display
  OpenModbus.QualityGates/        limits of coverage, a program that the pull requests run
  OpenModbus.Simulator/           simulated Modbus device, over TCP or a serial port, a program that the tests also use
```

## Kind folders

The context comes first and the kind of file second, so that everything about variables stays together and the folder says what each file is.

| Folder | Layer | Contains |
| --- | --- | --- |
| `Entities/` | Domain | What has an identity and changes over time |
| `ValueObjects/` | Domain | Immutable values that validate themselves |
| `Services/` | Domain | Rules that belong to no single object |
| `Services/` | Application | What stays alive between operations: the configuration in memory, the session, the observation |
| `UseCases/` | Application | One operation of the user per class, with `ExecuteAsync` |
| `Ports/` | Application | Interfaces that Infrastructure implements, and nothing else |
| `Outcomes/` | Application | How an operation may end |
| `Models/` | Application, Desktop | Data that an operation or a screen carries |
| `Enums/` | Domain, Application, Desktop | Enums and their extension methods, and nothing else |

- **The namespace stops at the context.** `Variables/Enums/Quality.cs` is in `OpenModbus.Domain.Variables`. The same applies to a technology of Infrastructure and to a screen.
- **No file is loose in a context.** It goes in a kind folder, except what the tree above shows beside them.
- **No kind folder inside another.** When one grows too large, the context has probably become two.
- **Tests follow the context, not the kind:** `Domain.Tests/Variables/`.

`StructureRules`, in the architecture tests, checks the folders, the enums, the ports, the namespaces and the tree above.

## Where does it go?

| You are adding | Place |
| --- | --- |
| A rule that is true without a screen, file or device | `Domain/<Context>/<Kind>/` |
| A use case, or an interface for something external | `Application/<Context>/UseCases/` or `Ports/` |
| Code that uses a library, the disk, the network or a serial port | `Infrastructure/<Technology>/<Folder>/` |
| A screen | `Desktop/Screens/<Screen>/` |
| A visual part | Start in the screen's `Components/`, then see [UI components](ui-components.md) |
| A text of the interface | `Desktop/Localization/`, in both languages |
| A color | `Desktop/Components/Ui/Tokens.axaml`, in both themes |
| A test | `tests/OpenModbus.<Layer>.Tests/`, in the folder of the context it tests |

For example, an alert rule with hysteresis goes in `Domain/Alerts/ValueObjects/`. The use case that silences it goes in `Application/Alerts/UseCases/`, and its form goes in `Desktop/Screens/Alerts/Components/`.

A new project must be added to `OpenModbus.slnx` and to the tree above. Tests check the four `src` projects and this document.
