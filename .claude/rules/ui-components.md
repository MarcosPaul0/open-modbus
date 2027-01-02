---
paths:
  - "src/OpenModbus.Desktop/**"
  - "tests/OpenModbus.Desktop.Tests/**"
---

# UI components

Components are ours, in the project's code, composed from small parts in the style of shadcn/ui.

Before creating or changing anything visual, use the [openmodbus-design](../skills/openmodbus-design/SKILL.md) skill: it defines colors, type, shape and space.

| Folder | Contains | May use |
| --- | --- | --- |
| `Components/Ui` | Generic parts that know nothing about Modbus, screens or ViewModels | `Ui` |
| `Components/Shared` | Domain parts used by two or more screens | `Ui`, `Shared`, Domain, Application |
| `Screens/<Screen>/Components` | Parts of one screen | `Ui`, `Shared`, its own screen, Domain, Application |

A screen never uses another screen's components. `OpenModbus.Architecture.Tests` checks these rules in C# and in XAML.

- **Composition:** build a large component from parts. A `Card` has `CardHeader`, `CardContent` and `CardFooter`, and the screen decides what goes in each.
- **Variants:** style and size are options of one component, such as a default, outline or destructive `Button`. Do not create a component per variant.
- **Promotion:** a component starts in its screen's folder. When a second screen needs it, move it to `Shared`, or to `Ui` if it is generic.
- **Only what is used:** add a base component when a screen needs it.

## Namespaces

Files in `Components/Ui/Button/` use the namespace `OpenModbus.Desktop.Components.Ui`, without the component's folder. A namespace that ends in `Button` would hide the type `Button`. The same applies to `Shared` and to a screen's `Components`.

The architecture tests identify a folder by its namespace, so a wrong namespace escapes the rules.

## Views and ViewModels

- Bindings are compiled: every view declares `x:DataType`.
- Code-behind holds only what concerns the view. State and commands live in the ViewModel, and filtering, sorting and counting live where a test can reach them.
- A ViewModel does not reference controls.
- No text is written in XAML or in a ViewModel: it comes from `Localization/Texts`, in both languages. A ViewModel keeps what happened, not its text, so that a message on screen is translated too.
- Every screen handles its empty, loading and error states.
