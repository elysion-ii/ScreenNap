---
status: accepted
---

# Close a Running ScreenNap Through the Restart Manager, Not AppMutex

## Context

An update or an uninstall must handle a ScreenNap that is running: its executable is
locked while it runs, and `docs/rules/client.md` (Installation, Update, and Removal)
requires offering a graceful close, never force-closing it, and failing a silent run
that cannot close it (specification DIST-7 to DIST-9). ScreenNap shuts down normally on
a close request (LIFE-5).

Inno Setup offers two mechanisms:

- `CloseApplications`: Setup asks the Windows Restart Manager which processes hold the
  files it replaces and offers to close them on a page of the wizard; a silent run
  closes them without asking and fails when one does not close. It covers Setup only;
  the uninstaller has no such support and no `/NOCLOSEAPPLICATIONS` switch
- `AppMutex`: Setup and the uninstaller check for a named mutex the application holds
  and, while it exists, refuse to continue until the user closes the application

## Decision

- Setup declares `CloseApplications=yes` and declares no `AppMutex`
- The uninstaller drives the same Restart Manager from the `[Code]` section of
  `build/Setup_ScreenNap.iss`: it counts the processes holding the installed executables,
  offers to close them, to retry, or to cancel, closes them gracefully only, and lets
  the uninstall continue when the Restart Manager cannot answer

## Consequences

- An update closes ScreenNap from the wizard's own page, and ScreenNap is not started
  again afterwards, because ScreenNap does not register with
  `RegisterApplicationRestart`
- The uninstaller carries its own Restart Manager code, which an Inno Setup upgrade
  does not maintain

## Alternatives considered

- **AppMutex**: it blocks at startup, before the Restart Manager page is reached, which
  would turn an update that closes ScreenNap into "close it yourself and start over",
  and it cannot be limited to the uninstaller, the path that needs it

## Revisit when

- Inno Setup's uninstaller gains close-applications support of its own
