# Real mouse click for checks that posted messages cannot cover (a popup window of the app). Moves the real cursor,
# clicks, puts the cursor back. Refuses to click unless the window under the point belongs to the app being tested.
Add-Type @"
using System; using System.Runtime.InteropServices;
public class RM {
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint f,int dx,int dy,uint d,UIntPtr e);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
}
"@ -ErrorAction SilentlyContinue
function Window-At([int]$x,[int]$y) { $pt = New-Object RM+POINT; $pt.X=$x; $pt.Y=$y; [RM]::WindowFromPoint($pt) }
function Real-Click([int]$x,[int]$y) {
  $h = Window-At $x $y; $owner = [uint32]0; [RM]::GetWindowThreadProcessId($h,[ref]$owner) | Out-Null
  if ($owner -ne [uint32]$P.Id) { return "REFUSED: the window at ($x,$y) belongs to pid $owner, not the app under test" }
  $old = New-Object RM+POINT; [RM]::GetCursorPos([ref]$old) | Out-Null
  [RM]::SetCursorPos($x,$y) | Out-Null; Start-Sleep -Milliseconds 200
  [RM]::mouse_event(0x2,0,0,0,[UIntPtr]::Zero); Start-Sleep -Milliseconds 90; [RM]::mouse_event(0x4,0,0,0,[UIntPtr]::Zero)
  Start-Sleep -Milliseconds 400; [RM]::SetCursorPos($old.X,$old.Y) | Out-Null; "clicked hwnd $h"
}
