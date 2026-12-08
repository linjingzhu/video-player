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

    private void SeriesBack_Click(object sender, RoutedEventArgs e) => ShowMainPage();

    private void ShowSeriesPage()
    {
        SeriesPage.Visibility = Visibility.Visible;
        VideoPage.Visibility = Visibility.Collapsed;
        _session.Shell.ShowSeries();
        RefreshShell();
    }

    private void ShowMainPage()
    {
        SeriesPage.Visibility = Visibility.Collapsed;
        VideoPage.Visibility = Visibility.Visible;
        _session.Shell.Screen = _fullscreen ? ShellScreen.Fullscreen : ShellScreen.Main;
        RefreshShell();
    }
}
