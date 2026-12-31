---
paths:
  - "tests/**"
  - "src/**"
---

# Testing

xUnit v3 on Microsoft Testing Platform. The version stays below 4.0 because Avalonia 12's xUnit package requires it.

| Layer | Type | Depth |
| --- | --- | --- |
| Domain | Unit | Every rule, boundary and edge case; generated configurations for the read plan |
| Application | Unit, with hand-written fakes for the ports | Every use case, failures included |
| Infrastructure | Integration, with a simulated Modbus server and temporary files | Each adapter: success, timeout, exception, reconnection |
| Desktop | Avalonia Headless, without a display | What the user does and what the screen then shows. Screens have their own project, because the run of the whole application cannot share a process with them |
| Architecture | Dependency and document checks | Every rule in these files that a machine can check |

Create `tests/OpenModbus.<Layer>.Tests` with the first code of that layer, and add it to [Folder structure](folder-structure.md).

## Rules

- Start the display name with the ID of the criterion it proves: `[Fact(DisplayName = "FOUND-10 building the container fails when a dependency is not registered")]`.
- Derive the expected value from the spec, never from what the code returns.
- A bug fix starts with a test that fails.
- Never delete, skip or weaken a test to make the suite pass.
- Do not wait with `Task.Delay`; control the time with a fake `TimeProvider`.
- A test that needs a real device or serial port does not belong in the default suite. A virtual port that the test makes by itself, with `PseudoTerminal`, does; it runs only on Linux.
- A rule that forbids something also needs a sample that breaks it, to prove that the rule detects it.

## Coverage

Each layer keeps at least 90% of its lines and 85% of its branches covered; a pull request below that fails. Add the missing test, never an exclusion. Do not run two parts of one test project with `--coverage` at the same time in one clone: they damage each other's result.

## Commands

```bash
dotnet test --solution OpenModbus.slnx
dotnet test --project tests/OpenModbus.Desktop.Tests
dotnet test --solution OpenModbus.slnx --output Detailed    # prints each test name
```
