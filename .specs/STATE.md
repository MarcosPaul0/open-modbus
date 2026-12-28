# STATE

## Decisions

### AD-001
- **Decision**: The solution has four production projects: `OpenModbus.Domain`, `OpenModbus.Application`, `OpenModbus.Infrastructure` and `OpenModbus.Desktop`. They replace the single `Core` project in the requirements document.
- **Reason**: The compiler blocks a dependency in the wrong direction. The user chose "4 projetos" over "Core + Desktop".
- **Trade-off**: More projects and more mapping between layers than a single core.
- **Scope**: whole repository
- **Date**: 2026-12-28
- **Status**: active

### AD-002
- **Decision**: The solution, projects and namespaces are named `OpenModbus`, and code identifiers are in English.
- **Reason**: It matches the repository name. The user chose "OpenModbus" over "ObservadorModbus", the name in the requirements document.
- **Trade-off**: The code and the requirements document use different product names.
- **Scope**: whole repository
- **Date**: 2026-12-28
- **Status**: active

## Testing

Test types, depth and commands per layer: `.claude/rules/testing.md`.

## Handoff
