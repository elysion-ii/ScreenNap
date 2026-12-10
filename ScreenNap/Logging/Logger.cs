using System.Globalization;

namespace ScreenNap.Logging;

// Where every part of ScreenNap logs: the entries go to the sink of the current flow of
// execution, which Program sets to the log file; a unit test sets its own capture, and the
// flow keeps the entries of tests running in parallel apart
internal static class Logger
{
    private static readonly AsyncLocal<ILogSink?> s_sink = new();

    // Null logs nothing (specification LOG-9)
    internal static void Use(ILogSink? sink) => s_sink.Value = sink;

    internal static void Info(string message) => Write(LogLevel.Info, message);

    internal static void Info(ref InvariantLogMessage message) => Write(LogLevel.Info, message.ToStringAndClear());

    internal static void Warn(string message) => Write(LogLevel.Warn, message);

    internal static void Warn(ref InvariantLogMessage message) => Write(LogLevel.Warn, message.ToStringAndClear());

    internal static void Error(string message) => Write(LogLevel.Error, message);

    internal static void Error(ref InvariantLogMessage message) => Write(LogLevel.Error, message.ToStringAndClear());

    internal static void Warn(string message, int win32Error) => Write(LogLevel.Warn, WithWin32Error(message, win32Error));

    internal static void Warn(ref InvariantLogMessage message, int win32Error) => Write(LogLevel.Warn, WithWin32Error(message.ToStringAndClear(), win32Error));

    internal static void Error(string message, int win32Error) => Write(LogLevel.Error, WithWin32Error(message, win32Error));

    internal static void Error(ref InvariantLogMessage message, int win32Error) => Write(LogLevel.Error, WithWin32Error(message.ToStringAndClear(), win32Error));

    // An exception named by its type and code, never by its message, which Windows words in
    // the display language (specification L10N-5)
    internal static string Describe(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return string.Create(CultureInfo.InvariantCulture, $"{exception.GetType().Name} (HRESULT 0x{exception.HResult:X8})");
    }

    private static string WithWin32Error(string message, int win32Error)
        => string.Create(CultureInfo.InvariantCulture, $"{message} (Win32 error: {win32Error})");

    private static void Write(LogLevel level, string message) => s_sink.Value?.Write(DateTimeOffset.Now, level, message);
}
