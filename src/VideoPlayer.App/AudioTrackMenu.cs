using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.App;

public partial class MainWindow
{
    [ModuleInitializer]
    internal static void RegisterAudioTrackMenu()
        => ShellMenuHooks.Register(window => window.ApplyAudioTrackMenu());

    private void ApplyAudioTrackMenu()
    {
        if (SharedMenusAreOpen)
        {
            return;
        }

        var tracks = _session.AudioTracks;
        var selected = _session.SelectedAudioTrack;
        foreach (var menu in ChromeMenus)
        {
            if (FindMenuByTag(menu, "audio") is not { } parent)
            {
                continue;
            }

            parent.IsEnabled = _session.CanChooseAudioTrack;
            ShellMenuHooks.Style(parent, muted: false);
            parent.Items.Clear();
            for (var i = 0; i < tracks.Count; i++)
            {
                var item = new MenuItem
                {
                    // In a TextBlock, so an underscore in a track title is not taken for an access key.
                    Header = new TextBlock { Text = AudioTrackMenu.Label(tracks[i], i) },
                    IsCheckable = true,
                    IsChecked = tracks[i].Id == selected,
                    Tag = tracks[i].Id
                };
                System.Windows.Automation.AutomationProperties.SetName(item, AudioTrackMenu.Label(tracks[i], i));
                ShellMenuHooks.Style(item, muted: false);
                item.Click += AudioTrack_Click;
                parent.Items.Add(item);
            }
        }
    }

    private void AudioTrack_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: int id } && !_session.SelectAudioTrack(id))
        {
            ReportFailure("음성을 변경할 수 없습니다.");
        }

        RefreshShell();
    }
}
