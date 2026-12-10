using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;

namespace ScreenNap.E2ETests.Infrastructure;

// Drives the interactive uninstaller through UI Automation. The uninstaller runs from a copy
// of itself that it starts in the temporary folder, so its dialogs are found among the
// windows of processes started since it was launched, by the buttons they offer.
internal sealed class InteractiveUninstall : IDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);
    // Process start times are read from another clock than the test's; a dialog's process
    // may appear to start this much before the launch
    private static readonly TimeSpan s_startTimeTolerance = TimeSpan.FromSeconds(1);

    private readonly Process _uninstaller;
    private readonly DateTime _launchedAt;
    private readonly UIA3Automation _automation;
    // Every process whose dialog this run found, so Dispose can stop what a failed test leaves
    private readonly HashSet<int> _dialogProcessIds = [];

    private InteractiveUninstall(Process uninstaller, DateTime launchedAt, UIA3Automation automation)
    {
        _uninstaller = uninstaller;
        _launchedAt = launchedAt;
        _automation = automation;
    }

    // Starts the uninstaller without switches, so it asks the user what to do
    internal static InteractiveUninstall Start(string uninstaller)
    {
        DateTime launchedAt = DateTime.Now;
        Process process = Process.Start(new ProcessStartInfo(uninstaller) { UseShellExecute = false })
            ?? throw new InvalidOperationException($"{uninstaller} did not start");
        try
        {
            return new InteractiveUninstall(process, launchedAt, new UIA3Automation());
        }
        catch
        {
            try
            {
                StopProcess(process.Id);
            }
            finally
            {
                process.Dispose();
            }
            throw;
        }
    }

    // The first line of every button of the dialog that offers the button with that caption
    internal async Task<IReadOnlyList<string>> ButtonsOfDialogWithAsync(string caption, CancellationToken cancellationToken = default)
    {
        (Window dialog, _) = await DialogWithAsync(element => FirstLine(Readable(() => element.Name)) == caption, $"\"{caption}\"", cancellationToken);
        return [.. Buttons(dialog).Select(element => FirstLine(Readable(() => element.Name)))];
    }

    // Presses the button with that caption, one the uninstaller's script words
    internal Task PressAsync(string caption, CancellationToken cancellationToken = default)
        => PressAsync(element => FirstLine(Readable(() => element.Name)) == caption, $"\"{caption}\"", cancellationToken);

    // Presses a message's standard button, found by its control ID (for example IDYES) or by its
    // English caption: a button Windows supplies is worded in Windows' display language and
    // carries its control ID, while one the uninstaller words itself is English and may carry
    // another ID
    internal Task PressStandardAsync(int controlId, string englishCaption, CancellationToken cancellationToken = default)
        => PressAsync(
            element => IsControl(element, controlId) || FirstLine(Readable(() => element.Name)) == englishCaption,
            $"the standard button {controlId} (\"{englishCaption}\")",
            cancellationToken);

    // Presses the button of the dialog that offers it, and waits until that dialog is gone, so
    // the next step acts on the dialog that follows
    private async Task PressAsync(Func<AutomationElement, bool> isButton, string description, CancellationToken cancellationToken)
    {
        (Window dialog, AutomationElement target) = await DialogWithAsync(isButton, description, cancellationToken);
        IntPtr handle = dialog.Properties.NativeWindowHandle.ValueOrDefault;
        target.AsButton().Invoke();
        await Wait.UntilAsync(
            _ => Task.FromResult(!DialogWindows().Any(window => window.Properties.NativeWindowHandle.ValueOrDefault == handle)),
            s_timeout,
            $"the dialog closes after {description}",
            cancellationToken);
    }

    // Waits until the uninstaller and every process whose dialog it showed have ended
    internal Task WaitForExitAsync(CancellationToken cancellationToken = default)
        => Wait.UntilAsync(
            _ => Task.FromResult(_uninstaller.HasExited && _dialogProcessIds.All(HasExited)),
            s_timeout,
            "the uninstaller ends",
            cancellationToken);

    public void Dispose()
    {
        try
        {
            foreach (int processId in _dialogProcessIds.Append(_uninstaller.Id))
                StopProcess(processId);
        }
        finally
        {
            _uninstaller.Dispose();
            _automation.Dispose();
        }
    }

    private async Task<(Window Dialog, AutomationElement Button)> DialogWithAsync(Func<AutomationElement, bool> isButton, string description, CancellationToken cancellationToken)
    {
        (Window Dialog, AutomationElement Button)? found = null;
        try
        {
            await Wait.UntilAsync(
                _ =>
                {
                    found = DialogWindows()
                        .Select(window => (Window: window, Button: Buttons(window).FirstOrDefault(isButton)))
                        .Where(candidate => candidate.Button is not null)
                        .Select(candidate => ((Window, AutomationElement)?)(candidate.Window, candidate.Button!))
                        .FirstOrDefault();
                    return Task.FromResult(found is not null);
                },
                s_timeout,
                $"the uninstaller shows a dialog offering {description}",
                cancellationToken);
        }
        catch (TimeoutException timeout)
        {
            throw new TimeoutException($"{timeout.Message}. Buttons on screen: {DescribeButtons()}", timeout);
        }
        _ = _dialogProcessIds.Add(found!.Value.Dialog.Properties.ProcessId.ValueOrDefault);
        return found.Value;
    }

    // Every button of the dialogs on screen, with its name and automation ID, for a failed wait
    private string DescribeButtons()
        => string.Join(" | ", DialogWindows().SelectMany(window => Buttons(window).Select(element =>
            $"\"{Readable(() => window.Title)}\": \"{Readable(() => element.Name)}\" ({Readable(() => element.AutomationId)})")));

    // A message box's button carries its control ID as its automation ID; a task dialog's
    // common button carries it after a prefix
    private static bool IsControl(AutomationElement element, int controlId)
    {
        string id = Readable(() => element.AutomationId) ?? string.Empty;
        string expected = controlId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return id == expected || id.EndsWith("_" + expected, StringComparison.Ordinal);
    }

    // The top-level windows of the processes started since the launch
    private List<Window> DialogWindows()
    {
        HashSet<int> started = StartedProcessIds();
        try
        {
            return [.. _automation.GetDesktop()
                .FindAllChildren(cf => cf.ByControlType(ControlType.Window))
                .Where(window => started.Contains(Readable(() => window.Properties.ProcessId.ValueOrDefault)))
                .Select(window => window.AsWindow())];
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // A window closed while the desktop was being read
            return [];
        }
    }

    private HashSet<int> StartedProcessIds()
    {
        Process[] processes = Process.GetProcesses();
        var started = new HashSet<int>();
        try
        {
            foreach (Process process in processes)
            {
                // A process another account owns hides its start time; the uninstaller runs as the test does
                if (Readable(() => process.StartTime) is { } startTime && startTime >= _launchedAt - s_startTimeTolerance)
                    _ = started.Add(process.Id);
            }
        }
        finally
        {
            foreach (Process process in processes)
                process.Dispose();
        }
        return started;
    }

    private static List<AutomationElement> Buttons(Window window)
    {
        try
        {
            return [.. window.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))];
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // The dialog closed while it was being read
            return [];
        }
    }

    // A command link's name carries its note on the lines after its caption
    private static string FirstLine(string? name) => (name ?? string.Empty).Split('\n')[0].Replace("&", string.Empty, StringComparison.Ordinal).Trim();

    private static bool HasExited(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return process.HasExited;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    private static void StopProcess(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                _ = process.WaitForExit(s_timeout);
            }
        }
        catch (ArgumentException)
        {
            // A process that already ended
        }
    }

    // A value a process or control that went away while it was being read no longer has
    private static T? Readable<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return default;
        }
    }
}
