namespace VideoPlayer.Core.Summary;

/// <summary>Korean wording of the summary feature, in one place so the menu, banner and page agree.</summary>
public static class SummaryCopy
{
    public const string MenuHeader = "요약 HTML 만들기";
    public const string Running = "요약을 만드는 중입니다. 취소는 Esc.";
    public const string AlreadyRunning = "이미 요약을 만드는 중입니다. 취소는 Esc.";
    public const string Cancelled = "요약을 취소했습니다.";
    public const string OpenFirst = "영상을 먼저 열어 주세요.";
    public const string LocalOrYouTubeOnly = "로컬 파일이나 유튜브 영상에서만 쓸 수 있습니다.";
    public const string NoFfmpeg = "ffmpeg를 찾을 수 없어 화면 이미지를 만들 수 없습니다.";
    public const string NoTranscript = "대본으로 쓸 자막이 없고 음성 인식도 쓸 수 없습니다.";
    public const string NoSpeech = "음성에서 받아쓸 내용이 없습니다.";
    public const string WhisperMissing = "음성 인식 프로그램(whisper)을 찾을 수 없습니다.";
    public const string WhisperFailed = "음성 인식에 실패했습니다.";
    public const string ModelDeclined = "음성 인식 모델을 내려받지 않아 자막 없는 영상은 요약할 수 없습니다.";
    public const string ModelDownloadFailed = "음성 인식 모델을 내려받지 못했습니다.";
    public const string ModelDownloadYes = "내려받기";
    public const string AudioFailed = "소리를 가져오지 못했습니다.";
    public const string WriteFailed = "저장 폴더를 만들거나 파일을 쓸 수 없습니다.";
    // Why a page has no AI text. The notice shows one of these instead of "요약을 저장했습니다", so each says that the file is there all the same.
    public const string OllamaOff = "AI 요약 없이 대본과 화면만 저장했습니다. 요약하려면 이 PC에 Ollama(무료 AI 프로그램)를 켜고 다시 만드세요.";
    public const string OllamaNoModel = "Ollama에 모델이 없어 AI 요약 없이 저장했습니다. 모델을 받은 뒤 다시 만드세요.";
    public const string RemoteOllamaRefused = "Ollama 주소는 이 컴퓨터(127.0.0.1)만 쓸 수 있어 AI 요약 없이 저장했습니다.";
    public const string NothingSummarised = "AI 요약에 실패해 대본과 화면만 저장했습니다. 잠시 뒤 다시 만드세요.";
    public const string OllamaFailed = "AI 요약 중 오류가 있어 일부 구간은 대본만 담았습니다.";
    public const string FramesFailed = "화면 이미지를 일부 가져오지 못했습니다.";

    public const string StageTranscript = "대본을 준비하는 중";
    public const string StageAudio = "소리를 가져오는 중";
    public const string StageWhisper = "음성을 받아쓰는 중";
    public const string StageModel = "음성 인식 모델을 내려받는 중";
    public const string StageSummary = "구간을 요약하는 중";
    public const string StageOverview = "전체 요약을 만드는 중";
    public const string StageFrames = "화면 이미지를 뽑는 중";
    public const string StageWrite = "파일로 저장하는 중";

    public static string ModelDownloadQuestion(string name, long bytes)
        => $"음성 인식 모델을 내려받을까요?\n\n자막이 없는 영상은 소리를 글로 바꿔 요약합니다.\n모델({name}, 약 {bytes / (1024 * 1024)}MB)은 한 번만 받습니다.\n처리는 인터넷 없이 이 컴퓨터에서 합니다.";

    public static string Done(string fileName) => $"요약을 저장했습니다: {fileName}";

    public static string Progress(string stage, double? fraction)
        => fraction is { } f ? $"{stage} {Math.Clamp((int)Math.Round(f * 100), 0, 100)}% · 취소는 Esc" : $"{stage} · 취소는 Esc";
}
