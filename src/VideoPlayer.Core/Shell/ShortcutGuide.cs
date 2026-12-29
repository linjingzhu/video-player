namespace VideoPlayer.Core.Shell;

public sealed record ShortcutEntry(string Keys, string Action);

// The one list the 단축키 sheet (F1) shows. Action names match the menu rows, so a key read here is found under the same word in 보기.
public static class ShortcutGuide
{
    public static IReadOnlyList<ShortcutEntry> Entries { get; } =
    [
        new("Space", "재생 / 일시정지"),
        new("← / →", "이동 간격만큼 뒤로 / 앞으로"),
        new("↑ / ↓", "음량 크게 / 작게"),
        new("M", "음소거"),
        new("X · C · Z", "느리게 / 빠르게 / 보통 속도"),
        new("Enter / F11", "전체화면"),
        new("Esc", "열린 메뉴나 창 닫기 · 다음 화 자동 재생 취소 · 전체화면 나가기 · 진행 중인 작업 취소"),
        new("I / O", "구간 시작 / 끝 표시"),
        new("L", "반복 (구간 또는 파일)"),
        new("Delete", "구간 지우기"),
        new("R", "90도 회전"),
        new("V", "자막 표시"),
        new("P", "재생목록"),
        new("Alt+↑ / ↓", "재생목록에서 순서 바꾸기"),
        new("Ctrl+Z", "재생목록에서 제거한 항목 되돌리기"),
        new("T", "항상 위"),
        new("Ctrl+Shift+C", "캡처"),
        new("Ctrl+O", "파일 열기"),
        new("Ctrl+U", "주소로 열기"),
        new("Shift+F10", "전체 메뉴 (화면 우클릭과 같음)"),
        new("F1", UiCopy.ShortcutsMenu)
    ];
}
