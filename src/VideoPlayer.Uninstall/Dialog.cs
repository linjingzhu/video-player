using System.Runtime.InteropServices;

namespace VideoPlayer.Uninstall;

internal static partial class Dialog
{
    private const uint Ok = 0x0, YesNo = 0x4, Warning = 0x30, Question = 0x20, Information = 0x40, SecondButtonDefault = 0x100;
    private const int Yes = 6;

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint window, string text, string caption, uint type);

    public static bool Ask(string text, bool defaultYes)
        => MessageBox(0, text, UninstallCopy.Caption, YesNo | Question | (defaultYes ? 0u : SecondButtonDefault)) == Yes;

    public static void Info(string text) => MessageBox(0, text, UninstallCopy.Caption, Ok | Information);

    public static void Problem(string text) => MessageBox(0, text, UninstallCopy.Caption, Ok | Warning);
}
