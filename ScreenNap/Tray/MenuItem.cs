namespace ScreenNap.Tray;

// One entry of the context menu: a separator, or an item with its command and text
internal sealed record MenuItem
{
    private MenuItem(bool isSeparator, int commandId, string? text, bool isChecked, bool disabled)
    {
        IsSeparator = isSeparator;
        CommandId = commandId;
        Text = text;
        Checked = isChecked;
        Disabled = disabled;
    }

    internal bool IsSeparator { get; }
    internal int CommandId { get; }
    // Null only for a separator
    internal string? Text { get; }
    internal bool Checked { get; }
    internal bool Disabled { get; }

    internal static MenuItem Separator { get; } = new(true, MenuCommandIds.None, null, false, false);

    internal static MenuItem Command(int commandId, string text, bool isChecked = false, bool disabled = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(false, commandId, text, isChecked, disabled);
    }
}
