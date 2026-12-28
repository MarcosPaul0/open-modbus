# LESSONS - auto-maintained by scripts/lessons.py

> Machine-owned. Do NOT hand-edit. Changes are overwritten on the next `lessons.py` write.
> Canonical state lives in `.specs/lessons.json`. Edit lessons only via the script.
> promote_threshold=2 distinct features · window_days=45 · quarantine_threshold=2

## Confirmed (load these at Plan/Checks)

Corroborated across multiple features. Safe to apply as guidance.

_none_

## Candidates (under observation - do NOT load as guidance yet)

Seen once or not yet corroborated. Tracked, not trusted.

### L-001 - Assert on the full failure message when a requirement says the test must name the offender
- signal: `weak_test` · recurrence: 1 feature(s) · scope: `tests` · harmful: 0
- features: project-foundation
- evidence: tests/OpenModbus.Architecture.Tests/DesktopRulesTests.cs FOUND-06 (tests)
- last seen: 2026-12-28T22:49:48Z

## Quarantined (failed when applied - ignore)

A confirmed lesson that recurred alongside failure. Kept for the maintainer to review.

_none_
