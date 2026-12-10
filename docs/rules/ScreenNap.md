---
status: active
created: 2026-07-18
---

# ScreenNap Rules

Application-specific deltas and overrides against `standard.md` and `dotnet.md` in this
directory. On conflict, this file wins.

## Repository Language

- `AGENTS.md`, this file, and all other agent instruction files in this repository must be written in English, so every agent and contributor reads the same text whatever their own language
- Keep rule content concise and declarative; reference source files or methods instead of including concrete code examples unless an example is essential, because a copied example drifts from the code it shows

## Architecture

These rules keep ScreenNap a small native executable that installs nothing besides itself
(specification NFR-4, G2) and keep each feature's code where a change to that feature
finds it.

- ScreenNap must use raw Win32 API through P/Invoke; do not introduce WinForms, WPF, WinUI, or another UI framework. ScreenNap shows no window of its own besides blackouts and overlays, and a UI framework would add runtime and size for nothing it needs
- Runtime functionality must use the .NET BCL and Win32 APIs without external NuGet runtime packages; centrally managed build-time analyzers with `PrivateAssets="all"` are permitted, because they never reach the executable
- **Feature folders**: the source of `ScreenNap/` is grouped by feature, as `standard.md` Code Organization requires. The feature folders are `Lifetime/` (startup, the single instance, the hidden message window and the routing of its messages to the other features, and shutdown), `Tray/` (the tray icon, its tooltip, and the context menu), `Blackout/` (blackout windows and their restoration after a display change), `Hotkeys/` (the global hotkeys), and `Identify/` (the monitor-identification overlays). A type that one feature uses lives in that feature's folder
- **Composition root**: `Program.cs` reads the values fixed at startup (the `SCREENNAP_LOG_DIR` setting, the default log directory, the current time for the first log entry, and the Windows UI language; specification RUN-2), opens the log with them, creates the Win32 implementations and the monitor enumerator, and starts `Lifetime/`. It decides nothing else, so every decision stays in a folder whose code unit tests reach with values of their own
- **Shared homes**: a type that two or more features use lives in a shared home, never in a feature folder. The shared homes are `Monitors/` (monitor enumeration, names, and identity), `Notifications/` (how a failure reaches the user, and its wording), `Versioning/` (the product version), `Logging/`, `Native/` (P/Invoke declarations, Win32 constants, and native structures), and `Resources/` (localized strings and icons). A type moves from a feature folder to a shared home in the change that gives it a second feature, so no feature depends on another feature for something both share
- **Dependency directions**: references between folders follow only these directions, so no feature depends on a feature that depends on it, and a shared home never depends on a feature:

```text
Program.cs     → every folder
Lifetime/      → Tray/, Blackout/, Hotkeys/, Identify/, Monitors/, Versioning/, Logging/, Native/, Resources/
Tray/          → Blackout/, Monitors/, Notifications/, Versioning/, Logging/, Native/, Resources/
Hotkeys/       → Blackout/, Identify/, Monitors/, Notifications/, Logging/, Native/
Identify/      → Monitors/, Notifications/, Logging/, Native/
Blackout/      → Monitors/, Notifications/, Logging/, Native/
Monitors/      → Logging/, Native/
Notifications/ → Resources/
Versioning/    → BCL only
Logging/       → BCL only
Resources/     → BCL only
Native/        → no project dependencies
```

- The named mutex in `Lifetime/` is the only permitted single-instance mechanism, so one check decides whether this launch runs (specification LIFE-2)

## Win32 and P/Invoke

These rules apply to `ScreenNap/`. `ScreenNap.E2ETests` keeps the Win32 declarations and
constants its infrastructure needs in `Infrastructure/Win32.cs`, with the structures
beside it, and checks every result it relies on, because a test that reads a failed call
as a value can pass while the behavior is broken.

- Prefer `[LibraryImport]` over `[DllImport]` for new declarations: its marshalling code is generated at compile time, so it needs no runtime marshalling under Native AOT and can be read in the build output
- Group declarations by DLL in `User32.cs`, `Gdi32.cs`, `Shell32.cs`, `Kernel32.cs`, `Cfgmgr32.cs`, and `Shcore.cs`, with the display-configuration functions of user32.dll in `DisplayConfig.cs`, so a declaration is found by the DLL that exports it
- Use `IntPtr` for HWND, HMENU, HICON, and other Win32 handles, so a handle never passes for a number and keeps the pointer size of the process
- Native structures must use `[StructLayout(LayoutKind.Sequential)]` or `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]`, so their fields keep the native order and Windows reads them as it writes them
- Check every P/Invoke return value and use `Marshal.GetLastWin32Error()` when the function documents `SetLastError = true`, because a Win32 call fails by its return value alone and the error code is what tells the cause in the log (`standard.md` Never swallow failures)
- **Win32 behind an API interface**: code that decides an outcome the specification states for a failed Win32 call makes that call through the API interface of its feature (e.g., `Tray/ITrayIconApi`) or, for the window functions several features call, through `Native/IWindowApi` — never through the P/Invoke declarations directly — so a unit test can make the call fail and check that outcome (`testing.md` Requirement Coverage). The interface's Win32 implementation (e.g., `Tray/Win32TrayIconApi`) converts arguments and results (native structures, strings, embedded icon resources) and decides no such outcome
- Place Win32 constants in `Native/WindowStyles.cs`, so each value Windows defines exists once
- Display user-facing errors through a tray notification balloon or a Win32 `MessageBox`, the two ways a window-less tray application can reach the user

## Win32 Resource Cleanup

ScreenNap stays resident, so every handle, timer, and registration it leaves behind
accumulates for the life of the session.

- Destroy windows with `DestroyWindow`, remove the tray icon with `Shell_NotifyIcon(NIM_DELETE, ...)`, destroy menus with `DestroyMenu`, stop timers with `KillTimer`, and unregister window classes during shutdown
- Perform cleanup in the `WM_DESTROY` handler or the application shutdown path, the two points at which Windows guarantees the window still exists

## Window Procedures

- Keep each WndProc delegate in a field of the `Native/WindowClass` that registers it, and keep that `WindowClass` in an object that lives until the class is unregistered at shutdown, so garbage collection cannot reclaim a delegate Windows can still call. The window procedure is an instance method of that object, so each window's state is found in the object rather than in static state
- Call `DefWindowProc` for every message that is not handled explicitly, so Windows' default behavior (painting, activation, system commands) still applies
- Do not use `async` or `await` inside a WndProc: Windows needs the message's result when the procedure returns, and an awaited continuation would run after it, outside the order of the message loop (specification RUN-1)
- The hidden message window handles `WM_TRAYICON`, `WM_COMMAND`, `WM_HOTKEY`, `WM_DISPLAYCHANGE`, the display-change and tray-retry `WM_TIMER`, the registered `TaskbarCreated` message, and `WM_CLOSE`. `WM_CLOSE` ends the message loop without destroying the window, because the shutdown path still needs the window to unregister the hotkeys; the shutdown path destroys it
- The blackout window handles `WM_TIMER`, `WM_MOUSEMOVE`, `WM_SETCURSOR`, `WM_LBUTTONDBLCLK`, `WM_RBUTTONUP`, `WM_CLOSE` (ignored, specification WIN-6), and `WM_DESTROY`
- The identify overlay handles `WM_PAINT`, `WM_TIMER`, and `WM_DESTROY`
- These lists name every message each window acts on, so a message added to a window procedure is added here in the same change and a reader knows from this file what each window reacts to

## System Tray Implementation

- Call `SetForegroundWindow` on the hidden message window before `TrackPopupMenuEx`, and post `WM_NULL` to it after `TrackPopupMenuEx` returns: without them, a tray menu stays open after the user clicks elsewhere, and the next click on the icon fails to open it (Microsoft KB Q135788)

## Blackout Window Implementation

- Use `WS_POPUP` with `WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE`: a popup has no frame to cover, a tool window stays out of the taskbar and Alt+Tab, and the window stays above ordinary windows without taking focus (specification WIN-1, WIN-2)
- **Shown without activation**: the blackout window and the identify overlay are created without `WS_VISIBLE` and shown with `SetWindowPos(HWND_TOPMOST, ...)` carrying `SWP_SHOWWINDOW | SWP_NOACTIVATE`, because a window created with `WS_VISIBLE` becomes the foreground window whenever ScreenNap owns the foreground at that moment (specification WIN-2, NFR-3)
- Include `CS_DBLCLKS` in the class style, without which Windows sends no `WM_LBUTTONDBLCLK` and a double-click cannot dismiss the blackout (specification WIN-4)
- Use `GetStockObject(BLACK_BRUSH)` for the class background and let `DefWindowProc` handle `WM_ERASEBKGND`, so Windows paints the window pure black without paint code of ScreenNap's own (specification WIN-1)
- Use a one-second `SetTimer` interval to reapply `SetWindowPos(HWND_TOPMOST, ...)` (specification WIN-3)
- Route all blackout teardown through `DestroyWindow`, and notify `BlackoutManager` from `WM_DESTROY`, so every way a blackout ends updates the live blackout state in one place (specification INV-3)

## Monitor Enumeration Implementation

- Resolve friendly monitor names in this order: `QueryDisplayConfig` with `DisplayConfigGetDeviceInfo`, second-level `EnumDisplayDevices`, then `MONITORINFOEX.szDevice` with the `\\.\` prefix removed; this is the order of specification MON-3, from the name a user recognizes to the one that always exists
- Identify a physical monitor as `docs/adr/0005-monitor-identity-by-serial-number-or-connection.md` decides: the EDID read from the monitor's device node, or the monitor's device interface path from `DisplayConfigGetDeviceInfo`

## Internationalization Implementation

- Store default English strings in `Resources/Strings.resx` and Japanese strings in `Resources/Strings.ja.resx`, so .NET's resource fallback gives every other culture English (specification L10N-1, L10N-2)
- Use PascalCase resource keys with a category prefix and access values through the `Strings` class in `Resources/Strings.cs`, so a key is looked up in one place and a misspelled key fails to compile
- Format parameterized resources with `string.Format` and the user's culture, so a translation places its parameters where its language needs them
- Build-script output must be written in English, so a build log reads the same on every machine

## Logging Override

- **Synchronous log I/O**: this section overrides `standard.md` Synchronous vs Asynchronous and `dotnet.md` ASYNC for `Logging/LogFile.cs`. Log writes, the size check, the retention scan, and log deletion are synchronous, because their callers run on the UI thread inside a window procedure or the message loop, where Window Procedures in this file prohibits `async` and `await`
- **The logger's own write failures**: this section overrides `standard.md` Failure Handling and Reporting (Never swallow failures) for the `catch` around a log-line write in `Logging/LogFile.cs`. The `catch` swallows the failure, because the logger has no other channel to report its own failure, and the specification requires a logging failure to stay silent to the user

## Release Constraints

Users download ScreenNap from its GitHub Releases, so a release must carry exactly what
the gated build produced, and a version number must name one build.

- Every `<Version>` change in `Directory.Build.props` must be published as an annotated tag `v{version}` on `main` and a matching GitHub Release; the procedure is `docs/guides/release.md`
- Every release tag must have a corresponding GitHub Release, so no tag names a version nobody can download
- Release assets must be produced with `build/Build.ps1` and `build/Installer.ps1`, and every GitHub Release must include both `build/ScreenNap/ScreenNap.exe` and `build/Installer/ScreenNap-Setup-{version}.exe`, so both ways of installing come from the same gated build
- Only the current version stays published: once a new release is verified, the previous version's tag and GitHub Release must be deleted as a pair, locally and on `origin`, so that no tag outlives its release and users find only the version that is maintained
