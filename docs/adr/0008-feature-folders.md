---
status: accepted
supersedes: archive/0004-feature-folders.md
---

# Group the Source by Feature

## Context

`docs/rules/standard.md` Code Organization requires code that changes together for one
feature to sit in that feature's folder, with mechanisms shared across features in homes
of their own. Separating decisions from I/O (`standard.md` Functional Core, Imperative
Shell) is a property of each type — a decision takes its inputs as arguments — and needs
no folder of its own.

ScreenNap has five features: starting and stopping the process and routing the hidden
message window's messages, the tray icon and its menu, the blackout windows, the global
hotkeys, and the identification overlays. Several mechanisms serve more than one of them:
monitor enumeration, failure notification, the product version, logging, the P/Invoke
declarations, and the localized resources.

## Decision

- The source of `ScreenNap/` is grouped into the feature folders `Lifetime/`, `Tray/`,
  `Blackout/`, `Hotkeys/`, and `Identify/`, and the shared homes `Monitors/`,
  `Notifications/`, `Versioning/`, `Logging/`, `Native/`, and `Resources/`
- `Program.cs` is the composition root: it reads the values fixed at startup, opens the
  log, creates the Win32 implementations, and starts `Lifetime/`
- What belongs in each folder and the permitted dependency directions are stated in
  `docs/rules/ScreenNap.md` Architecture; the folders and homes are listed in
  `docs/references/code-map.md`
- The unit-test project mirrors the same folders; a test double one feature's tests use
  sits in that feature's test folder, and doubles several features use sit in
  `ScreenNap.Tests/TestDoubles/`

## Consequences

- A feature's types — its window, its decisions, its manager — are found in one folder
- A type that a second feature starts to use moves to a shared home in that change
- The text of a monitor's menu item is menu knowledge and lives in `Tray/`, apart from
  the monitor record in `Monitors/`

## Alternatives considered

- **Layer folders** (orchestration, decisions and contracts, windows), stated as an
  override of Code Organization: they split each feature across several folders, the
  cost Code Organization exists to remove, and the decision/I/O separation they stood
  for is checked per type by `standard.md` either way
