# ScreenNap

A lightweight Windows system tray application that displays fullscreen black windows on selected monitors to protect OLED screens from burn-in.

## Why?

OLED monitors use self-emitting pixels. When displaying pure black (#000000), no current flows through the pixels, effectively turning them off. ScreenNap leverages this by covering selected monitors with a fullscreen black window, providing the same burn-in protection as turning off the monitor -- without disrupting the Windows display configuration (monitor layout, orientation, window positions).

## Features

- System tray resident with normal/active state icons
- Per-monitor blackout toggle via context menu
- Friendly monitor names (e.g., "ASUS VG32UQ1B" instead of "\\\\.\\DISPLAY1")
- Multiple monitors can be blacked out simultaneously
- Double-click or right-click on black window to dismiss
- Auto-hide cursor on blackout window after 10 seconds of inactivity
- Single-instance enforcement
- File-based logging with automatic rotation and retention
- Zero external runtime dependencies

## Requirements

- Windows 10 or later (x64)

## Installation

### Portable

Download `ScreenNap.exe` from [Releases](https://github.com/elysion-ii/ScreenNap/releases) and run it. No installation required.

### Installer

Download `ScreenNap-Setup-x.x.x.exe` from [Releases](https://github.com/elysion-ii/ScreenNap/releases) and follow the setup wizard. Optionally register for Windows startup.

Default install path: `%LocalAppData%\Programs\ScreenNap`

## Building from Source

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Visual Studio Build Tools with the C++ desktop workload (`Microsoft.VisualStudio.Component.VC.Tools.x86.x64`) — the Native AOT publish links with MSVC
- `C:\Program Files (x86)\Microsoft Visual Studio\Installer` on `PATH` — the MSVC environment script invokes `vswhere` by bare name, and the publish fails with `MSB3073` when the directory is missing from `PATH`
- (Optional) [Inno Setup 6.3 or later](https://jrsoftware.org/isdl.php) for creating the installer

### Build

```
cd build
Menu.bat
```

Or directly:

```
powershell -ExecutionPolicy Bypass -File build/Build.ps1
```

## Usage

### Dismiss a Blackout

- **Double-click** anywhere on the black window
- **Right-click** anywhere on the black window (safety fallback for when the main monitor is blacked out)

### Logs

Log files are written to `%LocalAppData%\ScreenNap\Logs\` with daily rotation and 7-day retention. Set the `SCREENNAP_LOG_DIR` environment variable to an absolute directory path to write them there instead. Each line carries the local time with its UTC offset.

| Level | Description |
|-------|-------------|
| INFO | Application lifecycle, blackout events, monitor enumeration |
| WARN | Failures ScreenNap works around and continues after (e.g., a hotkey another application holds, a rejected `SCREENNAP_LOG_DIR`) |
| ERROR | Failures that leave something you asked for undone, the ones a notification or message box tells you about (e.g., a blackout that cannot be created or released) |

### Adding a Language

ScreenNap ships English and Japanese, and every other Windows display language receives English (`docs/specs/ScreenNap.md`, L10N-1 and L10N-2). A new language therefore starts in the specification: add it to L10N-1 and update the tests that pin which language each culture receives (`ScreenNap.Tests/Resources/StringsTests.cs`), then create `ScreenNap/Resources/Strings.xx.resx` (where `xx` is the language code, e.g., `fr`, `de`, `ko`) with every key of `Strings.resx` translated. No code changes are required — .NET picks the resource file automatically based on the Windows display language.

## Technology

- **C#** on **.NET 10.0 LTS**
- **Raw Win32 API** via P/Invoke (no WinForms, WPF, or WinUI)
- Zero runtime NuGet dependencies; the build uses private analyzer packages

## License

[MIT](LICENSE)
