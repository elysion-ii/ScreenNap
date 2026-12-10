using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

namespace ScreenNap.E2ETests.Infrastructure;

// Drives the interactive Inno Setup wizard through UI Automation, which invokes a control
// whichever window is active. The controls of every page exist at once; only the current
// page's controls are on screen.
internal sealed class SetupWizard : IDisposable
{
    // The installer and the .tmp process it extracts and runs the wizard in share this prefix
    private const string SetupProcessPrefix = "ScreenNap-Setup-";
    private const string WizardTitlePrefix = "Setup - ";
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);
    // In the test's build output, which no commit takes
    private static readonly string s_failureFolder = Path.Combine(AppContext.BaseDirectory, "SetupWizardFailures");

    private readonly Process _setup;
    private readonly UIA3Automation _automation;
    private Window? _wizard;

    private SetupWizard(Process setup, UIA3Automation automation)
    {
        _setup = setup;
        _automation = automation;
    }

    private Window Wizard => _wizard ?? throw new InvalidOperationException("The wizard has not been found");

    // Starts the installer with its own arguments (for example /DIR=) and waits for its wizard;
    // a wizard that does not appear leaves no process or automation object behind
    internal static async Task<SetupWizard> StartAsync(string installer, string arguments = "", CancellationToken cancellationToken = default)
    {
        Process setup = Process.Start(new ProcessStartInfo(installer, arguments) { UseShellExecute = false })
            ?? throw new InvalidOperationException($"{installer} did not start");
        SetupWizard wizard;
        try
        {
            wizard = new SetupWizard(setup, new UIA3Automation());
        }
        catch
        {
            try
            {
                StopSetupProcesses();
            }
            finally
            {
                setup.Dispose();
            }
            throw;
        }

        try
        {
            wizard._wizard = await wizard.UntilAsync(
                () => wizard.SetupWindows().FirstOrDefault(window => window.Title.StartsWith(WizardTitlePrefix, StringComparison.Ordinal)),
                "Setup shows its wizard",
                cancellationToken);
            return wizard;
        }
        catch
        {
            wizard.Dispose();
            throw;
        }
    }

    internal Task WaitForButtonAsync(string name, CancellationToken cancellationToken = default) => ButtonAsync(name, cancellationToken);

    // Presses the button and waits until the page changes, so the next step acts on the next page
    internal async Task PressAsync(string name, CancellationToken cancellationToken = default)
    {
        string before = PageText();
        (await ButtonAsync(name, cancellationToken)).Invoke();
        await UntilAsync(() => PageText() != before ? this : null, $"the wizard leaves the page after \"{name}\"", cancellationToken);
    }

    // The last button closes the wizard instead of changing its page
    internal async Task PressFinishAsync(string name, CancellationToken cancellationToken = default)
        => (await ButtonAsync(name, cancellationToken)).Invoke();

    internal async Task SelectAsync(string name, CancellationToken cancellationToken = default)
    {
        RadioButton radio = await RadioAsync(name, cancellationToken);
        radio.IsChecked = true;
        await UntilAsync(() => radio.IsChecked ? radio : null, $"the option \"{name}\" is selected", cancellationToken);
    }

    internal async Task<bool> IsSelectedAsync(string name, CancellationToken cancellationToken = default)
        => (await RadioAsync(name, cancellationToken)).IsChecked;

    internal async Task<string> MemoTextAsync(CancellationToken cancellationToken = default)
        => (await UntilAsync(() => OnScreen(ControlType.Edit).FirstOrDefault()?.AsTextBox(), "the wizard's memo", cancellationToken)).Text;

    // Whether the check box of the current page is checked, as Inno Setup's check list reports
    // it through MSAA
    internal async Task<bool> IsCheckedAsync(string name, CancellationToken cancellationToken = default)
        => IsMsaaChecked(await CheckBoxAsync(name, cancellationToken));

    // Inno Setup's check list reports its items' state through MSAA but takes neither UI
    // Automation's toggle nor MSAA's default action, so the item is clicked as a user does
    internal async Task UncheckAsync(string name, CancellationToken cancellationToken = default)
    {
        AutomationElement item = await CheckBoxAsync(name, cancellationToken);
        if (IsMsaaChecked(item))
        {
            Wizard.SetForeground();
            item.Click(moveMouse: true);
        }
        await UntilAsync(() => IsMsaaChecked(item) ? null : item, $"the check box \"{name}\" is cleared", cancellationToken);
    }

    private Task<AutomationElement> CheckBoxAsync(string name, CancellationToken cancellationToken)
        => UntilAsync(() => OnScreen(ControlType.CheckBox).FirstOrDefault(c => Matches(c, name)), $"the check box \"{name}\"", cancellationToken);

    private static bool IsMsaaChecked(AutomationElement item)
        => (item.Patterns.LegacyIAccessible.Pattern.State.Value & AccessibilityState.STATE_SYSTEM_CHECKED) != 0;

    internal void WaitForExit()
    {
        if (!_setup.WaitForExit(s_timeout))
            throw new TimeoutException("Setup did not finish");
    }

    public void Dispose()
    {
        try
        {
            StopSetupProcesses();
        }
        finally
        {
            _setup.Dispose();
            _automation.Dispose();
        }
    }

    private Task<Button> ButtonAsync(string name, CancellationToken cancellationToken)
        => UntilAsync(
            () => OnScreen(ControlType.Button).FirstOrDefault(button => Readable(() => button.IsEnabled) && Matches(button, name))?.AsButton(),
            $"the wizard enables \"{name}\"",
            cancellationToken);

    private Task<RadioButton> RadioAsync(string name, CancellationToken cancellationToken)
        => UntilAsync(() => OnScreen(ControlType.RadioButton).FirstOrDefault(radio => Matches(radio, name))?.AsRadioButton(), $"the option \"{name}\"", cancellationToken);

    private List<AutomationElement> OnScreen(ControlType type)
    {
        try
        {
            return [.. Wizard.FindAllDescendants(cf => cf.ByControlType(type)).Where(element => !element.Properties.IsOffscreen.ValueOrDefault)];
        }
        catch (COMException)
        {
            // The wizard changed its page while it was being read
            return [];
        }
    }

    private string PageText() => string.Join(" | ", OnScreen(ControlType.Text).Select(text => Readable(() => text.Name) ?? string.Empty));

    private List<Window> SetupWindows()
    {
        var windows = new List<Window>();
        foreach (int processId in SetupProcessIds())
        {
            try
            {
                windows.AddRange(_automation.GetDesktop()
                    .FindAllChildren(cf => cf.ByProcessId(processId).And(cf.ByControlType(ControlType.Window)))
                    .Select(window => window.AsWindow()));
            }
            catch (COMException)
            {
                // A window that closed while it was being read
            }
        }
        return windows;
    }

    private static List<int> SetupProcessIds()
    {
        Process[] processes = Process.GetProcesses();
        try
        {
            return [.. processes.Where(p => p.ProcessName.StartsWith(SetupProcessPrefix, StringComparison.OrdinalIgnoreCase)).Select(p => p.Id)];
        }
        finally
        {
            foreach (Process process in processes)
                process.Dispose();
        }
    }

    // Stops the wizard a failed test leaves open
    private static void StopSetupProcesses()
    {
        foreach (int processId in SetupProcessIds())
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                process.Kill(entireProcessTree: true);
                _ = process.WaitForExit(s_timeout);
            }
            catch (ArgumentException)
            {
                // A process that already ended
            }
        }
    }

    // A control's name as UI Automation reports it may keep the caption's access-key ampersand
    private static bool Matches(AutomationElement element, string name)
        => Readable(() => element.Name)?.Replace("&", string.Empty, StringComparison.Ordinal) == name;

    // A property of a control that the wizard removed while it was being read has no value
    private static T? Readable<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (COMException)
        {
            return default;
        }
    }

    private async Task<T> UntilAsync<T>(Func<T?> probe, string description, CancellationToken cancellationToken) where T : class
    {
        T? found = null;
        try
        {
            await Wait.UntilAsync(_ => Task.FromResult((found = probe()) is not null), s_timeout, description, cancellationToken);
        }
        catch (TimeoutException timeout)
        {
            throw new TimeoutException($"{timeout.Message}. The screen and the wizard's controls at that moment are in {await RecordScreenAsync(cancellationToken)}.*", timeout);
        }
        return found!;
    }

    // Saves the whole screen, so a message box over the wizard shows too, and every control of
    // the wizard with its state
    private async Task<string> RecordScreenAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(s_failureFolder);
        string stem = Path.Combine(s_failureFolder, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture));
        using (CaptureImage screen = Capture.Screen())
            screen.ToFile(stem + ".png");

        var lines = new List<string>();
        try
        {
            if (_wizard is not null)
            {
                lines.AddRange(_wizard.FindAllDescendants().Select(element =>
                    $"{element.Properties.ControlType.ValueOrDefault} \"{element.Properties.Name.ValueOrDefault}\" enabled={element.Properties.IsEnabled.ValueOrDefault} offscreen={element.Properties.IsOffscreen.ValueOrDefault}"));
            }
            lines.AddRange(SetupWindows().Select(window => $"window \"{window.Title}\""));
        }
        catch (COMException exception)
        {
            lines.Add($"Reading the controls failed: {exception.Message}");
        }
        await File.WriteAllLinesAsync(stem + ".txt", lines, cancellationToken);
        return stem;
    }
}
