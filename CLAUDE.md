# OpenModbus

Desktop app that reads a Modbus TCP or RTU server, shows live values and notifies the user when a condition is met. C# on .NET 10 with Avalonia 12, for Windows, Linux and macOS.

The MVP only reads: never add a Modbus write, and never open a network port.

## Commands

```bash
dotnet build OpenModbus.slnx
dotnet test --solution OpenModbus.slnx
dotnet format OpenModbus.slnx --verify-no-changes
dotnet run --project src/OpenModbus.Desktop
dotnet run --project tests/OpenModbus.Simulator    # Modbus TCP server on 127.0.0.1:5020, or on the port given after --, and then the milliseconds before each answer. A serial port in its place serves Modbus RTU at 19200 8E1
```

Build, tests and format must all pass before a commit. Warnings are errors.

Pull requests to `main` and `develop` must pass the gates of `.github/workflows/quality-gates.yml`: tests, coverage, duplication, layers and lint. Lint is the build and the format above. The others, on your machine:

```bash
dotnet test --project tests/OpenModbus.Architecture.Tests    # layers
npx --yes jscpd@5.5.0 src                                    # duplication: at most 3% of the lines, limits in .jscpd.json
npx --yes jscpd@5.5.0 tests
# Coverage: at least 90% of lines and 85% of branches, in each layer. Delete TestResults first: old results count too.
dotnet test --solution OpenModbus.slnx --coverage --coverage-output-format cobertura --results-directory TestResults
dotnet run --project tests/OpenModbus.QualityGates -- TestResults
```

Packages of a release, which need Docker. A tag such as `v1.0.0` runs them in `.github/workflows/release.yml`, and leaves a draft that the user publishes:

```bash
packaging/linux/build.sh 1.0.0 && packaging/linux/check.sh 1.0.0 artifacts/packages
packaging/windows/build.sh 1.0.0 && packaging/windows/check.sh 1.0.0 artifacts/packages    # outside of Windows, under Wine
```

## Rules

Read the rule for the area you are about to change.

- [Folder structure](.claude/rules/folder-structure.md): where every kind of file goes
- [Architecture](.claude/rules/architecture.md): layers, dependency direction and the path of a reading
- [Domain modeling](.claude/rules/domain-modeling.md): DDD building blocks, contexts and shared vocabulary
- [UI components](.claude/rules/ui-components.md): how screens are composed from `Ui`, `Shared` and their own parts
- [Code style](.claude/rules/code-style.md): naming, language and C# conventions
- [Testing](.claude/rules/testing.md): what to test in each layer and how to name tests

## How features are built

`.specs/` is ignored by git, so it is missing from a fresh clone. Never force it into a commit, and do not link to it: the link test would fail there.

The roadmap, `.specs/ROADMAP.md`, divides the MVP into stages. Work on one stage at a time, and start the next only after the user validates the current one.

Work is spec-driven, with the `tlc-spec-driven` skill:

1. Write `.specs/features/<feature>/spec.md` with testable criteria, each with an ID.
2. Wait for the user to approve it.
3. Build it in thin slices, with one local commit per slice and tests named after the criterion IDs.

Push only when the user asks.

## Sources of truth

- [Requirements](<docs/Requisitos Observador Modbus.md>), in Portuguese: product behavior, with IDs `RF-nn` and `RNF-nn`
- Decisions, in `.specs/STATE.md`: the `AD-nnn` log. It wins where it differs from the requirements. For example, the requirements describe one `Core` project named `ObservadorModbus`; the code has four layers named `OpenModbus`.
