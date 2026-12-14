---
status: active
created: 2026-12-14
---

# ScreenNap Rules — Rationale

Reasons for the rules in `ScreenNap.md`. Each heading below matches the heading of the
same name in `ScreenNap.md`, and each labeled entry gives the reason for the rule with the
same label there. This file states no obligation of its own: the rules are in
`ScreenNap.md`.

## Repository Language

- **Instruction files in English**: every agent and contributor reads the same text whatever their own language.
- **Code comments in English**: comments in the same language as the instruction files are readable by the same people.
- **Concise, declarative rules**: a copied code example drifts from the code it shows, while a reference to the source file or method stays accurate.

## Architecture

The rules of this section keep ScreenNap a small native executable that installs nothing
besides itself (specification NFR-4, G2), and keep each feature's code where a change to
that feature finds it (`docs/adr/0008-feature-folders.md`).

- **No UI framework**: ScreenNap shows no window of its own besides blackouts and overlays, and a UI framework would add runtime and size for nothing it needs.
- **No runtime packages**: a runtime package would ship inside the executable and add to what ScreenNap installs; build-time analyzers marked `PrivateAssets="all"` never reach the executable.
- **Feature folders**: a feature's types — its window, its decisions, its manager — are found in one folder, so a change to that feature finds all of them there.
- **Composition root**: every decision stays in a folder whose code unit tests reach with values of their own.
- **Shared homes**: no feature depends on another feature for something both share.
- **Dependency directions**: under these directions no feature depends on a feature that depends on it, and a shared home never depends on a feature.
- **Single instance**: one check decides whether a launch runs (specification LIFE-2).

## Win32 and P/Invoke

- **End-to-end declarations**: the end-to-end tests drive the built `ScreenNap.exe` in its own process and do not reference ScreenNap's assembly (`docs/adr/0007-end-to-end-tests-drive-the-built-application.md`), so they cannot use the declarations in `ScreenNap/Native/` and keep their own in one place. They check every result because a test that reads a failed call as a value can pass while the behavior is broken.
- **LibraryImport**: its marshalling code is generated at compile time, so it needs no runtime marshalling under Native AOT and can be read in the build output.
- **Declarations by DLL**: a declaration is found by the DLL that exports it.
- **Handles as IntPtr**: a handle never passes for a number and keeps the pointer size of the process.
- **Sequential structures**: the fields keep the native order, so Windows reads them as it writes them.
- **Checked results**: a Win32 call fails by its return value alone, and the error code is what tells the cause in the log.
- **Win32 behind an API interface**: a unit test can make the call fail through the interface and check the outcome the specification states.
- **Constants in one file**: each value Windows defines exists once.
- **User-facing errors**: these are the two ways a window-less tray application can reach the user.

## Win32 Resource Cleanup

ScreenNap stays resident, so every handle, timer, and registration it leaves behind
accumulates for the life of the session.

- **Release every registration**: each of these resources otherwise stays allocated for the rest of the session (the reason of this section).
- **Cleanup points**: these are the two points at which Windows guarantees the window still exists.

## Window Procedures

- **Delegate lifetime**: garbage collection cannot reclaim a delegate Windows can still call; keeping each window's state in the object that owns its procedure finds that state there rather than in static state.
- **Default processing**: Windows' default behavior (painting, activation, system commands) still applies to the messages ScreenNap does not handle.
- **No async in a WndProc**: Windows needs the message's result when the procedure returns, and an awaited continuation would run after it, outside the order of the message loop.
- **Hidden message window messages**: the list tells a reader what the hidden message window reacts to; `WM_CLOSE` leaves the window in place because the shutdown path still needs it to unregister the hotkeys.
- **Blackout window messages**: the list tells a reader what the blackout window reacts to; `WM_CLOSE` is ignored for the reason specification WIN-6 states.
- **Identify overlay messages**: the list tells a reader what the identify overlay reacts to.
- **Message lists stay complete**: a reader knows from `ScreenNap.md` what each window reacts to.

## System Tray Implementation

- **Tray menu focus**: without these calls, a tray menu stays open after the user clicks elsewhere, and the next click on the icon fails to open it (Microsoft KB Q135788).

## Blackout Window Implementation

- **Window styles**: a popup has no frame to cover, a tool window stays out of the taskbar and Alt+Tab, and the window stays above ordinary windows without taking focus.
- **Shown without activation**: a window created with `WS_VISIBLE` becomes the foreground window whenever ScreenNap owns the foreground at that moment.
- **Double-click class style**: without `CS_DBLCLKS`, Windows sends no `WM_LBUTTONDBLCLK`, and a double-click cannot dismiss the blackout.
- **Black background**: Windows paints the window pure black without paint code of ScreenNap's own.
- **Topmost timer**: another program's topmost window can rise above the blackout at any time; restoring every second, as specification WIN-3 requires, keeps such a window visible only briefly while keeping the work of a live blackout small.
- **Single teardown path**: every way a blackout ends updates the live blackout state in one place.

## Monitor Enumeration Implementation

- **Friendly name order**: this is the order of specification MON-3, from the name a user recognizes to the one that always exists.
- **Physical monitor identity**: the ADR records why a monitor is identified by its EDID serial number where it carries one and by its connection otherwise.

## Internationalization Implementation

- **Resource files**: .NET's resource fallback gives every culture other than Japanese the English strings.
- **Resource keys**: a key is looked up in one place, and a misspelled key fails to compile.
- **Parameterized resources**: a translation places its parameters where its language needs them.
- **Build output in English**: a build log reads the same on every machine.

## Logging Override

- **Synchronous log I/O**: the callers of the log run on the UI thread inside a window procedure or the message loop, where **No async in a WndProc** prohibits `async` and `await`.
- **The logger's own write failures**: the logger has no other channel to report its own failure, and the specification requires a logging failure to stay silent to the user.

## Release Constraints

Users download ScreenNap from its GitHub Releases, so a release must carry exactly what the
gated build produced, and a version number must name one build.

- **Every version is released**: each version number names one published build (the reason of this section).
- **Every tag has a release**: no tag names a version nobody can download.
- **Assets from the gated build**: both ways of installing come from the same gated build.
- **Only the current version stays published**: no tag outlives its release, and users find only the version that is maintained.
