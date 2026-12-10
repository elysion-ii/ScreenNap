using System.Globalization;
using System.Text;

namespace ScreenNap.Logging;

// The daily log files in the chosen log directory: how a line is formatted and appended, how
// large one day's file grows, and which old files are deleted (specification LOG-1 to LOG-13)
internal sealed class LogFile : ILogSink
{
    private const int RetentionDays = 7;
    // One day's file stops growing at this size (specification LOG-12)
    internal const long MaximumFileBytes = 10 * 1024 * 1024;
    private const string FilePrefix = "ScreenNap_";
    private const string FileExtension = ".log";
    private const string FileDateFormat = "yyyyMMdd";
    private const string LineEnd = "\r\n";
    private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly object _lock = new();
    private readonly string _directory;
    private readonly Func<string, long> _existingLength;
    // The local date of the file being written, its size, and whether it reached its limit
    private DateOnly _date;
    private long _length;
    private bool _limitReached;

    private LogFile(string directory, Func<string, long> existingLength)
    {
        _directory = directory;
        _existingLength = existingLength;
    }

    internal static string? DefaultDirectory
        => DefaultDirectoryUnder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    // Null when Windows reports no local application data folder: a relative path would
    // depend on where ScreenNap was started from (specification LOG-1)
    internal static string? DefaultDirectoryUnder(string localApplicationData)
        => Path.IsPathFullyQualified(localApplicationData) ? Path.Combine(localApplicationData, "ScreenNap", "Logs") : null;

    // Chooses the directory, deletes the expired logs there, and writes the notice about the
    // choice; null when no directory can be used, so nothing is logged (LOG-9)
    internal static LogFile? Open(string? configuredDirectory, string? defaultDirectory, DateTimeOffset now)
        => Open(configuredDirectory, defaultDirectory, now, ExistingLength);

    // existingLength reads the size of a day's file already there and throws when it cannot,
    // so a unit test can make that size unreadable (LOG-12)
    internal static LogFile? Open(string? configuredDirectory, string? defaultDirectory, DateTimeOffset now, Func<string, long> existingLength)
    {
        LogDirectoryChoice choice = LogDirectoryChoice.Choose(configuredDirectory, defaultDirectory, TryCreateDirectory);
        if (choice.Directory is not { } directory)
            return null;

        var file = new LogFile(directory, existingLength);
        lock (file._lock)
            file.BeginDay(now);
        if (choice.Notice is { } notice)
            file.Write(now, notice.Level, notice.Message);
        return file;
    }

    // ScreenNap's own log files are exactly ScreenNap_, eight digits, and .log (LOG-3)
    internal static bool IsOwnFileName(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        if (fileName.Length != FilePrefix.Length + FileDateFormat.Length + FileExtension.Length
            || !fileName.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase)
            || !fileName.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (char character in fileName.AsSpan(FilePrefix.Length, FileDateFormat.Length))
        {
            if (!char.IsAsciiDigit(character))
                return false;
        }
        return true;
    }

    internal static string LevelName(LogLevel level) => level switch
    {
        LogLevel.Info => "INFO",
        LogLevel.Warn => "WARN",
        LogLevel.Error => "ERROR",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Not a log level"),
    };

    public void Write(DateTimeOffset timestamp, LogLevel level, string message)
    {
        lock (_lock)
        {
            // The first entry of a new local date starts that date's file (LOG-3, LOG-7)
            if (DateOnly.FromDateTime(timestamp.DateTime) != _date)
                BeginDay(timestamp);
            Append(timestamp, level, message);
        }
    }

    private void BeginDay(DateTimeOffset now)
    {
        _date = DateOnly.FromDateTime(now.DateTime);
        _limitReached = false;
        string? unreadable = null;
        try
        {
            _length = _existingLength(CurrentPath());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Counted from zero, the day's file stays below twice its limit (LOG-12)
            _length = 0;
            unreadable = Logger.Describe(ex);
        }

        if (unreadable is not null)
            Append(now, LogLevel.Warn, $"The size of {Path.GetFileName(CurrentPath())} cannot be read: {unreadable}; this day's log counts from 0 bytes toward its size limit");
        DeleteExpiredLogs(now);
    }

    private void Append(DateTimeOffset timestamp, LogLevel level, string message)
    {
        if (_limitReached)
            return;

        string line = Line(timestamp, level, message);
        if (_length + s_utf8.GetByteCount(line) > MaximumFileBytes)
        {
            _limitReached = true;
            line = Line(timestamp, LogLevel.Warn, string.Create(CultureInfo.InvariantCulture, $"This day's log has reached its size limit of {MaximumFileBytes} bytes; logging resumes in the next day's file"));
        }

        try
        {
            File.AppendAllText(CurrentPath(), line, s_utf8);
            _length += s_utf8.GetByteCount(line);
        }
        catch
        {
            // Logging must never crash the application (docs/rules/ScreenNap.md, Logging Override)
        }
    }

    private static string Line(DateTimeOffset timestamp, LogLevel level, string message)
        => $"{timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture)} [{LevelName(level)}] {message}{LineEnd}";

    private string CurrentPath()
        => Path.Combine(_directory, $"{FilePrefix}{_date.ToString(FileDateFormat, CultureInfo.InvariantCulture)}{FileExtension}");

    // Zero when the file does not exist yet; any other failure to read its size propagates
    private static long ExistingLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return 0;
        }
    }

    private static bool TryCreateDirectory(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    // Best effort: a file that cannot be deleted is logged and the others are still deleted (LOG-7)
    private void DeleteExpiredLogs(DateTimeOffset now)
    {
        DateTimeOffset cutoff = now.AddDays(-RetentionDays);
        var expired = new List<string>();
        try
        {
            foreach (string path in Directory.GetFiles(_directory, $"{FilePrefix}*{FileExtension}"))
            {
                if (IsOwnFileName(Path.GetFileName(path)) && new DateTimeOffset(File.GetLastWriteTimeUtc(path)) < cutoff)
                    expired.Add(path);
            }
        }
        catch (Exception ex)
        {
            Append(now, LogLevel.Warn, $"Log retention scan failed: {Logger.Describe(ex)}");
            return;
        }

        foreach (string path in expired)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                Append(now, LogLevel.Warn, $"Failed to delete expired log {Path.GetFileName(path)}: {Logger.Describe(ex)}");
            }
        }
    }
}
