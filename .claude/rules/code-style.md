# Code style

`.editorconfig` and the compiler settle formatting. Run `dotnet format OpenModbus.slnx` to apply it.

- **Language:** code, comments, tests, specs and rules are in English. The documents in `docs/` are in Portuguese.
- **Naming:** `PascalCase` for types and members, `camelCase` for locals and parameters, `_camelCase` for private fields, `I` prefix for interfaces, `Async` suffix for methods that return a task.
- **One public type per file**, named after it. The namespace follows the folder down to the context, without the [kind folder](folder-structure.md); for components, see [UI components](ui-components.md).
- **Visibility:** types are `internal` unless another project needs them, and `sealed` unless designed for inheritance.
- **Immutability:** prefer `record`, `init` and read-only collections.
- **Nullability is on.** Use `!` only where the reason is evident from the code.
- **Warnings are errors.** Fix the cause. A suppression needs a comment with its reason.
- **Comments say why**, not what.
- **Packages:** add the version to `Directory.Packages.props`. Check the license and whether the framework already does the job.
- **Commits:** Conventional Commits, in the imperative, such as `feat: add connection profile`.
