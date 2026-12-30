using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VideoPlayer.App.Clip;
using VideoPlayer.App.Playback;
using VideoPlayer.App.Projection;
using VideoPlayer.Core.Capture;
using VideoPlayer.Core.Clip;
using VideoPlayer.Core.Library;
using VideoPlayer.Core.Media;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;
using VideoPlayer.Core.Subtitles;
using Path = System.IO.Path;

namespace VideoPlayer.App;

public partial class MainWindow
{
    private void SeriesPage_EpisodeActivated(object sender, SeriesListItem item)
    {
        _session.DrillInto(item);
        if (_session.Shell.Screen == ShellScreen.Main)
        {
            ShowMainPage();
        }
        else
        {
            RefreshShell();
        }
    }

    // What arrives from outside (drop, 파일 열기, command line) ends on the page that shows it.
    private void OpenPaths(IEnumerable<string> paths)
    {
        var files = FilesToOpen.From(paths);
        var opened = _session.Drop(files.Media);
        if (opened.Count == 0)
        {
            RefreshShell();
        }
        else if (opened.All(result => result.Success && Directory.Exists(result.Path)))
        {
            ShowSeriesPage();
        }
        else
        {
            ShowMainPage();
        }

        // Beside a video that did not open they stay out: its message says what is wrong.
        if (files.Subtitles.Count > 0 && (files.Media.Count == 0 || opened.Any(static result => result.Success && File.Exists(result.Path))))
        {
            OpenSubtitleFiles(files.Subtitles);
        }
    }

    private void SeriesBack_Click(object sender, RoutedEventArgs e) => ShowMainPage();

    private void ShowSeriesPage()
    {
        SeriesPage.Visibility = Visibility.Visible;
        VideoPage.Visibility = Visibility.Collapsed;
        _session.Shell.ShowSeries();
        RefreshShell();
        // After a mouse click on a button FocusStage comes later and wins; opened with the keyboard, the page goes on with it.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(SeriesPage.TakeFocus));
    }

    private void ShowMainPage()
    {
        SeriesPage.Visibility = Visibility.Collapsed;
        VideoPage.Visibility = Visibility.Visible;
        _session.Shell.Screen = _fullscreen ? ShellScreen.Fullscreen : ShellScreen.Main;
        RefreshShell();
    }
}
