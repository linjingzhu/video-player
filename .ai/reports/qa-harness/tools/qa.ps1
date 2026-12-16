# QA harness for 이어서 (Ieseo).  Dot-source:  . "$env:TEMP\ieseo-qa\tools\qa.ps1"
# Session isolation: set $env:QA_SESSION=<unique name> BEFORE dot-sourcing. Data dir, shots and pid live in $QA\sessions\<name>.
# Every PowerShell call is a new process: dot-source again; the harness re-attaches to your app through the pid file.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System; using System.Text; using System.Runtime.InteropServices; using System.Collections.Generic;
public static class W32 {
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint f);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
  [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint c,uint t);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
}
public static class EW { public delegate bool CB(IntPtr h, IntPtr l);
 [DllImport("user32.dll")] public static extern bool EnumWindows(CB cb, IntPtr l);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 public static List<IntPtr> For(uint pid){ var r=new List<IntPtr>(); EnumWindows((h,l)=>{ uint p; GetWindowThreadProcessId(h,out p); if(p==pid && IsWindowVisible(h)) r.Add(h); return true;}, IntPtr.Zero); return r; } }
"@
[W32]::SetProcessDPIAware() | Out-Null
$global:QA = Join-Path $env:TEMP 'ieseo-qa'
$global:SESSION = if($env:QA_SESSION){$env:QA_SESSION}else{'main'}
$global:SD = "$QA\sessions\$SESSION"; $global:SHOTS = "$SD\shots"; $global:DATA = "$SD\data"
New-Item -ItemType Directory -Force $SHOTS,$DATA | Out-Null

function Attach-Ieseo { $pf="$SD\pid.txt"; if(Test-Path $pf){ $id=[int](Get-Content $pf); $global:P = Get-Process -Id $id -ErrorAction SilentlyContinue }; $global:P }
function Start-Ieseo([string[]]$Files=@(), [hashtable]$Env=@{}) {
  $psi = New-Object Diagnostics.ProcessStartInfo ($(if($env:QA_APP){"$env:QA_APP\Ieseo.exe"}else{"$QA\app\Ieseo.exe"})); $psi.UseShellExecute = $false
  $psi.EnvironmentVariables['IESEO_DATA_DIR'] = $DATA; $psi.EnvironmentVariables['IESEO_SKIP_STARTUP_SHEET'] = '1'
  foreach($k in $Env.Keys){ $psi.EnvironmentVariables[$k] = $Env[$k] }
  foreach($f in $Files){ $psi.ArgumentList.Add($f) }
  $p = [Diagnostics.Process]::Start($psi)
  for($i=0;$i -lt 60 -and $p.MainWindowHandle -eq 0;$i++){ Start-Sleep -Milliseconds 250; $p.Refresh() }
  $p.Id | Set-Content "$SD\pid.txt"; $global:P = $p; Start-Sleep -Milliseconds 800; "started pid $($p.Id) title='$($p.MainWindowTitle)'" }
function Stop-Ieseo { if($P){ try{ $P.CloseMainWindow() | Out-Null; if(-not $P.WaitForExit(5000)){ $P.Kill(); 'killed (did not exit on close)' } else { 'exited cleanly' } }catch{} } }
function Alive { [bool]($P -and -not $P.HasExited) }

# ---- windows ----
function Get-Win { [Windows.Automation.AutomationElement]::FromHandle($P.MainWindowHandle) }
# Every visible top-level window of the app (main window, menus, sheets, dialogs) as UIA elements
function Get-TopWindows { foreach($h in [EW]::For([uint32]$P.Id)){ try{ [Windows.Automation.AutomationElement]::FromHandle($h) }catch{} } }
function Shot-Hwnd([IntPtr]$h,[string]$name) {
  $r = New-Object W32+RECT; [W32]::GetWindowRect($h,[ref]$r) | Out-Null; $w=$r.R-$r.L; $hh=$r.B-$r.T; if($w -le 0 -or $hh -le 0){return}
  $bmp = New-Object Drawing.Bitmap $w,$hh; $g=[Drawing.Graphics]::FromImage($bmp); $hdc=$g.GetHdc(); [W32]::PrintWindow($h,$hdc,2)|Out-Null; $g.ReleaseHdc($hdc); $g.Dispose()
  $path="$SHOTS\$name.png"; $bmp.Save($path,[Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); $path }
# main window incl. the libmpv video (PrintWindow; the normal screen is locked so screen capture shows the lock screen)
function Shot([string]$name) { Shot-Hwnd $P.MainWindowHandle $name }
# every other visible window of the app: context menus, quick-menu panel, sheets, dialogs
function Shot-Popups([string]$prefix){ $i=0; foreach($w in Get-TopWindows){ $h=[IntPtr]$w.Current.NativeWindowHandle; if($h -ne $P.MainWindowHandle -and $h -ne [IntPtr]::Zero){ $i++; Shot-Hwnd $h "$prefix-win$i" } } }
# What the user really sees: a screen capture of the window's rectangle. PrintWindow (Shot) misses WPF overlays that sit behind the native video window,
# so a sheet or banner can exist in the UIA tree and still be invisible. Valid only while the Windows session is unlocked and the app window is on top
# (if the picture shows a lock screen, black, or another program, say so and do not use it). Do not describe or keep anything that is not this app.
function Real-Shot([string]$name) { Add-Type -AssemblyName System.Drawing -ErrorAction SilentlyContinue
  $r = (Get-Win).Current.BoundingRectangle; if($r.Width -le 0){ return }
  $bmp = New-Object Drawing.Bitmap ([int]$r.Width),([int]$r.Height); $g = [Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen([int]$r.X,[int]$r.Y,0,0,$bmp.Size); $g.Dispose()
  $path = "$SHOTS\$name.png"; $bmp.Save($path,[Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); $path }

# ---- reading the UI ----
function Dump-Tree($el=$null,[int]$depth=0,[int]$max=6) { if(-not $el){ $el = Get-Win }; $c=$el.Current
  "{0}{1} | id='{2}' name='{3}' en={4} rect={5}" -f ('  '*$depth),$c.ControlType.ProgrammaticName.Replace('ControlType.',''),$c.AutomationId,$c.Name,$c.IsEnabled,$c.BoundingRectangle
  if($depth -lt $max){ $w=[Windows.Automation.TreeWalker]::ControlViewWalker; $ch=$w.GetFirstChild($el); while($ch){ Dump-Tree $ch ($depth+1) $max; $ch=$w.GetNextSibling($ch) } } }
function Dump-Windows { foreach($w in Get-TopWindows){ "== window class={0} name='{1}' rect={2}" -f $w.Current.ClassName,$w.Current.Name,$w.Current.BoundingRectangle; if([IntPtr]$w.Current.NativeWindowHandle -ne $P.MainWindowHandle){ Dump-Tree $w 1 7 } } }
function Find-In($root,[string]$name,[string]$id) {
  $conds=@(); if($id){ $conds += New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty),$id }
  if($name){ $conds += New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty),$name }
  $cond = if($conds.Count -gt 1){ New-Object Windows.Automation.AndCondition $conds } else { $conds[0] }
  $root.FindFirst([Windows.Automation.TreeScope]::Descendants,$cond) }
# Find an element by Name and/or AutomationId anywhere in the app (main window first, then menus/sheets/dialogs)
function Find-El([string]$name,[string]$id) { $e = Find-In (Get-Win) $name $id; if($e){return $e}
  foreach($w in Get-TopWindows){ $e = Find-In $w $name $id; if($e){ return $e } } }
# Visible text of the main window and every other window of the app, as "automationId: text"
function Texts { $all=[Windows.Automation.Condition]::TrueCondition
  foreach($w in @(Get-TopWindows)){ $w.FindAll([Windows.Automation.TreeScope]::Descendants,$all) | Where-Object { $_.Current.ControlType -eq [Windows.Automation.ControlType]::Text -and $_.Current.Name } | ForEach-Object { '{0}: {1}' -f $_.Current.AutomationId,$_.Current.Name } } }
function Get-Value($el){ try{ $el.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value }catch{ try{ $el.GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).Current.Value }catch{ '' } } }

# ---- acting on the UI (no real mouse or keyboard: the session is locked) ----
function Invoke-El($el){ if(-not $el){ throw 'element not found' }; $el.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Click-Name([string]$name,[string]$id){ Invoke-El (Find-El $name $id); Start-Sleep -Milliseconds 500 }
function Toggle-El($el){ $el.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle() }
function Set-Text($el,[string]$text){ $el.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($text) }
function Set-Range($el,[double]$v){ $el.GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).SetValue($v) }
# Posted key message to the main window (or the window handle given). Keys: 32 Space, 37 Left, 39 Right, 38 Up, 40 Down, 27 Esc, 13 Enter, 9 Tab, 122 F11, [int][char]'M'. -Ctrl / -Shift for modifiers.
function Post-Key([int]$vk,[IntPtr]$h=[IntPtr]::Zero,[switch]$Ctrl,[switch]$Shift){ if($h -eq [IntPtr]::Zero){$h=$P.MainWindowHandle}
  $sc=[W32]::MapVirtualKey($vk,0); $dn=[IntPtr](1 -bor ($sc -shl 16)); $up=[IntPtr](1 -bor ($sc -shl 16) -bor 0xC0000000)
  if($Ctrl){[W32]::PostMessage($h,0x100,[IntPtr]0x11,[IntPtr]1)|Out-Null}; if($Shift){[W32]::PostMessage($h,0x100,[IntPtr]0x10,[IntPtr]1)|Out-Null}
  [W32]::PostMessage($h,0x100,[IntPtr]$vk,$dn)|Out-Null; Start-Sleep -Milliseconds 60; [W32]::PostMessage($h,0x101,[IntPtr]$vk,$up)|Out-Null
  if($Shift){[W32]::PostMessage($h,0x101,[IntPtr]0x10,[IntPtr]1)|Out-Null}; if($Ctrl){[W32]::PostMessage($h,0x101,[IntPtr]0x11,[IntPtr]1)|Out-Null}; Start-Sleep -Milliseconds 250 }
# Esc to every window except the main one (closes menus; also closes sheets and dialogs!)
function Close-Popups { foreach($w in Get-TopWindows){ $h=[IntPtr]$w.Current.NativeWindowHandle; if($h -ne $P.MainWindowHandle){ Post-Key 27 $h } }; Start-Sleep -Milliseconds 300 }
function Menu-Items($w){ $tw=[Windows.Automation.TreeWalker]::ControlViewWalker
  function walk($e,$d){ $c=$e.Current; $tog=''; try{ $t=$e.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern); $tog=' toggle='+$t.Current.ToggleState }catch{}
    if($c.ControlType.ProgrammaticName -match 'MenuItem'){ "{0}{1} en={2}{3}" -f ('  '*$d),$c.Name,$c.IsEnabled,$tog }
    $ch=$tw.GetFirstChild($e); while($ch){ walk $ch ($d+1); $ch=$tw.GetNextSibling($ch) } }
  walk $w 0 }
function Dump-Menus { foreach($w in Get-TopWindows){ if([IntPtr]$w.Current.NativeWindowHandle -ne $P.MainWindowHandle){ "== popup class=$($w.Current.ClassName)"; Menu-Items $w } } }
# Open the 보기 (HamburgerButton) or 퀵메뉴 (QuickMenuButton) menu and walk a path of item names, e.g. Open-MenuPath '저장된 유튜브','유튜브 목록 열기…'
# The last name is invoked (or toggled for a checkable item); the earlier ones are expanded. Without a path it only opens the menu.
function Open-MenuPath([string[]]$path=@(),[string]$button='HamburgerButton'){ Invoke-El (Find-El '' $button); Start-Sleep -Milliseconds 700
  for($i=0;$i -lt $path.Count;$i++){ $it = $null; foreach($w in Get-TopWindows){ $it = Find-In $w $path[$i] ''; if($it){break} }
    if(-not $it){ throw "menu item not found: $($path[$i])" }
    if($i -lt $path.Count-1){ $it.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 500 }
    else { try{ $it.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() } catch { $it.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle() }; Start-Sleep -Milliseconds 700 } } }
Attach-Ieseo | Out-Null

# ---- posted mouse messages (WPF treats them as real mouse input; the session is locked so real input is impossible) ----
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class MS { [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X,Y; } }
"@
function Client-Point([int]$sx,[int]$sy,[IntPtr]$h){ $pt=New-Object MS+POINT; $pt.X=0; $pt.Y=0; [MS]::ClientToScreen($h,[ref]$pt)|Out-Null; @(($sx-$pt.X),($sy-$pt.Y)) }
function Mouse-Msg([int]$msg,[int]$wp,[int]$sx,[int]$sy,[IntPtr]$h){ $c=Client-Point $sx $sy $h; $lp=[IntPtr](($c[1] -shl 16) -bor ($c[0] -band 0xFFFF)); [W32]::PostMessage($h,$msg,[IntPtr]$wp,$lp)|Out-Null }
# Hover the pointer at SCREEN coordinates (take them from an element's BoundingRectangle), real mouse-move message
function Hover-At([int]$x,[int]$y,[IntPtr]$h=[IntPtr]::Zero){ if($h -eq [IntPtr]::Zero){$h=$P.MainWindowHandle}; Mouse-Msg 0x200 0 $x $y $h; Start-Sleep -Milliseconds 300 }
# Real left click at screen coordinates: move, press, release. Leaves keyboard focus where a real click would.
function Click-At([int]$x,[int]$y,[IntPtr]$h=[IntPtr]::Zero){ if($h -eq [IntPtr]::Zero){$h=$P.MainWindowHandle}; Mouse-Msg 0x200 0 $x $y $h; Start-Sleep -Milliseconds 100; Mouse-Msg 0x201 1 $x $y $h; Start-Sleep -Milliseconds 80; Mouse-Msg 0x202 0 $x $y $h; Start-Sleep -Milliseconds 400 }
function Center-Of($el){ $r=$el.Current.BoundingRectangle; @([int]($r.X+$r.Width/2),[int]($r.Y+$r.Height/2)) }
# Click / hover an element by name or id with the posted mouse instead of UIA Invoke
function Mouse-Click([string]$name,[string]$id){ $c=Center-Of (Find-El $name $id); Click-At $c[0] $c[1] }
function Mouse-Hover([string]$name,[string]$id){ $c=Center-Of (Find-El $name $id); Hover-At $c[0] $c[1] }
