---
status: accepted
supersedes: archive/0003-end-to-end-tests-drive-the-built-application.md
---

# End-to-End Tests Drive the Built Application and Its Installer

## Context

`docs/rules/testing.md` requires an end-to-end layer once the specification states a
requirement whose outcome is observable through the application's external entry
point. Most ScreenNap requirements are observable through its windows: the context menu,
the blackout windows, the identification overlays, the global hotkeys, and the log files
it writes. The distribution requirements (DIST-*) are observable through the installer:
its wizard, the files and entries it creates, and what the uninstaller removes.

Four facts constrain an end-to-end test of ScreenNap:

- ScreenNap enforces a single instance per Windows session, so a resident ScreenNap
  makes a test-launched one exit at once
- ScreenNap's default log directory lies under the user profile, which a test must not
  write into
- The installer installs per user under a fixed AppId, so installing and uninstalling
  in a test replaces and then removes an existing installation
- Every uninstall deletes ScreenNap's log files in the user's default log directory
  (DIST-6), including those of the user's own ScreenNap

## Decision

- Deterministic decisions stay in types that take their inputs as arguments, in the
  folder their feature owns (`docs/adr/0008-feature-folders.md`), and every input case of
  a decision is tested in the unit layer
- `ScreenNap.E2ETests` starts the application as built from the repository, as its own
  process, and drives it only through its windows: it posts the tray callback and
  command messages to the hidden message window, injects the global hotkeys with
  `SendInput`, posts mouse messages to the blackout windows, and reads the open context
  menu through its menu handle. ScreenNap's windows are raw Win32 windows reached through
  Win32 calls; it observes outcomes where they land: the windows ScreenNap creates, the
  hotkeys it holds, and the log files it writes
- The `SCREENNAP_LOG_DIR` environment variable, an operator setting the specification
  states (LOG-1, LOG-2), points each test's ScreenNap at a directory the test run creates
- The installer tests install into a directory the test run creates, silently or
  through the interactive wizard, and uninstall at the end, silently or by answering the
  uninstaller's dialogs. The wizard and those dialogs are driven through UI Automation
  (`FlaUI.UIA3`), because Inno Setup's controls are standard controls that UI Automation
  reaches by their captions. Before each installer test the user's
  `%LocalAppData%\ScreenNap` folder is moved aside, and it is put back afterwards, so the
  uninstaller never deletes the user's own logs
- An end-to-end test that finds a running ScreenNap, or an existing ScreenNap
  installation for the installer tests, fails at once and names the condition, rather
  than replacing state the user owns
- End-to-end tests run on an interactive Windows desktop before a pull request is
  opened and after every later push to it, as `docs/rules/testing.md` When Tests Run
  states; they are not part of `build/Build.ps1` or the AUDIT gate

## Consequences

- An end-to-end run covers the real monitors with blackout windows for moments at a
  time, injects keyboard input, and clicks the installer wizard; the desktop is not
  usable for other work during the run
- A developer exits the resident ScreenNap before running the end-to-end tests, and runs
  the installer tests only where ScreenNap is not installed
- Outcomes the shell owns and no API reports back — the tray tooltip text, a tray
  notification's text — are verified by unit tests of the decision that produces them
- Outcomes that depend on an input a test cannot set — the UI culture of the launched
  process, a display topology change, a Win32 call failing, the clock — are verified by
  unit tests

## Alternatives considered

- **Keep the functional core as the only test layer**: the unit layer never runs the
  message loop, the window procedures, or the P/Invoke declarations, so a defect there
  would pass every gate
- **Drive ScreenNap's own windows through UI Automation**: they are raw Win32 windows
  without automation peers, and the menu handle, window classes, and hotkey
  registration are reachable through Win32 calls directly
- **A test-only mutex name or log directory switch**: `docs/rules/testing.md` forbids a
  setting that only tests use; the log directory is an operator setting the
  specification states, and the mutex name stays fixed

## Revisit when

- CI agents provide an interactive desktop on which these tests can run unattended
- ScreenNap gains an entry point other than its windows
