namespace ScreenNap.Logging;

// An entry the log directory choice writes into the log it chose (specification LOG-2, LOG-11)
internal sealed record LogNotice(LogLevel Level, string Message);
