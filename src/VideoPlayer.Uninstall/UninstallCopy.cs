namespace VideoPlayer.Uninstall;

internal static class UninstallCopy
{
    public const string Caption = "이어서 제거";

    public const string NotInstalled = "이어서 폴더에서 실행해 주세요.\n\nuninstall-files.txt를 찾지 못해 지울 파일을 알 수 없습니다.";

    public static string Confirm(string folder, bool running)
        => $"이어서를 이 컴퓨터에서 제거할까요?\n\n{folder}\n\n이 폴더 안의 이어서 파일만 지우고, 직접 넣어 둔 다른 파일은 그대로 둡니다."
        + (running ? "\n\n실행 중인 이어서는 종료됩니다." : "");

    public static string KeepData(string folder)
        => $"이어보기 기록과 설정도 삭제할까요?\n\n{folder}\n\n'아니요'를 누르면 보존하며, 이어서를 다시 받으면 이어서 볼 수 있습니다.";

    public static string Done(bool folderRemoved, bool dataPurged)
        => "이어서를 제거했습니다."
        + (folderRemoved ? "" : "\n\n폴더에 직접 넣은 파일이 남아 있어 폴더는 지우지 않았습니다.")
        + (dataPurged ? "\n\n이어보기 기록과 설정도 삭제했습니다." : "\n\n이어보기 기록과 설정은 보존했습니다.");

    public static string Incomplete(IReadOnlyList<string> failed, bool dataFailed)
    {
        var shown = string.Join("\n", failed.Take(5).Select(Path.GetFileName));
        var more = failed.Count > 5 ? $"\n외 {failed.Count - 5}개" : "";
        return "일부를 지우지 못했습니다."
            + (failed.Count > 0 ? $"\n\n{shown}{more}\n\n해당 프로그램을 닫고 uninstall.exe를 다시 실행해 주세요." : "")
            + (dataFailed ? "\n\n이어보기 기록과 설정 폴더도 지우지 못했습니다." : "");
    }
}
