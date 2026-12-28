# Project Foundation Specification

**Approved**: 2026-12-28 - user: "aprovado, pode implementar as três fatias"

## Problem Statement

The Modbus observer MVP has requirements but no code. Its features need a shared structure first: layers that keep the reading and alert core independent of the interface (RNF-07), folder rules that a test enforces (RNF-10), and written guidance for whoever builds the next feature.

## Goals

- [ ] One command builds the solution and one command runs every test, both green.
- [ ] A dependency that breaks the architecture fails a test that names the offending type or project.
- [ ] The next feature can be placed by reading `CLAUDE.md` and the rule files it points to.

## Out of Scope

| Feature | Reason |
| --- | --- |
| RF-01 to RF-35 | Each MVP feature gets its own spec after the foundation |
| Domain entities, value objects and ports | They are created by the feature that first uses them |
| Base components in `Components/Ui` | The requirements say to build only what the MVP uses, and no screen exists yet |
| FluentModbus package | The first reading feature adds it, in Infrastructure |
| Interface language | Decided with the first screen; this window shows only the product name |
| Tray, single instance and autostart | RF-32 to RF-35, in their own feature |
| Error log with rotation (RNF-09) | Its own feature; nothing here produces errors to record |
| `git push` | The user authorized local commits only |
| Installers and CI pipeline | No remote exists and there is nothing to distribute |

---

## Must never

| # | Must never | Criterion |
| --- | --- | --- |
| N1 | The core depends on the interface or on a Modbus library | FOUND-03 |
| N2 | The application sends a Modbus write (RNF-08) | FOUND-08 |

## External behavior

None - the foundation opens a local window and calls no device, network or service.

## Assumptions & Open Questions

| Assumption / decision | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Feature folders inside the layers | Documented in `folder-structure.md`, created only when a feature adds code to them | Git does not keep empty folders, and placeholder classes would be dead code | y - Q5 |
| Bounded contexts | `Connections`, `Variables`, `Reading` and `Alerts`, used as folder names inside Domain and Application | They follow the sections of the requirements document | y - Q6 |
| Test projects | `OpenModbus.Architecture.Tests` and `OpenModbus.Desktop.Tests` now; one per remaining layer arrives with that layer's first code | An empty test project proves nothing | y - Q7 |
| Language of specs and rules | English for `CLAUDE.md`, rules and `.specs/` | The user asked for English in the first two; one language keeps the terms consistent | y - Q8 |

**Open questions:** none

## Answers

- Q1 How to split the solution: "4 projetos (Recommended) — Domain, Application, Infrastructure e Desktop. O compilador impede dependências na direção errada. Substitui o Core único do documento." - criteria FOUND-01, FOUND-03, FOUND-04, FOUND-05 / AD-001
- Q2 Name: "OpenModbus (Recommended) — OpenModbus.Domain, OpenModbus.Desktop etc. Combina com o repositório e com código em inglês." - criteria FOUND-01, FOUND-09 / AD-002
- Q3 Scope: "Só a fundação (Recommended) — Solução que compila, janela Avalonia vazia abrindo, injeção de dependência, testes de arquitetura, CLAUDE.md e rules. Cada funcionalidade do MVP ganha sua própria spec depois." - criteria FOUND-01, FOUND-02, FOUND-03, FOUND-07, FOUND-09, FOUND-10, FOUND-12 / Out of Scope
- Q4 Git: "Sim, commits locais (Recommended) — Executo git init com a branch main e faço um commit local por fatia. Nenhum push." - Out of Scope, Execution
- Q5 to Q9, the four defaults above and the Must never list, asked together with "answer aprovado if you agree with everything": "aprovado, pode implementar as três fatias" - Assumptions, FOUND-03, FOUND-08

## User Stories

### P1: Layered solution ⭐ MVP

**User Story**: As a developer, I want the layers separated and enforced so that the reading and alert core stays testable without the interface.

**Why P1**: Every MVP feature is built on these boundaries.

**Acceptance Criteria**:

1. **FOUND-01** The solution SHALL contain exactly four projects under `src/`: `OpenModbus.Domain`, `OpenModbus.Application`, `OpenModbus.Infrastructure` and `OpenModbus.Desktop`, all targeting `net10.0`.
2. **FOUND-02** The solution SHALL treat every compiler warning as a build error in every project.
3. **FOUND-03** The Domain project SHALL reference no other project and no NuGet package.
4. **FOUND-04** The Application project SHALL reference no project other than Domain, and neither Avalonia nor FluentModbus.
5. **FOUND-05** The Infrastructure project SHALL reference no project other than Application and Domain, and not Avalonia.
6. **FOUND-06** IF a Desktop type outside the composition root depends on an Infrastructure type THEN the architecture tests SHALL fail and name that type.
7. **FOUND-07** IF a type breaks the interface folder rules (`Ui` uses only `Ui`; `Shared` uses only `Ui` and `Shared`; a screen never uses another screen's components) THEN the architecture tests SHALL fail and name that type.
8. **FOUND-08** IF source code under `src/` calls a Modbus write method (FC05, FC06, FC15, FC16, FC22 or FC23) THEN the architecture tests SHALL fail and name the file.

**Independent Test**: Run the tests and see them pass. Add a forbidden dependency and see a test fail naming it.

---

### P1: Application shell ⭐ MVP

**User Story**: As a developer, I want the desktop application to open through dependency injection so that each feature only registers its services and adds its screen.

**Why P1**: It proves that the four layers work together in a running process.

**Acceptance Criteria**:

1. **FOUND-09** WHEN the application starts THEN the system SHALL show one main window titled `OpenModbus`, with its ViewModel supplied by the dependency injection container.
2. **FOUND-10** IF a registered service has a dependency that is not registered THEN the system SHALL fail while building the container, before any window opens.
3. **FOUND-11** WHEN the user closes the main window THEN the system SHALL end the process with exit code 0.

**Independent Test**: Run the Desktop project, see the window, close it and see the process end.

---

### P1: Development guidance ⭐ MVP

**User Story**: As a developer or coding agent, I want short guidance with pointers to detailed rules so that new code lands in the right place.

**Why P1**: The user asked for it explicitly, and every later feature reads it.

**Acceptance Criteria**:

1. **FOUND-12** The repository SHALL have a root `CLAUDE.md` in English that links to every file in `.claude/rules/`.
2. **FOUND-13** The rules folder SHALL contain `folder-structure.md`, `architecture.md`, `domain-modeling.md`, `ui-components.md`, `code-style.md` and `testing.md`, all in English.
3. **FOUND-14** IF a local link in `CLAUDE.md` or in a rule file points to a missing file THEN the tests SHALL fail and name the link.
4. **FOUND-15** IF a project under `src/` or `tests/` is missing from `folder-structure.md` THEN the tests SHALL fail and name the project.

**Independent Test**: Open `CLAUDE.md`, follow each link and find where a new alert rule would go.

---

## Sources

- `docs/Requisitos Observador Modbus.md` - stack, interface folder rules, RNF-07, RNF-08 and RNF-10

## Execution

Three slices, one commit each:

1. **S1** Application shell through the four layers - FOUND-01, FOUND-02, FOUND-09..11
2. **S2** Architecture tests - FOUND-03..08
3. **S3** `CLAUDE.md` and rules - FOUND-12..15

**Slice gate**: `dotnet test --solution OpenModbus.slnx`
**Run all**: `dotnet test --solution OpenModbus.slnx --output Detailed`
**Build**: `dotnet build OpenModbus.slnx; dotnet format OpenModbus.slnx --verify-no-changes; dotnet test --solution OpenModbus.slnx`
