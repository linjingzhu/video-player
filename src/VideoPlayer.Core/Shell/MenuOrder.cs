namespace VideoPlayer.Core.Shell;

/// <summary>
/// Shared quick-menu / view / hamburger / right-click order.
/// Groups, top to bottom: play and stop, open and YouTube, playback, view, subtitles and skipping, range and capture, HDR, quit.
/// An item the table does not know sits just above the quit command, in its original order.
/// </summary>
public static class MenuOrder
{
    public static IReadOnlyList<string> Arrange(IReadOnlyList<string> keys)
    {
        return keys
            .Select((key, index) => (key, index, rank: Rank(key, index)))
            .OrderBy(row => row.rank)
            .ThenBy(row => row.index)
            .Select(row => row.key)
            .ToList();
    }

    public static int Rank(string key, int index)
    {
        var group = key switch
        {
            "playPause" => 4,
            "stop" => 5,
            "sep:stop" => 6,
            "파일 열기…" => 10,
            "주소로 열기" => 20,
            "폴더 열기" => 30,
            "youtubeList" => 35,
            "recent" => 40,
            "saveAs" => 50,
            "youtube" => 60,
            "sep:file" => 70,
            "시리즈" => 90,
            "prev" => 100,
            "next" => 110,
            "move" => 115,
            "skipBack" => 120,
            "skipForward" => 130,
            "이동 간격(초)" => 140,
            "speed" => 150,
            "repeat" => 155,
            "autoNext" => 160,
            "sep:play" => 170,
            "전체화면" => 200,
            "adjust" => 205,
            "fit" => 210,
            "90도 회전" => 220,
            "sidebar" => 230,
            "chapters" => 240,
            "playTo" => 250,
            "alwaysOnTop" => 255,
            "sep:view" => 260,
            "audio" => 295,
            "subtitles" => 300,
            "captions" => 310,
            "sep:text" => 340,
            "range" => 385,
            "rangeStart" => 390,
            "rangeEnd" => 395,
            "loopRange" => 400,
            "clearRange" => 410,
            "clip" => 420,
            "capture" => 430,
            "summary" => 435,
            "sep:range" => 440,
            "hdrAuto" => 500,
            "hdrOff" => 510,
            "sep:hdr" => 520,
            "shortcuts" => 530,
            "프로그램 종료" => 900,
            _ => 700
        };
        return (group * 1000) + index;
    }
}
