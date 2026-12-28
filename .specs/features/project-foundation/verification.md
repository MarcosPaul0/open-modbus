# Project Foundation verification

verified_sha: a8f38bac64b6847fd9048e57a4e54ae034fd1adc
fix_pass_sha: c81bf18c588ef1d860af6d0218f144a5e34102e3
**Verdict**: FAIL
**Proofs**: `proofs.md` at a8f38ba
**Verifier**: self-verified (degraded - no sub-agent)

## Findings

| Finding | Probe | Fix | Closed |
| --- | --- | --- | --- |
| A failing architecture test cuts long names, so the offender is not always named | injected `Shell.Bad` using Infrastructure: the failure printed `OpenModbus.Desktop.Shell.Bad -> OpenModbus.Infrast...` (expected the full name, FOUND-06) | report violations through `Violations.AssertNone`, which prints them in full | c81bf18 |

## Notes

- Violations injected in a throwaway clone failed FOUND-03, FOUND-06, FOUND-07 (XAML) and FOUND-08. An unused variable failed the build (FOUND-02).
- The real application opened on Linux with one `OpenModbus` window. Closing it ended the process with exit code 0. Windows and macOS were not run.
