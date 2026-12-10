---
status: active
created: 2026-11-24
---

# ScreenNap Code Map

Feature folders and homes of mechanisms shared across features in ScreenNap
(`docs/rules/documentation.md`, Code Map). What may live in each folder and which folder
may use which is stated in `docs/rules/ScreenNap.md` (Architecture).

| Path | Knowledge |
|---|---|
| `ScreenNap/Program.cs` | The composition root: the values read once at startup, the log opened with them, and the Win32 implementations handed to `Lifetime/` |
| `ScreenNap/Lifetime/` | Feature: startup and its failures, the single instance, the hidden message window and which feature each of its messages goes to, the tray icon's retry until the taskbar takes it, and shutdown |
| `ScreenNap/Tray/` | Feature: the tray icon, its image size and tooltip, tray notifications, and the context menu — its items, the text of each monitor's item, and what each command does |
| `ScreenNap/Blackout/` | Feature: blackout windows, which physical monitors are blacked out and which should be restored, waiting for display changes to settle, then closing, fitting, and restoring blackouts, and hiding the idle cursor |
| `ScreenNap/Hotkeys/` | Feature: the global hotkeys, their combinations and registration, and the action each one selects |
| `ScreenNap/Identify/` | Feature: the monitor-identification overlays, their size and timers, and which failures showing them reports |
| `ScreenNap/Monitors/` | Shared: how the active monitors are enumerated with their bounds, primary state, name, and identity; whether an enumeration is complete and which identities it could not read; what identifies a physical monitor (its EDID or its connection); and whether a monitor record denotes a blackout's monitor |
| `ScreenNap/Notifications/` | Shared: how a failure reaches the user while ScreenNap runs (`IUserNotifier`, the tray notification) and the wording of those notifications; the message boxes of startup and of a stop take their text from `Resources/` directly |
| `ScreenNap/Versioning/` | Shared: the product version this executable was built with and how it is shown as `ScreenNap X.Y.Z` |
| `ScreenNap/Logging/` | Shared: how every part of ScreenNap logs and where the entries go, which directory the log files go to, how a line is formatted and appended, how large one day's file grows, which old files are deleted, and how an exception or a Win32 error is named in an entry |
| `ScreenNap/Native/` | Shared: the P/Invoke declarations (one class per Win32 DLL, plus `DisplayConfig` for the display-configuration functions of user32.dll), the native structures and delegates they take, the Win32 constants (`WindowStyles.cs`), the parts packed into a message's parameters, the window functions several features call behind `IWindowApi`, and how a window class is registered, kept alive, and unregistered |
| `ScreenNap/Resources/` | Shared: the localized user-facing strings, how one is looked up and what is shown when the lookup fails, and the icons |
| `ScreenNap/app.manifest` | That ScreenNap is aware of each monitor's DPI, so it works in physical pixels |
| `ScreenNap.Tests/<folder>/` | The unit tests of the source folder of the same name, and the test doubles only those tests use (e.g., `Blackout/FakeBlackoutWindowFactory.cs`, `Monitors/FakeMonitorApi.cs`) |
| `ScreenNap.Tests/TestDoubles/` | Shared test infrastructure: capturing what the code under test logs and notifies (`LogCapture`, `LogAssert`, `FakeUserNotifier`), setting the culture for a test (`CultureScope`), building an enumeration that read every monitor (`Enumerations`), and standing in for the window, tray, menu, hotkey, and overlay-painting functions while failing the calls a test names (`FakeWindowApi`, `FakeTrayIconApi`, `FakePopupMenuApi`, `FakeHotkeyApi`, `FakeOverlayPaintApi`) |
| `ScreenNap.E2ETests/Infrastructure/` | Shared end-to-end infrastructure: starting the built ScreenNap with a log directory of its own, driving its message window and menu, reading its log, measuring and suspending its UI thread, and stopping it (`ScreenNapApp`); the log texts the tests wait for (`LogEntries`); waiting for a condition with a time limit (`Wait`); finding the built executable, the release assets, and scratch directories (`TestAssets`); reading windows, monitors, pixels, and the cursor (`Desktop`); pressing and taking hotkeys (`Keyboard`); driving the installer wizard and recording a failed wait (`SetupWizard`); answering the interactive uninstaller's dialogs (`InteractiveUninstall`); keeping another process's thread from answering (`ThreadSuspension`); and the Win32 declarations these use (`Win32` and the structures beside it) |
