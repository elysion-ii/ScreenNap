using ScreenNap.Logging;
using Xunit;

namespace ScreenNap.Tests.Logging;

public sealed class LogDirectoryChoiceTests
{
    private const string Default = @"D:\default";
    private const string NotSet = $"SCREENNAP_LOG_DIR is not set; logging to {Default}";

    // Rows: unset, then usable settings, then rejected settings, then directories that cannot be created
    [Theory]
    [Trait("Requirement", "LOG-1")]
    [Trait("Requirement", "LOG-2")]
    [Trait("Requirement", "LOG-9")]
    [Trait("Requirement", "LOG-11")]
    [InlineData(null, true, true, Default, LogLevel.Info, NotSet)]
    [InlineData("", true, true, Default, LogLevel.Info, NotSet)]
    [InlineData(@"C:\logs", true, true, @"C:\logs", null, null)]
    [InlineData(@"\\server\share\logs", true, true, @"\\server\share\logs", null, null)]
    [InlineData(" ", true, true, Default, LogLevel.Warn, $@"SCREENNAP_LOG_DIR "" "" is not an absolute path; logging to {Default}")]
    [InlineData("logs", true, true, Default, LogLevel.Warn, $@"SCREENNAP_LOG_DIR ""logs"" is not an absolute path; logging to {Default}")]
    [InlineData(@"logs\screen", true, true, Default, LogLevel.Warn, $@"SCREENNAP_LOG_DIR ""logs\screen"" is not an absolute path; logging to {Default}")]
    [InlineData(@"C:logs", true, true, Default, LogLevel.Warn, $@"SCREENNAP_LOG_DIR ""C:logs"" is not an absolute path; logging to {Default}")]
    [InlineData(@"\logs", true, true, Default, LogLevel.Warn, $@"SCREENNAP_LOG_DIR ""\logs"" is not an absolute path; logging to {Default}")]
    [InlineData(@"C:\logs", false, true, Default, LogLevel.Warn, $@"SCREENNAP_LOG_DIR ""C:\logs"" names a directory that cannot be created; logging to {Default}")]
    [InlineData(null, true, false, null, null, null)]
    [InlineData("logs", true, false, null, null, null)]
    [InlineData(@"C:\logs", false, false, null, null, null)]
    internal void Choose_AnySettingAndDirectories_ChoosesTheDirectoryAndItsNotice(
        string? configured,
        bool configuredCreatable,
        bool defaultCreatable,
        string? expectedDirectory,
        LogLevel? expectedLevel,
        string? expectedNotice)
    {
        bool TryCreate(string directory) => directory == Default ? defaultCreatable : configuredCreatable;

        LogDirectoryChoice choice = LogDirectoryChoice.Choose(configured, Default, TryCreate);

        LogNotice? notice = expectedLevel is { } level ? new LogNotice(level, expectedNotice!) : null;
        Assert.Equal(new LogDirectoryChoice(expectedDirectory, notice), choice);
    }

    // Windows reports no local application data folder, so there is no default directory (LOG-1)
    [Theory]
    [Trait("Requirement", "LOG-1")]
    [Trait("Requirement", "LOG-9")]
    [InlineData(null, null)]
    [InlineData(@"C:\logs", @"C:\logs")]
    internal void Choose_NoDefaultDirectory_UsesOnlyTheSetting(string? configured, string? expectedDirectory)
    {
        var tried = new List<string>();

        LogDirectoryChoice choice = LogDirectoryChoice.Choose(configured, null, directory => { tried.Add(directory); return true; });

        Assert.Equal(expectedDirectory, choice.Directory);
        Assert.Equal(expectedDirectory is null ? [] : [expectedDirectory], tried);
    }
}
