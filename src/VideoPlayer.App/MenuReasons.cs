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
    private const string FilesAndListsOnly = "파일·목록 재생에서만";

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
                ShellMenuHooks.Tip(item, reason);
                System.Windows.Automation.AutomationProperties.SetItemStatus(item, reason ?? "");
            }
        }
    }

    internal string DisabledReason(string tag)
    {
        var none = _session.Current is null;
        // The sound and the chapters of an address are known only after it has loaded.
        var loading = _session.IsUrlSource && _engine.Duration <= 0 && _session.AudioTracks.Count == 0;
        return tag switch
        {
            "stop" => OpenVideoFirst,
            "saveAs" => none ? OpenVideoFirst : _session.IsYouTube ? "유튜브 다운로드 사용" : "주소로 연 영상만",
            "youtubeDownload" or "youtubeListSave" => "유튜브 영상을 열면 사용",
            "youtubeSection" => !_session.IsYouTube ? "유튜브 영상을 열면 사용"
                : _session.LoopMenuEnabled ? "끝이 시작보다 1초 이상 뒤여야 함" : "시작·끝을 먼저 표시",
            "prev" => none ? OpenVideoFirst : NoNeighbours ?? "첫 번째 영상",
            "next" => none ? OpenVideoFirst : NoNeighbours ?? "마지막 영상",
            "autoNext" => FilesAndListsOnly,
            "subtitles" => none ? OpenVideoFirst : "유튜브는 자막 불가",
            "captions" => "유튜브는 자막 불가",
            "sidebar" => "전체화면에서는 불가",
            "loopRange" => "시작·끝을 먼저 표시",
            "clearRange" => "지울 구간 없음",
            "audio" => none ? OpenVideoFirst : loading ? "불러온 뒤 사용" : AudioTrackMenu.DisabledReason(_session.AudioTracks.Count) ?? "불러온 뒤 사용",
            "chapters" => none ? OpenVideoFirst : loading ? "불러온 뒤 사용" : "챕터 없음",
            "clip" => none ? OpenVideoFirst : _session.IsYouTube ? "유튜브는 구간 다운로드 사용" : FileVideoOnly,
            "capture" => none ? OpenVideoFirst : _session.IsYouTube ? "불러온 뒤 사용" : "파일·유튜브 영상에서만",
            "summary" => none ? OpenVideoFirst : "파일·유튜브 영상에서만",
            _ => none ? OpenVideoFirst : "불러온 뒤 사용"
        };
    }

    /// <summary>Why a video from the net has neither a title before nor one after it: null when it stands in the YouTube list.</summary>
    private string? NoNeighbours
        => !_session.IsUrlSource || _session.InYouTubeList ? null : _session.IsYouTube ? "유튜브 목록에 없는 영상" : FilesAndListsOnly;

    // A shortcut follows the same rule as its menu row; the key has no row to read the reason from, so a banner says it.
    private void ShowUnavailable(string name, string tag)
    {
        _session.Shell.ClipBanner.Show(ClipBannerKind.Info, $"{name}: {DisabledReason(tag)}");
        RefreshShell();
    }
}
