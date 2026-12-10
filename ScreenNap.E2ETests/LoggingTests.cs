using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using ScreenNap.E2ETests.Infrastructure;
using Xunit;

namespace ScreenNap.E2ETests;

public sealed partial class LoggingTests
{
    private static readonly DateTime s_longAgo = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Local);
    private static readonly DateTime s_farFuture = new(2999, 1, 1, 0, 0, 0, DateTimeKind.Local);

    public LoggingTests() => TestAssets.RequireNoRunningScreenNap();

    [Fact]
    [Trait("Requirement", "LOG-1")]
    [Trait("Requirement", "LOG-3")]
    [Trait("Requirement", "LOG-4")]
    [Trait("Requirement", "LOG-5")]
    [Trait("Requirement", "LOG-6")]
    [Trait("Requirement", "LOG-10")]
    internal async Task Start_LogDirectorySet_WritesFormattedEntriesThere()
    {
        using ScreenNapApp app = ScreenNapApp.Start();
        await app.WaitForLogAsync($"Application started (v{TestAssets.Version})");

        // The date and the offset come from a clock and a time zone this test does not set;
        // LoggerTests checks their values
        string[] logFiles = Directory.GetFiles(app.LogDirectory, "ScreenNap_*.log");
        Assert.NotEmpty(logFiles);
        Assert.All(logFiles, file => Assert.Matches(LogFileName(), Path.GetFileName(file)));
        Assert.All(await app.LogLinesAsync(), line => Assert.Matches(LogLine(), line));
        foreach (string file in logFiles)
        {
            byte[] bytes = await ReadSharedAsync(file);
            Assert.False(bytes is [0xEF, 0xBB, 0xBF, ..], $"{Path.GetFileName(file)} starts with a byte order mark");
            string text = new System.Text.UTF8Encoding(false, true).GetString(bytes);
            Assert.EndsWith("\r\n", text, StringComparison.Ordinal);
            Assert.Equal(text.Split("\r\n").Length - 1, text.Split('\n').Length - 1);
        }
    }

    // Read while ScreenNap may still be writing the file
    private static async Task<byte[]> ReadSharedAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    [Fact]
    [Trait("Requirement", "LOG-7")]
    [Trait("Requirement", "LOG-3")]
    internal async Task Start_ExpiredLogsPresent_DeletesOnlyTheExpiredLogs()
    {
        string logDirectory = TestAssets.CreateScratchDirectory();
        try
        {
            // Last-write times far from any date the test runs on keep the outcome off the clock
            string expired = await WriteFileAsync(logDirectory, "ScreenNap_20200101.log", s_longAgo);
            string retained = await WriteFileAsync(logDirectory, "ScreenNap_20200102.log", s_farFuture);
            string foreign = await WriteFileAsync(logDirectory, "Other_20200101.log", s_longAgo);
            // A name the retention's file pattern matches, but not one of ScreenNap's own (LOG-3)
            string notOwn = await WriteFileAsync(logDirectory, "ScreenNap_backup.log", s_longAgo);

            using ScreenNapApp app = ScreenNapApp.Start(logDirectory: logDirectory);

            Assert.False(File.Exists(expired));
            Assert.True(File.Exists(retained));
            Assert.True(File.Exists(foreign));
            Assert.True(File.Exists(notOwn));
        }
        finally
        {
            TestAssets.DeleteScratchDirectory(logDirectory);
        }
    }

    [Fact]
    [Trait("Requirement", "LOG-8")]
    [Trait("Requirement", "ERR-11")]
    internal void Start_LogFileUnwritable_KeepsWorkingSilently()
    {
        string logDirectory = TestAssets.CreateScratchDirectory();
        try
        {
            // Denying file creation in the log directory makes every log write fail
            SetFileCreationDenied(logDirectory, true);
            try
            {
                using ScreenNapApp app = ScreenNapApp.Start(logDirectory: logDirectory);
                app.Select(ScreenNapApp.MonitorCommandBase);
                app.WaitForBlackoutCount(1);

                Assert.False(app.Process.HasExited);
                Assert.Empty(Directory.GetFiles(logDirectory));
                Assert.Empty(app.MessageBoxes());
            }
            finally
            {
                SetFileCreationDenied(logDirectory, false);
            }
        }
        finally
        {
            TestAssets.DeleteScratchDirectory(logDirectory);
        }
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2} \[(INFO|WARN|ERROR)\] .+$")]
    private static partial Regex LogLine();

    [GeneratedRegex(@"^ScreenNap_\d{8}\.log$")]
    private static partial Regex LogFileName();

    private static void SetFileCreationDenied(string directory, bool denied)
    {
        using WindowsIdentity user = WindowsIdentity.GetCurrent();
        var rule = new FileSystemAccessRule(user.User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
        var info = new DirectoryInfo(directory);
        DirectorySecurity security = info.GetAccessControl();
        if (denied)
            security.AddAccessRule(rule);
        else
            security.RemoveAccessRule(rule);
        info.SetAccessControl(security);
    }

    private static async Task<string> WriteFileAsync(string directory, string name, DateTime lastWrite, CancellationToken cancellationToken = default)
    {
        string path = Path.Combine(directory, name);
        await File.WriteAllTextAsync(path, "old entry", cancellationToken);
        File.SetLastWriteTime(path, lastWrite);
        return path;
    }
}
