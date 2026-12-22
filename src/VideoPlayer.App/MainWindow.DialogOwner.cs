using System.Windows.Interop;

namespace VideoPlayer.App;

/// <summary>
/// Owner for the Windows Forms folder and save dialogs. Without one they take whatever window is active, which can be a
/// floating panel; owned by the player they always open in front of it, also when 항상 위 keeps the player above other apps.
/// </summary>
public partial class MainWindow
{
    private System.Windows.Forms.IWin32Window DialogOwner => new PlayerOwner(new WindowInteropHelper(this).Handle);

    private sealed class PlayerOwner(IntPtr handle) : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle { get; } = handle;
    }
}
