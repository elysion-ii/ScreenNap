---
status: active
created: 2026-07-18
---

# ScreenNap Rules

Application-specific deltas and overrides against the shared and stack rules in this
directory. On conflict, this file wins. The reasons for these rules are in
`ScreenNap.rationale.md` beside this file, under the same headings and labels.

## Repository Language

- **Instruction files in English**: `AGENTS.md`, this file and its rationale file, and all other agent instruction files in this repository are written in English
- **Code comments in English**: code comments are written in English
- **Concise, declarative rules**: keep rule content concise and declarative; reference source files or methods instead of including concrete code examples unless an example is essential

## Architecture

- **No UI framework**: ScreenNap uses raw Win32 API through P/Invoke; do not introduce WinForms, WPF, WinUI, or another UI framework
- **No runtime packages**: runtime functionality uses the .NET BCL and Win32 APIs without external NuGet runtime packages; centrally managed build-time analyzers with `PrivateAssets="all"` are permitted
- **Feature folders**: the source of `ScreenNap/` is grouped by feature (`standard.md` Code Organization). The feature folders are `Lifetime/` (startup, the single instance, the hidden message window and the routing of its messages to the other features, and shutdown), `Tray/` (the tray icon, its tooltip, and the context menu), `Blackout/` (blackout windows and their restoration after a display change), `Hotkeys/` (the global hotkeys), and `Identify/` (the monitor-identification overlays). A type that one feature uses lives in that feature's folder
- **Composition root**: `Program.cs` reads the values fixed at startup (the `SCREENNAP_LOG_DIR` setting, the default log directory, the current time for the first log entry, and the Windows UI language; specification RUN-2), opens the log with them, creates the Win32 implementations and the monitor enumerator, and starts `Lifetime/`. It decides nothing else
- **Shared homes**: a type that two or more features use lives in a shared home, never in a feature folder. The shared homes are `Monitors/` (monitor enumeration, names, and identity), `Notifications/` (how a failure reaches the user, and its wording), `Versioning/` (the product version), `Logging/`, `Native/` (P/Invoke declarations, Win32 constants, and native structures), and `Resources/` (localized strings and icons). A type moves from a feature folder to a shared home in the change that gives it a second feature
- **Dependency directions**: references between folders follow only these directions:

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

- **Single instance**: the named mutex in `Lifetime/` is the only permitted single-instance mechanism (specification LIFE-2)

## Win32 and P/Invoke

These rules apply to `ScreenNap/`, except **End-to-end declarations**, which applies to
`ScreenNap.E2ETests`.

- **End-to-end declarations**: `ScreenNap.E2ETests` keeps the Win32 declarations and constants its infrastructure needs in `Infrastructure/Win32.cs`, with the structures beside it, and checks every result it relies on
- **LibraryImport**: prefer `[LibraryImport]` over `[DllImport]` for new declarations
- **Declarations by DLL**: group declarations by DLL in `User32.cs`, `Gdi32.cs`, `Shell32.cs`, `Kernel32.cs`, `Cfgmgr32.cs`, and `Shcore.cs`, with the display-configuration functions of user32.dll in `DisplayConfig.cs`
- **Handles as IntPtr**: use `IntPtr` for HWND, HMENU, HICON, and other Win32 handles
- **Sequential structures**: native structures use `[StructLayout(LayoutKind.Sequential)]` or `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]`
- **Checked results**: check every P/Invoke return value and use `Marshal.GetLastWin32Error()` when the function documents `SetLastError = true` (`standard.md` Never swallow failures)
- **Win32 behind an API interface**: code that decides an outcome the specification states for a failed Win32 call makes that call through the API interface of its feature (e.g., `Tray/ITrayIconApi`) or, for the window functions several features call, through `Native/IWindowApi` — never through the P/Invoke declarations directly (`testing.md` Requirement Coverage). The interface's Win32 implementation (e.g., `Tray/Win32TrayIconApi`) converts arguments and results (native structures, strings, embedded icon resources) and decides no such outcome
- **Constants in one file**: place Win32 constants in `Native/WindowStyles.cs`
- **User-facing errors**: display user-facing errors through a tray notification balloon or a Win32 `MessageBox`

## Win32 Resource Cleanup

- **Release every registration**: destroy windows with `DestroyWindow`, remove the tray icon with `Shell_NotifyIcon(NIM_DELETE, ...)`, destroy menus with `DestroyMenu`, stop timers with `KillTimer`, and unregister window classes during shutdown
- **Cleanup points**: perform cleanup in the `WM_DESTROY` handler or the application shutdown path

## Window Procedures

- **Delegate lifetime**: keep each WndProc delegate in a field of the `Native/WindowClass` that registers it, and keep that `WindowClass` in an object that lives until the class is unregistered at shutdown. The window procedure is an instance method of that object, and each window's state is kept in that object, not in static state
- **Default processing**: call `DefWindowProc` for every message that is not handled explicitly
- **No async in a WndProc**: do not use `async` or `await` inside a WndProc (specification RUN-1)
- **Hidden message window messages**: the hidden message window handles `WM_TRAYICON`, `WM_COMMAND`, `WM_HOTKEY`, `WM_DISPLAYCHANGE`, the display-change and tray-retry `WM_TIMER`, the registered `TaskbarCreated` message, and `WM_CLOSE`. `WM_CLOSE` ends the message loop without destroying the window; the shutdown path destroys it
- **Blackout window messages**: the blackout window handles `WM_TIMER`, `WM_MOUSEMOVE`, `WM_SETCURSOR`, `WM_LBUTTONDBLCLK`, `WM_RBUTTONUP`, `WM_CLOSE` (ignored, specification WIN-6), and `WM_DESTROY`
- **Identify overlay messages**: the identify overlay handles `WM_PAINT`, `WM_TIMER`, and `WM_DESTROY`
- **Message lists stay complete**: the three lists above name every message each window acts on; a message added to a window procedure is added to its list in the same change

## System Tray Implementation

- **Tray menu focus**: call `SetForegroundWindow` on the hidden message window before `TrackPopupMenuEx`, and post `WM_NULL` to it after `TrackPopupMenuEx` returns

## Blackout Window Implementation

- **Window styles**: use `WS_POPUP` with `WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE` (specification WIN-1, WIN-2)
- **Shown without activation**: the blackout window and the identify overlay are created without `WS_VISIBLE` and shown with `SetWindowPos(HWND_TOPMOST, ...)` carrying `SWP_SHOWWINDOW | SWP_NOACTIVATE` (specification WIN-2, NFR-3)
- **Double-click class style**: include `CS_DBLCLKS` in the class style (specification WIN-4)
- **Black background**: use `GetStockObject(BLACK_BRUSH)` for the class background and let `DefWindowProc` handle `WM_ERASEBKGND` (specification WIN-1)
- **Topmost timer**: use a one-second `SetTimer` interval to reapply `SetWindowPos(HWND_TOPMOST, ...)` (specification WIN-3)
- **Single teardown path**: route all blackout teardown through `DestroyWindow`, and notify `BlackoutManager` from `WM_DESTROY` (specification INV-3)

## Monitor Enumeration Implementation

- **Friendly name order**: resolve friendly monitor names in this order: `QueryDisplayConfig` with `DisplayConfigGetDeviceInfo`, second-level `EnumDisplayDevices`, then `MONITORINFOEX.szDevice` with the `\\.\` prefix removed (specification MON-3)
- **Physical monitor identity**: identify a physical monitor as `docs/adr/0005-monitor-identity-by-serial-number-or-connection.md` decides: the EDID read from the monitor's device node, or the monitor's device interface path from `DisplayConfigGetDeviceInfo`

## Internationalization Implementation

- **Resource files**: store default English strings in `Resources/Strings.resx` and Japanese strings in `Resources/Strings.ja.resx` (specification L10N-1, L10N-2)
- **Resource keys**: use PascalCase resource keys with a category prefix and access values through the `Strings` class in `Resources/Strings.cs`
- **Parameterized resources**: format parameterized resources with `string.Format` and the user's culture
- **Build output in English**: build-script output is written in English

## Logging Override

- **Synchronous log I/O**: this rule overrides `standard.md` Synchronous vs Asynchronous and `dotnet.md` ASYNC for `Logging/LogFile.cs`. Log writes, the size check, the retention scan, and log deletion are synchronous
- **The logger's own write failures**: this rule overrides `standard.md` Failure Handling and Reporting (Never swallow failures) for the `catch` around a log-line write in `Logging/LogFile.cs`. The `catch` swallows the failure

## Release Constraints

- **Every version is released**: every `<Version>` change in `Directory.Build.props` is published as an annotated tag `v{version}` on `main` and a matching GitHub Release; the procedure is `docs/guides/release.md`
- **Every tag has a release**: every release tag has a corresponding GitHub Release
- **Assets from the gated build**: release assets are produced with `build/Build.ps1` and `build/Installer.ps1`, and every GitHub Release includes both `build/ScreenNap/ScreenNap.exe` and `build/Installer/ScreenNap-Setup-{version}.exe`
- **Only the current version stays published**: once a new release is verified, the previous version's tag and GitHub Release are deleted as a pair, locally and on `origin`
