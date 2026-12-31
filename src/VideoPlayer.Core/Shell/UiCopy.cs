using VideoPlayer.Core.Library;

namespace VideoPlayer.Core.Shell;

/// <summary>Shared Korean player labels and the 보기 command list.</summary>
public static class UiCopy
{
    public const string AppTitle = "이어서";
    public const string FileMenu = "파일";
    public const string ViewMenu = "보기";
    public const string QuickMenu = "퀵메뉴";
    public const string MenuSeparator = "|";
    public const string Stop = "정지";
    public const string Clear = "지우기";
    public const string Rewind = "되감기";
    public const string FastForward = "빨리감기";
    public const string Minimize = "최소화";
    public const string Maximize = "최대화";
    public const string CloseWindow = "닫기";
    public const string Loading = "불러오는 중";

    public const string SidebarTitle = "최근 / 시리즈";
    public const string YouTubeListLoading = "재생목록을 불러오는 중입니다.";
    public const string YouTubeListSaved = "유튜브 목록에 추가했습니다.";
    public const string FolderMissing = "폴더를 찾을 수 없습니다.";
    public const string SidebarHiddenInFullscreen = "전체화면에서는 재생목록을 쓸 수 없습니다.";
    public const string ClearPlaylist = "재생목록 비우기";
    public const string ContinueWatching = "이어보기";
    public const string ResumedAt = "이어서 재생 · {0}부터";
    public const string RecentSeries = "최근 시리즈";
    public const string SkipBack = "-10초";
    public const string SkipForward = "+10초";
    public const string JumpSeconds = "이동 간격(초)";
    public const string JumpSecondsSameValue = "앞뒤로 이동";
    public const string JumpSecondsHint = "1–60초";
    public const string JumpSecondsFooter = "기본 10초 · 모든 영상에 적용";
    public const string JumpSecondsCancel = "취소";
    public const string JumpSecondsConfirm = "확인";
    public const string JumpSecondsMinus = "−";
    public const string JumpSecondsPlus = "+";
    /// <summary>Behind the title that the start page offers to go on with.</summary>
    public const string ContinueFrom = "{0}부터";
    public const string NextEpisode = "다음 화";
    /// <summary>What comes next in the YouTube list is a video, not an episode.</summary>
    public const string NextVideo = "다음 영상";
    /// <summary>The button that counts down. The seconds come first: "다음 화 (4)" read as the fourth episode.</summary>
    public const string NextIn = "{0}초 뒤 {1}";
    // What a screen reader says for that button; the number on it is for the eyes.
    public const string NextEpisodeSoon = "5초 뒤 다음 화를 재생합니다. 취소는 Esc";
    public const string NextVideoSoon = "5초 뒤 다음 영상을 재생합니다. 취소는 Esc";
    public const string NextEpisodeCancel = "취소";
    public const string PreviousEpisodeIcon = "⏮";
    public const string NextEpisodeIcon = "⏭";
    public const string Captions = "자막 표시";
    public const string CaptionsKey = "V";
    public const string SpeedDefault = "1.0x";

    public const string OpenFolder = "폴더 열기";
    public const string OpenFile = "파일 열기";
    public const string OpenUrl = "주소로 열기";
    public const string OpenUrlPlaceholder = "파일 주소 또는 유튜브 링크";
    public const string OpenUrlExample = "예: https://youtu.be/… 또는 .mp4 주소";
    public const string OpenUrlHttpOnlyReason = "http(s)만 열 수 있습니다.";
    public const string OpenUrlEmpty = "주소를 입력하세요.";
    public const string OpenUrlNoFileScheme = "file: 주소는 열 수 없습니다. http(s)만 지원합니다.";
    public const string OpenUrlNoRtmp = "rtmp는 열 수 없습니다. http(s)만 지원합니다.";
    public const string OpenUrlNoCookiesOrHeaders = "쿠키·헤더는 지원하지 않습니다. 주소만 입력하세요.";
    public const string OpenUrlNoLogin = "아이디와 비밀번호가 든 주소는 열 수 없습니다.";
    public const string OpenUrlAction = "열기";
    public const string SaveAs = "다른 이름으로 저장";
    public const string SaveFailed = "저장 실패";
    public const string SaveAsNeedsSecrets = "로그인이 필요하거나 보호된 영상이라 저장할 수 없습니다.";
    public const string SaveAsCannotWrite = "파일을 쓸 수 없습니다. 남은 공간과 폴더 권한을 확인하거나 다른 폴더에 저장하세요.";
    public const string Exit = "프로그램 종료";
    public const string SeriesPanel = "폴더";
    public const string ToggleSidebar = "재생목록";
    public const string AutoNext = "다음 화 자동 재생";
    public const string Fullscreen = "전체화면";
    public const string PreviousEpisode = "이전 화";
    public const string ColumnEpisode = "회차";
    public const string ColumnTitle = "제목";
    public const string ColumnProgress = "진행";
    public const string Back = "뒤로";

    public const string Unsupported = "미지원";
    public const string SoftwareFallback = "소프트웨어 재생";
    public const string PlaybackFailed = "재생 실패";
    public const string NetworkFailed = "연결할 수 없습니다. 주소와 인터넷 연결을 확인하세요.";
    public const string YtDlpRequired = "유튜브를 열 때 쓰는 yt-dlp.exe가 없습니다. 받은 압축 파일을 다시 풀어 주세요.";
    public const string YouTubeOpening = "유튜브 영상을 불러오는 중… 몇 초 걸릴 수 있습니다.";
    public const string YouTubeLoadFailed = "유튜브 영상을 열 수 없습니다. 인터넷 연결을 확인하세요. 비공개·연령 제한·삭제된 영상은 열 수 없습니다.";
    public const string YouTubePlaylistFailed = "재생목록을 불러올 수 없습니다. 인터넷 연결을 확인하세요. 비공개이거나 삭제된 재생목록은 불러올 수 없습니다.";
    public const string YouTubeUnknownTitle = "유튜브 영상";
    public const string YouTubeLoadingTitle = "불러오는 중…";

    public const string Capture = "캡처";
    public const string CaptureSheetTitle = Capture;
    public const string CaptureCount = "장수";
    public const string CaptureInterval = "간격";
    public const string CaptureFormatLabel = "형식";
    public const string CaptureFolder = "폴더";
    public const string CaptureCountRange = "1–999장";
    public const string CaptureChangeFolder = "변경";
    public const string CaptureStart = "시작";
    public const string CaptureCancel = "취소";
    public const string CaptureFooter = "현재 위치부터\n캡처 중 일시정지";
    public const string CaptureShortcut = "Ctrl+Shift+C";
    public const string CaptureConfirm = "{0}장을 캡처합니다. 계속할까요?";
    public const string CaptureConfirmYes = "계속";
    public const string CaptureSavedBanner = "{0}장 저장됨 · {1}";
    public const string CaptureIntervalIdle = "2장 이상 캡처할 때 적용됩니다.";
    public const string CaptureNoMedia = "재생 중인 영상이 없습니다.";
    public const string CaptureSaveFailed = "캡처를 저장할 수 없습니다. 남은 공간과 폴더 권한을 확인하거나 다른 폴더를 고르세요.";
    /// <summary>Said by both 변경 buttons; a network path is the only folder the picker can give that the app refuses.</summary>
    public const string FolderRefused = "네트워크 폴더에는 저장할 수 없습니다. 이 PC의 폴더를 고르세요.";
    public const string CaptureEofBanner = "영상이 끝나 {0}장 중 {1}장만 저장했습니다.";
    public const string CaptureRunning = "캡처 중 · {1}장 중 {0}장 · 취소는 Esc";
    public const string SnapshotSaved = "스크린샷 저장 · 클립보드에 복사됨 · {0}";
    public const string SnapshotNotCopied = "스크린샷 저장 · 클립보드 복사 실패 · {0}";
    public const string SnapshotFailed = "스크린샷을 저장할 수 없습니다. 남은 공간과 폴더 권한을 확인하세요.";
    public const string CaptureStalled = "영상을 불러오지 못해 캡처를 멈췄습니다. {0}장 저장됨";
    public const string CaptureCancelled = "캡처를 멈췄습니다. {0}장 저장됨";
    public const string SaveAsRunning = "영상을 저장하는 중 · 취소는 Esc";
    public const string SaveAsCancelled = "저장을 취소했습니다.";
    public const string SaveAsDone = "저장을 마쳤습니다: {0}";
    public const string CapturePartialFailBanner = "캡처를 마치지 못했습니다. {1}장 중 {0}장 저장됨 · 남은 공간을 확인하세요.";

    public const string Subtitles = "자막";
    public const string SecondarySubtitles = "보조 자막 (상단)";
    public const string PrimarySubtitles = "주 자막 (하단)";
    public const string SubtitleOff = "꺼짐";
    public const string SubtitleIsPrimary = "주 자막으로 이미 선택한 자막입니다.";
    public const string SubtitleIsSecondary = "보조 자막으로 이미 선택한 자막입니다.";
    public const string OpenSubtitleFile = "자막 파일 열기";
    public const string SubtitleKinds = "SRT 또는 SMI 자막만 쓸 수 있습니다.";
    public const string SubtitleFileMissing = "자막 파일을 찾을 수 없습니다. 옮겼거나 이름을 바꿨는지 확인해 주세요.";
    public const string SubtitleNeedsVideo = "영상을 먼저 연 다음 자막 파일을 여세요.";
    public const string SubtitleUnreadable = "자막 파일을 읽을 수 없습니다. SRT 또는 SMI 자막이 맞는지 확인해 주세요.";
    public const string SubtitleFileOpened = "자막 파일을 열었습니다: {0}";
    public const string SubtitleFilesOpened = "자막 파일 {1}개를 열었습니다. 지금 보이는 자막: {0}";
    public const string SubtitleReloaded = "고친 자막을 다시 불러왔습니다.";
    /// <summary>The list looks for the names of the video itself; any other file comes in through 자막 파일 열기.</summary>
    public const string NoSubtitleFiles = "영상과 이름이 같은 자막 파일이 없습니다.";
    public const string NoSubtitles = "이 영상에는 고를 자막이 없습니다.";

    /// <summary>Behind the name of a sheet, for a screen reader only: the sheet does not take the keyboard by itself.</summary>
    public const string SheetEntry = "Tab을 누르면 창 안으로 들어갑니다.";
    public const string ClipSave = "구간 저장";
    public const string ClipStart = "시작";
    public const string ClipEnd = "끝";
    public const string ClipSetFromNow = "현재 위치로";
    public const string RangeStartSet = "구간 시작을 {0}에 표시했습니다.";
    public const string RangeEndSet = "구간 끝을 {0}에 표시했습니다.";
    public const string RangeCleared = "구간을 지웠습니다.";
    public const string LoopRangeOn = "구간 반복을 켰습니다.";
    public const string LoopFileOn = "파일 반복을 켰습니다.";
    public const string LoopOff = "반복을 껐습니다.";
    public const string NowPlaying = "재생 중";
    public const string CaptionsShown = "자막을 표시합니다.";
    public const string CaptionsHidden = "자막을 숨겼습니다.";
    public const string AlwaysOnTopMenu = "항상 위";
    public const string AlwaysOnTopOn = "항상 위에 표시합니다.";
    public const string AlwaysOnTopOff = "항상 위 표시를 껐습니다.";
    /// <summary>R or 90도 회전: {0} is the new angle.</summary>
    public const string RotationSet = "화면을 {0}° 돌렸습니다. R을 다시 누르면 90°씩 더 돌아갑니다.";
    public const string RotationCleared = "회전을 원래대로 되돌렸습니다.";
    public const string OpenUrlNotHttp = "http:// 또는 https:// 로 시작하는 주소만 열 수 있습니다.";
    public const string ShortcutsTitle = "단축키";
    public const string ShortcutsMenu = "단축키 보기";
    public const string VersionLabel = "버전 {0}";
    public const string FullMenuHint = "전체 메뉴: 화면 우클릭 또는 Shift+F10";
    public const string CaptionsNotOnYouTube = "유튜브 영상에서는 자막을 쓸 수 없습니다.";
    public const string PlaybackEnded = "영상이 끝났습니다.";
    public const string StreamCutOff = "연결이 끊겨 중간에 멈췄습니다. 재생을 누르면 이어서 시도합니다.";
    public const string RangeClearHint = " (지우기: Delete 키 · 화면 우클릭 > 구간 > 구간 지우기)";
    public const string RangeClearHeader = "구간 지우기";
    public const string RangeLabelStart = "시작";
    public const string RangeLabelEnd = "끝";
    public const string ClipDuration = "길이";
    public const string ClipFormat = "형식";
    public const string ClipFormatStreamCopy = "원본 복사";
    public const string ClipFormatWebp = "webp";
    public const string ClipFormatGif = "gif";
    public const string ClipFormatExact = "정확히";
    public const string ClipExactNotice = "다시 인코딩하므로 시간이 더 걸리지만,\n고른 구간 그대로 mp4로 저장됩니다.";
    public const string ClipFps = "fps";
    public const string ClipFpsSource = "원본";
    public const string ClipPingPong = "왕복";
    public const string ClipPalette = "팔레트";
    public const string ClipPaletteValue = "256색";
    public const string ClipEncodingOff = "fps와 왕복은 webp·gif에서만 씁니다.";
    public const string ClipKeyframeNotice = "키프레임 단위로 저장되어 고른 구간보다 길어질 수 있습니다.\n길이를 맞추려면 '정확히'를 고르세요.";
    public const string ClipFolder = "폴더";
    public const string ClipFile = "파일";
    public const string ClipChangeFolder = "변경";
    public const string ClipSaveAction = "저장";
    public const string ClipCancel = "취소";
    public const string ClipSavedBanner = "저장됨 · {0} · {1}";
    public const string ClipSaving = "구간을 저장하는 중 · 길면 몇 분 걸립니다 · 취소는 Esc";
    public const string ClipSaveBusy = "저장하는 중입니다.";
    public const string ClipSaveCancelled = "구간 저장을 취소했습니다.";
    public const string ClipSavedKeyframeBanner = "저장됨 · {0} · 키프레임 단위라 {1} (선택한 구간 {2})";
    public const string ClipSaveBlocked = "시작과 끝을 지정해 주세요. 구간은 1초 이상이어야 합니다.";
    public const string ClipNoMedia = "재생 중인 영상이 없습니다.";
    public const string ClipTooShort = "구간은 1초 이상이어야 합니다.";
    public const string ClipSaveFailed = "구간을 저장할 수 없습니다. 남은 공간과 폴더 권한을 확인하거나 다른 폴더를 고르세요.";
    /// <summary>ffmpeg ended without a file. The folder was there, so the format is the next thing to change.</summary>
    public const string ClipEncodeFailed = "구간을 저장하지 못했습니다. 남은 공간을 확인하거나 다른 형식으로 저장해 보세요.";
    public const string ClipFfmpegMissing = "구간 저장에 쓰는 ffmpeg.exe가 없습니다. 받은 압축 파일을 다시 풀어 주세요.";

    public const string Hdr = "HDR";
    public const string HdrAuto = "HDR 자동";
    public const string HdrOff = "HDR 끄기";

    public const string CastPlayTo = "연결 장치로 재생";
    public const string CastDisconnect = "연결 끄기";
    public const string CastFailed = "장치에 연결할 수 없습니다.";

    public static IReadOnlyList<string> MainMenus { get; } = [QuickMenu];
    public static IReadOnlyList<string> HdrChoices { get; } = [HdrAuto, HdrOff];
    public static IReadOnlyList<string> CastLabels { get; } = [CastPlayTo, CastDisconnect];

    public static IReadOnlyList<string> FileMenuItems { get; } = [OpenFile, OpenUrl, OpenFolder, SaveAs, Exit];

    public static IReadOnlyList<string> ViewMenuItems { get; } = ViewMenuItemsFor(JumpInterval.DefaultSeconds);

    public static IReadOnlyList<string> ViewMenuItemsFor(int jumpSeconds)
        =>
        [
            JumpInterval.FormatSkipBack(jumpSeconds),
            JumpInterval.FormatSkipForward(jumpSeconds),
            JumpSeconds,
            PreviousEpisode,
            NextEpisode,
            ToggleSidebar,
            Subtitles,
            Captions,
            Fullscreen,
            AutoNext,
            HdrAuto,
            HdrOff,
            CastPlayTo,
            SpeedDefault,
            Capture,
            ClipSave
        ];

    /// <summary>The name of an option for a screen reader: that it is the chosen one shows only as a fill or a tick.</summary>
    public static string Choice(string name, bool chosen) => chosen ? $"{name}, 선택됨" : name;
}

public enum ShellScreen
{
    Main,
    Fullscreen,
    Series
}

public enum SeriesDrillLevel
{
    Shows,
    Seasons,
    Episodes
}
