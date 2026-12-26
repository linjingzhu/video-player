using System.Runtime.CompilerServices;
using System.Windows.Controls;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.App;

// A greyed-out menu item says what turns it on: the reason takes the shortcut column and the tooltip.
// When the item is enabled again its own shortcut text comes back.
public partial class MainWindow
{
    private const string OpenVideoFirst = "영상을 먼저 여세요";
    private const string FileVideoOnly = "파일 영상에서만";

    private static readonly (string Tag, string Gesture)[] ReasonItems =
    [
        ("playPause", "Space"), ("stop", ""), ("skipBack", "←"), ("skipForward", "→"), ("repeat", "L"), ("rotate", "R"), ("chapters", ""), ("saveAs", ""), ("youtubeDownload", ""), ("youtubeSection", ""), ("youtubeListSave", ""),
        ("prev", ""), ("next", ""), ("autoNext", ""),
        ("audio", ""), ("subtitles", ""), ("captions", "V"), ("sidebar", "P"),
        ("rangeStart", "I"), ("rangeEnd", "O"), ("loopRange", "L"), ("clearRange", "Delete"), ("clip", ""), ("capture", "Ctrl+Shift+C"), ("summary", "")
    ];

    [ModuleInitializer]
    internal static void RegisterMenuReasons()
        => ShellMenuHooks.Register(window => window.ApplyMenuReasons());

    private void ApplyMenuReasons()
    {
        foreach (var menu in ChromeMenus)
        {
            foreach (var (tag, gesture) in ReasonItems)
            {
                if (FindMenuByTag(menu, tag) is not { } item)
                {
                    continue;
                }

                // The range items are enabled by their own hooks, which may run after this one.
                var enabled = tag switch
                {
                    "loopRange" => _session.LoopMenuEnabled,
                    "clearRange" => _session.HasRange,
                    "chapters" => _session.Chapters.Count > 0,
                    "audio" => _session.CanChooseAudioTrack,
                    _ => item.IsEnabled
                };
                var reason = enabled ? null : DisabledReason(tag);
                item.InputGestureText = reason ?? gesture;
                item.ToolTip = reason;
                System.Windows.Automation.AutomationProperties.SetItemStatus(item, reason ?? "");
            }
        }
    }

    internal string DisabledReason(string tag)
    {
        var none = _session.Current is null;
        return tag switch
        {
            "stop" => OpenVideoFirst,
            "saveAs" => none ? OpenVideoFirst : _session.IsYouTube ? "유튜브는 저장 불가" : "주소로 연 영상만",
            "youtubeDownload" or "youtubeListSave" => "유튜브 영상을 열면 사용",
            "youtubeSection" => _session.IsYouTube ? "시작·끝을 먼저 표시" : "유튜브 영상을 열면 사용",
            "prev" => none ? OpenVideoFirst : "첫 번째 영상",
            "next" => none ? OpenVideoFirst : "마지막 영상",
            "autoNext" => "파일·목록 재생에서만",
            "subtitles" => none ? OpenVideoFirst : FileVideoOnly,
            "captions" => "유튜브는 자막 불가",
            "sidebar" => "전체화면에서는 불가",
            "loopRange" => "시작·끝을 먼저 표시",
            "clearRange" => "지울 구간 없음",
            "audio" => none ? OpenVideoFirst : AudioTrackMenu.DisabledReason(_session.AudioTracks.Count) ?? "불러온 뒤 사용",
            "chapters" => none ? OpenVideoFirst : "챕터 없음",
            "clip" => none ? OpenVideoFirst : FileVideoOnly,
            "capture" => none ? OpenVideoFirst : _session.IsYouTube ? "불러온 뒤 사용" : "파일·유튜브 영상에서만",
            "summary" => none ? OpenVideoFirst : "파일·유튜브 영상에서만",
            _ => none ? OpenVideoFirst : "불러온 뒤 사용"
        };
    }

    // A shortcut follows the same rule as its menu row; the key has no row to read the reason from, so a banner says it.
    private void ShowUnavailable(string name, string tag)
    {
        _session.Shell.ClipBanner.Show(ClipBannerKind.Info, $"{name}: {DisabledReason(tag)}");
        RefreshShell();
    }
}
