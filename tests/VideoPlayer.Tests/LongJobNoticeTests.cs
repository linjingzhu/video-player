using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

// Answers: does a running download, summary, save or clip keep its own text while short notices (구간 시작, 반복) come and go over it,
// and does only one of them run at a time? These read the source; the picture tour checks the return of the text in the real window.
public class LongJobNoticeTests
{
    private static string Read(string file) => RepoSources.Read(Path.Combine("src", "VideoPlayer.App", file));

    private static string Between(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        var end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, to);
        return text[start..end];
    }

    [Fact]
    public void Every_long_job_reports_through_the_one_place_that_remembers_its_text()
    {
        var download = Read("MainWindow.Download.cs");
        Assert.Contains("ShowJobProgress(YouTubeDownload.ProgressText(_downloadPercent), starting: true);", download, StringComparison.Ordinal);
        Assert.Contains("ShowJobProgress(YouTubeDownload.ProgressText(percent));", download, StringComparison.Ordinal);
        Assert.Contains("ShowJobProgress(UiCopy.SaveAsRunning, starting: true);", download, StringComparison.Ordinal);
        Assert.Contains("ShowJobProgress($\"{UiCopy.SaveAsRunning} · {amount}\");", download, StringComparison.Ordinal);

        var summary = Read("MainWindow.Summary.cs");
        Assert.Contains("ShowJobProgress(SummaryCopy.Running, starting: true);", summary, StringComparison.Ordinal);
        Assert.Contains("ShowJobProgress(text);", summary, StringComparison.Ordinal);

        var running = Between(summary, "private string? RunningJobText", "private void ShowJobProgress(");
        Assert.Contains("_clipSaving ? UiCopy.ClipSaving", running, StringComparison.Ordinal);
        Assert.Contains("_savingYouTubeList ? UiCopy.YouTubeListLoading", running, StringComparison.Ordinal);
    }

    [Fact]
    public void A_notice_over_a_running_job_ends_and_the_jobs_text_comes_back()
    {
        var code = Read("MainWindow.Capture.cs");
        var seen = Between(code, "private void ExpireSeenBanners()", "private void CaptureBannerFolder_Click");
        var ends = seen.IndexOf("&& clip.Text != RunningJobText", StringComparison.Ordinal);
        Assert.True(ends > 0 && ends < seen.IndexOf("clip.Clear();", StringComparison.Ordinal), $"{ends}");

        // In the method of its own: opening another video clears the banner and with it closes the popup, where the other one ends early.
        var expire = Between(code, "private void ExpireBanners()", "private void ExpireSeenBanners()");
        var back = expire.IndexOf("if (!_session.Shell.ClipBanner.Visible && RunningJobText is { } job)", StringComparison.Ordinal);
        Assert.True(back > expire.IndexOf("ExpireSeenBanners();", StringComparison.Ordinal), $"{back}");
        Assert.Contains("ShowSummaryBanner(ClipBannerKind.Info, job);", expire[back..], StringComparison.Ordinal);

        // Progress does not wipe the notice either: it only takes the line back when its own text stands there.
        var progress = Between(Read("MainWindow.Summary.cs"), "private void ShowJobProgress(", "private void ShowSummaryBanner(");
        Assert.Contains("!starting && banner.Visible && banner.Text != _jobText;", progress, StringComparison.Ordinal);
        Assert.Contains("if (!notice)", progress, StringComparison.Ordinal);
    }

    [Fact]
    public void The_download_bar_goes_with_the_jobs_own_line()
        => Assert.Contains(
            "var percent = DownloadRunning && banner.Visible && banner.Text == _jobText ? _downloadPercent : null;",
            Read("MainWindow.Clip.cs"),
            StringComparison.Ordinal);

    [Fact]
    public void A_summary_a_download_and_a_save_refuse_each_other()
    {
        var summary = Between(Read("MainWindow.Summary.cs"), "private async Task StartSummaryAsync()", "_summaryCts = cancel;");
        Assert.Contains("if (DownloadRunning)", summary, StringComparison.Ordinal);
        Assert.Contains("ShowSummaryBanner(ClipBannerKind.Info, DownloadBusyText);", summary, StringComparison.Ordinal);

        var download = Between(Read("MainWindow.Download.cs"), "private async Task StartYouTubeDownloadAsync(", "_downloadCts = cancel;");
        Assert.Contains("if (DownloadRunning || SummaryRunning)", download, StringComparison.Ordinal);

        var save = Between(Read("MainWindow.xaml.cs"), "private async void SaveAs_Click(", "await SaveCurrentUrlAsync(");
        Assert.Contains("if (DownloadRunning || SummaryRunning)", save, StringComparison.Ordinal);
        Assert.Contains("ShowSummaryBanner(ClipBannerKind.Info, DownloadBusyText);", save, StringComparison.Ordinal);
    }

    [Fact]
    public void Adding_to_the_list_shows_its_own_answer_and_a_failure_leaves_no_loading_text_behind()
    {
        var handler = Between(Read("MainWindow.xaml.cs"), "private async void YouTubeListSave_Click(", "private void YouTubeOpenAtStart_Click(");
        Assert.Contains("ClipBanner.Show(ClipBannerKind.Info, UiCopy.YouTubeListLoading);", handler, StringComparison.Ordinal);
        Assert.Contains("ClipBanner.Show(ClipBannerKind.Info, saved.Status);", handler, StringComparison.Ordinal);
        var cleared = handler.IndexOf("ClipBanner.Clear();", StringComparison.Ordinal);
        Assert.True(cleared > 0 && cleared < handler.IndexOf("Status.Fail(saved.Status);", StringComparison.Ordinal));
        Assert.NotEqual(UiCopy.YouTubeListLoading, UiCopy.YouTubeListSaved);
    }
}
