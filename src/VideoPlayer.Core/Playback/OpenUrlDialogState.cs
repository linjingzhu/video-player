using VideoPlayer.Core.Shell;

namespace VideoPlayer.Core.Playback;

/// <summary>
/// File &gt; 주소로 열기 dialog state. 열기 stays disabled until the field is a parseable http(s) URL.
/// </summary>
public sealed class OpenUrlDialogState
{
    public string Text { get; private set; } = "";
    public bool CanOpen { get; private set; }
    public string Title { get; } = UiCopy.OpenUrl;
    public string Placeholder { get; } = UiCopy.OpenUrlPlaceholder;
    public string Example { get; } = UiCopy.OpenUrlExample;
    public string OpenLabel { get; } = UiCopy.OpenUrlAction;
    public string CancelLabel { get; } = UiCopy.NextEpisodeCancel;
    public bool HasCookieAuthUi { get; } = false;
    public bool HasDrmUi { get; } = false;
    public bool HasPaidUnlockUi { get; } = false;
    public bool HasHeaderUi { get; } = false;

    /// <summary>The line under the field: an example, or why the address typed so far cannot be opened.</summary>
    public string Hint
        => CanOpen || Text.Trim().Length == 0 ? Example
            : OpenUrlRules.Validate(OpenUrlRules.Completed(Text)).Error == UiCopy.OpenUrlNoLogin ? UiCopy.OpenUrlNoLogin
            : UiCopy.OpenUrlNotHttp;

    public void SetText(string? value)
    {
        Text = value ?? "";
        CanOpen = OpenUrlRules.IsAcceptedHttpUrl(OpenUrlRules.Completed(Text));
    }
}
