namespace ScreenNap.Logging;

// Which directory log files go to and the notice about that choice (specification LOG-1,
// LOG-2, LOG-9, LOG-11); Directory is null when no directory can be used
internal readonly record struct LogDirectoryChoice(string? Directory, LogNotice? Notice)
{
    internal const string DirectoryVariable = "SCREENNAP_LOG_DIR";

    // A null default directory is one Windows could not place, which cannot be created (LOG-1)
    internal static LogDirectoryChoice Choose(string? configuredDirectory, string? defaultDirectory, Func<string, bool> tryCreate)
    {
        ArgumentNullException.ThrowIfNull(tryCreate);
        if (string.IsNullOrEmpty(configuredDirectory))
            return UseDefault(defaultDirectory, tryCreate, LogLevel.Info, $"{DirectoryVariable} is not set");

        if (!Path.IsPathFullyQualified(configuredDirectory))
            return UseDefault(defaultDirectory, tryCreate, LogLevel.Warn, $"{DirectoryVariable} \"{configuredDirectory}\" is not an absolute path");

        if (!tryCreate(configuredDirectory))
            return UseDefault(defaultDirectory, tryCreate, LogLevel.Warn, $"{DirectoryVariable} \"{configuredDirectory}\" names a directory that cannot be created");

        return new LogDirectoryChoice(configuredDirectory, null);
    }

    private static LogDirectoryChoice UseDefault(string? defaultDirectory, Func<string, bool> tryCreate, LogLevel level, string reason)
        => defaultDirectory is not null && tryCreate(defaultDirectory)
            ? new LogDirectoryChoice(defaultDirectory, new LogNotice(level, $"{reason}; logging to {defaultDirectory}"))
            : default;
}
