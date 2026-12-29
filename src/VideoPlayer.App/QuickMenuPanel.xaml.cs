using System.Windows;
using System.Windows.Input;

namespace VideoPlayer.App;

public enum QuickMenuAction
{
    OpenFile, SubtitleLanguage, SubtitleEdit, AspectRatio, VideoAdjustment, Screenshot, Settings
}

/// <summary><see cref="Left"/> is the left edge of the pressed tile inside the panel; the menu the tile opens starts there.</summary>
public sealed class QuickMenuActionEventArgs(QuickMenuAction action, double left) : EventArgs
{
    public QuickMenuAction Action { get; } = action;
    public double Left { get; } = left;
}

public partial class QuickMenuPanel : UserControl
{
    public QuickMenuPanel() => InitializeComponent();

    public event EventHandler<QuickMenuActionEventArgs>? ActionRequested;
    public event EventHandler? CloseRequested;

    public void SetMediaState(bool hasMedia, bool canCapture, bool canEditSubtitle, bool isYouTube)
    {
        SubtitleLanguageTile.IsEnabled = hasMedia && !isYouTube;
        SubtitleLanguageTile.ToolTip = isYouTube ? "유튜브 영상은 자막을 표시할 수 없습니다." : hasMedia ? "주 자막과 보조 자막의 언어 및 파일 선택" : "동영상을 먼저 열어 주세요.";
        SubtitleEditTile.IsEnabled = hasMedia && canEditSubtitle;
        SubtitleEditTile.ToolTip = SubtitleEditTile.IsEnabled ? "선택한 자막 파일을 메모장에서 편집"
            : isYouTube ? "유튜브 영상은 자막을 표시할 수 없습니다."
            : hasMedia ? "자막 파일을 먼저 선택해 주세요. 내장 자막은 편집할 수 없습니다." : "동영상을 먼저 열어 주세요.";
        AspectRatioTile.IsEnabled = hasMedia;
        AspectRatioTile.ToolTip = hasMedia ? "원본, 16:9 또는 4:3 화면 비율" : "동영상을 먼저 열어 주세요.";
        VideoAdjustmentTile.IsEnabled = hasMedia;
        VideoAdjustmentTile.ToolTip = hasMedia ? "화면 맞춤, 전체화면, 항상 위 및 HDR" : "동영상을 먼저 열어 주세요.";
        ScreenshotTile.IsEnabled = canCapture;
        ScreenshotTile.ToolTip = canCapture ? "현재 영상의 캡처 장수, 간격, 형식 및 저장 폴더" : "파일이나 유튜브 영상을 열면 쓸 수 있습니다. 유튜브는 불러온 뒤에 켜집니다.";
    }

    public void FocusFirstAction() => OpenFileTile.Focus();

    private void Tile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } tile && Enum.TryParse<QuickMenuAction>(name, out var action))
        {
            ActionRequested?.Invoke(this, new QuickMenuActionEventArgs(action, tile.TranslatePoint(new Point(), this).X));
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void Panel_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
    }
}
