using System.ComponentModel;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.App;

// What changes on the screen without the keyboard being there is read out by a screen reader. How urgent a line is (LiveSetting) stands in the markup.
public partial class MainWindow
{
    private void InitAnnouncements()
    {
        foreach (var notice in new[] { StatusText, OverlaySkip, CaptureBannerText, ClipBannerText })
        {
            var announce = AnnounceChanges(notice);
            // Its words may have come while the popup was closed, behind another app.
            notice.IsVisibleChanged += (_, _) => announce();
        }

        foreach (var value in new[] { CaptureCountText, CaptureIntervalText, ClipFpsText, JumpSecondsValue })
        {
            AnnounceChanges(value);
        }

        // A sheet opens beside the keyboard, not under it: what opened is read out, and that Tab leads in.
        foreach (var heading in new[] { ClipSheetTitle, CaptureSheetTitle, SubtitleSheetTitle, JumpSheetTitle })
        {
            System.Windows.Automation.AutomationProperties.SetName(heading, $"{heading.Text}. {UiCopy.SheetEntry}");
            var announce = WhenQuiet(300, () =>
            {
                if (heading.IsVisible)
                {
                    Announce(heading);
                }
            });
            heading.IsVisibleChanged += (_, _) => announce();
        }

        AnnounceCountdown();
        foreach (var gauge in new[] { SeekSlider, VolumeSlider })
        {
            // Half a second: the readable time follows the playback, which answers a moment after the key.
            var announce = WhenQuiet(500, () =>
            {
                // With the floating controller the level also stands over the picture (음량 75), and that line has just been read.
                if (gauge != VolumeSlider || !_compactTransport)
                {
                    (UIElementAutomationPeer.FromElement(gauge) as GaugeSliderAutomationPeer)?.RaiseValueChanged();
                }
            });
            gauge.ValueCommitted += (_, _) => announce();
        }
    }

    // The countdown to the next title starts by itself and is over in seconds.
    private void AnnounceCountdown()
    {
        var announce = WhenQuiet(300, () =>
        {
            if (CancelAutoNextButton.IsVisible)
            {
                Announce(NextCtaButton);
            }
        });
        CancelAutoNextButton.IsVisibleChanged += (_, _) => announce();
    }

    /// <summary>Reads a line out when its words change while it shows. Returns the reading itself, for another reason to start it.</summary>
    private Action AnnounceChanges(TextBlock line)
    {
        // A held key changes 음량 or +10초 many times a second: only what is left standing is read.
        var announce = WhenQuiet(300, () =>
        {
            if (line.IsVisible && WholeWordsLine.Sentence(line).Length > 0)
            {
                Announce(line);
            }
        });
        var before = WholeWordsLine.Sentence(line);
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(line, (_, _) =>
        {
            // The same sentence in other lines, because the window got another width, is no news.
            var now = WholeWordsLine.Sentence(line);
            var known = now == before || (CountsUp(line) && NoticeText.SameWording(before, now));
            before = now;
            if (line.IsVisible && !known)
            {
                announce();
            }
        });
        return announce;
    }

    /// <summary>A running job writes its progress into this line, and every new number would be read out.</summary>
    private bool CountsUp(TextBlock line)
        => line == CaptureBannerText ? _session.IsCapturing : line == ClipBannerText && (_clipSaving || SummaryRunning || DownloadRunning);

    internal static void Announce(System.Windows.FrameworkElement line)
    {
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            UIElementAutomationPeer.CreatePeerForElement(line)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    /// <summary>Runs the action once nothing has asked for it for this many milliseconds.</summary>
    private static Action WhenQuiet(int milliseconds, Action action)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            action();
        };
        return () =>
        {
            timer.Stop();
            timer.Start();
        };
    }
}
