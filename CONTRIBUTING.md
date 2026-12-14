# Contributing to ScreenNap

Thank you for your interest in contributing!

## Prerequisites

Windows 10 or later (x64) with the tools listed under Building from Source → Prerequisites
in [README.md](README.md#prerequisites). The full build in step 4 of Submitting Changes
publishes a Native AOT executable, which needs the MSVC tools listed there.

## Getting Started

```
git clone https://github.com/elysion-ii/ScreenNap.git
cd ScreenNap
dotnet build ScreenNap/ScreenNap.csproj -c Release
```

## Architecture Constraints

ScreenNap's architecture constraints (raw Win32 only, no runtime NuGet packages, the
feature folders and their dependency directions) are stated in `docs/rules/ScreenNap.md`. Read
`AGENTS.md` first: it explains how the rule files under `docs/rules/` are organized and
which of them apply, and it lists the commands that verify a change.

## Submitting Changes

1. Fork the repository
2. Create a feature branch (`git checkout -b feat/your-feature`)
3. Make your changes
4. Verify the full build passes: `powershell -ExecutionPolicy Bypass -File build/Build.ps1` (format check, requirement coverage, and tests run before publishing)
5. Commit with a clear message using [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `refactor:`, etc.)
6. Run the end-to-end tests: `dotnet test ScreenNap.E2ETests/ScreenNap.E2ETests.csproj`. They drive the built ScreenNap on an interactive desktop, covering your monitors and pressing keys for the duration, so exit any running ScreenNap first; the installer tests also need `build/Installer.ps1` to have run, on a machine where ScreenNap is not installed
7. Open a Pull Request against `main`, and run the end-to-end tests again after every later push to it

CI will automatically verify your PR builds successfully.

## Adding a Language

Add the language to L10N-1 in `docs/specs/ScreenNap.md` and to the tests that pin which language each culture receives (`ScreenNap.Tests/Resources/StringsTests.cs`) first, because the specification limits ScreenNap to English and Japanese. Then create `ScreenNap/Resources/Strings.xx.resx` with every key of `Strings.resx` translated. No code changes are required. See the existing `.resx` files for the string keys.

## Reporting Issues

Use [GitHub Issues](https://github.com/elysion-ii/ScreenNap/issues). Include:

- Windows version
- ScreenNap version (shown in log file as `Application started (vX.X.X)`)
- Steps to reproduce
- Log file contents (`%LocalAppData%\ScreenNap\Logs\`)
