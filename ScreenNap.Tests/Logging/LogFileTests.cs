using System.Text;
using ScreenNap.Logging;
using ScreenNap.Tests.TestDoubles;
using Xunit;

namespace ScreenNap.Tests.Logging;

// Each test works in directories of its own under the temporary directory
public sealed class LogFileTests : IDisposable
{
    private static readonly DateTimeOffset s_now = new(2026, 7, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly List<string> _directories = [];

    [Theory]
    [Trait("Requirement", "LOG-3")]
    [Trait("Requirement", "LOG-4")]
    [Trait("Requirement", "LOG-10")]
    [InlineData("en-US", 9, "ScreenNap_20260703.log", "2026-07-03 23:34:56.789 +09:00 [INFO] Started")]
    [InlineData("ja-JP", 9, "ScreenNap_20260703.log", "2026-07-03 23:34:56.789 +09:00 [INFO] Started")]
    [InlineData("en-US", 0, "ScreenNap_20260703.log", "2026-07-03 23:34:56.789 +00:00 [INFO] Started")]
    [InlineData("en-US", -5, "ScreenNap_20260703.log", "2026-07-03 23:34:56.789 -05:00 [INFO] Started")]
    internal async Task Write_AnyCultureAndOffset_AppendsTheLineToTheFileOfItsLocalDate(string culture, int offsetHours, string fileName, string expected)
    {
        using var scope = new CultureScope(culture);
        string directory = Scratch();
        LogFile file = LogFile.Open(directory, Scratch(), s_now)!;
        var timestamp = new DateTimeOffset(2026, 7, 3, 23, 34, 56, 789, TimeSpan.FromHours(offsetHours));

        file.Write(timestamp, LogLevel.Info, "Started");

        byte[] bytes = await File.ReadAllBytesAsync(Path.Combine(directory, fileName));
        Assert.Equal(Encoding.UTF8.GetBytes(expected + "\r\n"), bytes);
    }

    [Theory]
    [Trait("Requirement", "LOG-2")]
    [InlineData("logs")]
    [InlineData(@"C:logs")]
    internal async Task Open_RejectedSetting_WritesOneWarningNamingTheValueTheReasonAndTheDefaultDirectory(string configured)
    {
        string defaultDirectory = Scratch();

        Assert.NotNull(LogFile.Open(configured, defaultDirectory, s_now));

        Assert.Equal(
            [$"[WARN] SCREENNAP_LOG_DIR \"{configured}\" is not an absolute path; logging to {defaultDirectory}"],
            await LoggedEntriesAsync(defaultDirectory));
    }

    [Theory]
    [Trait("Requirement", "LOG-1")]
    [InlineData("", null)]
    [InlineData("AppData", null)]
    [InlineData(@"C:\Users\user\AppData\Local", @"C:\Users\user\AppData\Local\ScreenNap\Logs")]
    internal void DefaultDirectoryUnder_LocalApplicationData_IsUnderItOnlyWhenItIsAbsolute(string localApplicationData, string? expected)
    {
        Assert.Equal(expected, LogFile.DefaultDirectoryUnder(localApplicationData));
    }

    [Theory]
    [Trait("Requirement", "LOG-3")]
    [Trait("Requirement", "LOG-7")]
    [InlineData("", false)]
    [InlineData("ScreenNap_20260710.log", true)]
    [InlineData("screennap_20260710.LOG", true)]
    [InlineData("ScreenNap_2026071.log", false)]
    [InlineData("ScreenNap_202607100.log", false)]
    [InlineData("ScreenNap_2026O710.log", false)]
    [InlineData("ScreenNap_backup1.log", false)]
    [InlineData("ScreenNap_20260710.txt", false)]
    [InlineData("Other_20260710.log", false)]
    internal void IsOwnFileName_AnyName_IsTrueOnlyForScreenNapAndEightDigits(string fileName, bool expected)
    {
        Assert.Equal(expected, LogFile.IsOwnFileName(fileName));
    }

    [Theory]
    [Trait("Requirement", "LOG-11")]
    [InlineData(null)]
    [InlineData("")]
    internal async Task Open_SettingUnset_WritesOneInfoEntryNamingTheDefaultDirectory(string? configured)
    {
        string defaultDirectory = Scratch();

        Assert.NotNull(LogFile.Open(configured, defaultDirectory, s_now));

        Assert.Equal([$"[INFO] SCREENNAP_LOG_DIR is not set; logging to {defaultDirectory}"], await LoggedEntriesAsync(defaultDirectory));
    }

    [Fact]
    [Trait("Requirement", "LOG-1")]
    internal async Task Open_UsableSetting_LogsThereAndWritesNoNotice()
    {
        string configuredDirectory = Path.Combine(Scratch(), "created");
        string defaultDirectory = Scratch();

        LogFile file = LogFile.Open(configuredDirectory, defaultDirectory, s_now)!;
        file.Write(s_now, LogLevel.Info, "Started");

        Assert.Equal(["[INFO] Started"], await LoggedEntriesAsync(configuredDirectory));
        Assert.Empty(Directory.GetFiles(defaultDirectory));
    }

    [Fact]
    [Trait("Requirement", "LOG-9")]
    internal async Task Open_NoDirectoryCanBeCreated_ReturnsNull()
    {
        string blocker = Path.Combine(Scratch(), "file");
        await File.WriteAllTextAsync(blocker, string.Empty);

        Assert.Null(LogFile.Open(Path.Combine(blocker, "configured"), Path.Combine(blocker, "default"), s_now));
    }

    [Fact]
    [Trait("Requirement", "LOG-7")]
    internal async Task Open_LogsAroundTheCutoff_DeletesOnlyLogsOlderThanSevenDays()
    {
        string directory = Scratch();
        DateTimeOffset cutoff = s_now.AddDays(-7);
        string before = await LogWrittenAtAsync(directory, "ScreenNap_20260702.log", cutoff.AddTicks(-1));
        string atCutoff = await LogWrittenAtAsync(directory, "ScreenNap_20260703.log", cutoff);
        string after = await LogWrittenAtAsync(directory, "ScreenNap_20260704.log", cutoff.AddTicks(1));
        string otherFile = await LogWrittenAtAsync(directory, "Other_20260101.log", cutoff.AddDays(-30));
        string notOwn = await LogWrittenAtAsync(directory, "ScreenNap_backup.log", cutoff.AddDays(-30));

        Assert.NotNull(LogFile.Open(directory, Scratch(), s_now));

        Assert.False(File.Exists(before));
        Assert.True(File.Exists(atCutoff));
        Assert.True(File.Exists(after));
        Assert.True(File.Exists(otherFile));
        Assert.True(File.Exists(notOwn));
    }

    [Fact]
    [Trait("Requirement", "LOG-7")]
    internal async Task Write_FirstEntryOfANewDate_DeletesTheLogsThatExpiredSinceStartup()
    {
        string directory = Scratch();
        LogFile file = LogFile.Open(directory, Scratch(), s_now)!;
        DateTimeOffset nextDay = s_now.AddDays(1);
        string expiredSinceStartup = await LogWrittenAtAsync(directory, "ScreenNap_20260703.log", nextDay.AddDays(-7).AddTicks(-1));

        file.Write(s_now, LogLevel.Info, "Same day");
        Assert.True(File.Exists(expiredSinceStartup));

        file.Write(nextDay, LogLevel.Info, "Next day");

        Assert.False(File.Exists(expiredSinceStartup));
        Assert.Equal(["[INFO] Next day"], await LoggedEntriesAsync(directory, "ScreenNap_20260711.log"));
    }

    [Fact]
    [Trait("Requirement", "LOG-12")]
    internal async Task Write_EntryWouldPassTheDayLimit_WritesOneLimitEntryThenNothingUntilTheNextDay()
    {
        string directory = Scratch();
        string today = Path.Combine(directory, "ScreenNap_20260710.log");
        using (var stream = new FileStream(today, FileMode.CreateNew))
            stream.SetLength(LogFile.MaximumFileBytes - 10);
        LogFile file = LogFile.Open(directory, Scratch(), s_now)!;

        file.Write(s_now, LogLevel.Error, "Past the limit");
        file.Write(s_now, LogLevel.Error, "Dropped");
        file.Write(s_now.AddDays(1), LogLevel.Info, "Next day");

        Assert.Equal(
            [$"[WARN] This day's log has reached its size limit of {LogFile.MaximumFileBytes} bytes; logging resumes in the next day's file"],
            await EntriesAfterAsync(today, LogFile.MaximumFileBytes - 10));
        Assert.Equal(["[INFO] Next day"], await LoggedEntriesAsync(directory, "ScreenNap_20260711.log"));
    }

    [Fact]
    [Trait("Requirement", "LOG-12")]
    internal async Task Write_EntryReachesTheDayLimitExactly_WritesIt()
    {
        string directory = Scratch();
        string today = Path.Combine(directory, "ScreenNap_20260710.log");
        string line = "2026-07-10 12:00:00.000 +00:00 [INFO] Fits\r\n";
        using (var stream = new FileStream(today, FileMode.CreateNew))
            stream.SetLength(LogFile.MaximumFileBytes - Encoding.UTF8.GetByteCount(line));
        LogFile file = LogFile.Open(directory, Scratch(), s_now)!;

        file.Write(s_now, LogLevel.Info, "Fits");

        Assert.Equal(LogFile.MaximumFileBytes, new FileInfo(today).Length);
        Assert.Equal(["[INFO] Fits"], await EntriesAfterAsync(today, LogFile.MaximumFileBytes - Encoding.UTF8.GetByteCount(line)));
    }

    [Fact]
    [Trait("Requirement", "LOG-12")]
    [Trait("Requirement", "L10N-5")]
    internal async Task Open_SizeOfTodaysFileCannotBeRead_CountsItFromZeroAndWarns()
    {
        string directory = Scratch();
        string today = Path.Combine(directory, "ScreenNap_20260710.log");
        await File.WriteAllTextAsync(today, "earlier entry\r\n");
        long earlier = new FileInfo(today).Length;
        LogFile file = LogFile.Open(directory, Scratch(), s_now, _ => throw new IOException("ディスクを読み取れません。", unchecked((int)0x80070015)))!;

        file.Write(s_now, LogLevel.Info, "Written");

        Assert.Equal(
            [
                "[WARN] The size of ScreenNap_20260710.log cannot be read: IOException (HRESULT 0x80070015); this day's log counts from 0 bytes toward its size limit",
                "[INFO] Written",
            ],
            await EntriesAfterAsync(today, earlier));
    }

    // A file already at the limit keeps taking entries, because its size is counted from zero
    [Fact]
    [Trait("Requirement", "LOG-12")]
    internal async Task Write_SizeOfAFullFileUnread_KeepsWritingCountedFromZero()
    {
        string directory = Scratch();
        string today = Path.Combine(directory, "ScreenNap_20260710.log");
        using (var stream = new FileStream(today, FileMode.CreateNew))
            stream.SetLength(LogFile.MaximumFileBytes);
        LogFile file = LogFile.Open(directory, Scratch(), s_now, _ => throw new UnauthorizedAccessException())!;

        file.Write(s_now, LogLevel.Info, "Written");

        Assert.Equal(
            [
                "[WARN] The size of ScreenNap_20260710.log cannot be read: UnauthorizedAccessException (HRESULT 0x80070005); this day's log counts from 0 bytes toward its size limit",
                "[INFO] Written",
            ],
            await EntriesAfterAsync(today, LogFile.MaximumFileBytes));
        Assert.True(new FileInfo(today).Length < 2 * LogFile.MaximumFileBytes);
    }

    [Fact]
    [Trait("Requirement", "LOG-7")]
    [Trait("Requirement", "L10N-5")]
    internal async Task Open_ExpiredLogCannotBeDeleted_WarnsAndDeletesTheOthers()
    {
        string directory = Scratch();
        string locked = await LogWrittenAtAsync(directory, "ScreenNap_20260601.log", s_now.AddDays(-30));
        string deletable = await LogWrittenAtAsync(directory, "ScreenNap_20260602.log", s_now.AddDays(-30));

        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.NotNull(LogFile.Open(directory, Scratch(), s_now));

        Assert.True(File.Exists(locked));
        Assert.False(File.Exists(deletable));
        // Named by type and code, never by the message Windows words in its display language (L10N-5)
        Assert.Contains(await LoggedEntriesAsync(directory, "ScreenNap_20260710.log"), entry => entry == "[WARN] Failed to delete expired log ScreenNap_20260601.log: IOException (HRESULT 0x80070020)");
    }

    // Another ScreenNap holds the file while this one writes (specification LOG-13)
    [Fact]
    [Trait("Requirement", "LOG-13")]
    [Trait("Requirement", "LOG-8")]
    internal async Task Write_FileHeldByAnotherProcess_LosesTheEntrySilentlyAndWritesTheNext()
    {
        string directory = Scratch();
        LogFile file = LogFile.Open(directory, Scratch(), s_now)!;
        string today = Path.Combine(directory, "ScreenNap_20260710.log");
        await File.WriteAllTextAsync(today, string.Empty);

        using (new FileStream(today, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            file.Write(s_now, LogLevel.Info, "Collided");
        file.Write(s_now, LogLevel.Info, "Written");

        Assert.Equal(["[INFO] Written"], await LoggedEntriesAsync(directory));
    }

    public void Dispose()
    {
        foreach (string directory in _directories)
            Directory.Delete(directory, true);
    }

    private string Scratch()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"ScreenNapTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        _directories.Add(directory);
        return directory;
    }

    private static async Task<string> LogWrittenAtAsync(string directory, string name, DateTimeOffset lastWrite, CancellationToken cancellationToken = default)
    {
        string path = Path.Combine(directory, name);
        await File.WriteAllTextAsync(path, string.Empty, cancellationToken);
        File.SetLastWriteTimeUtc(path, lastWrite.UtcDateTime);
        return path;
    }

    // The entries appended after the first bytes of the file, without their timestamps
    private static async Task<List<string>> EntriesAfterAsync(string path, long offset, CancellationToken cancellationToken = default)
    {
        byte[] bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        return [.. Encoding.UTF8.GetString(bytes, (int)offset, bytes.Length - (int)offset)
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line[line.IndexOf('[', StringComparison.Ordinal)..])];
    }

    // Each entry without its timestamp, which comes from the clock
    private static async Task<List<string>> LoggedEntriesAsync(string directory, string pattern = "ScreenNap_*.log", CancellationToken cancellationToken = default)
    {
        var entries = new List<string>();
        foreach (string file in Directory.GetFiles(directory, pattern))
        {
            foreach (string line in await File.ReadAllLinesAsync(file, cancellationToken))
            {
                if (line.Length > 0)
                    entries.Add(line[line.IndexOf('[', StringComparison.Ordinal)..]);
            }
        }
        return entries;
    }
}
