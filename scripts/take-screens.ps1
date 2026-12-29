#Requires -Version 7.0
<#
.SYNOPSIS
  Open the built app on this Windows desktop, walk through its screens and save a PNG of each.

.DESCRIPTION
  Uses the pinned libmpv and ffmpeg. ffmpeg also draws the sample videos, so none are committed.
  Pictures are for a design review; nothing compares them. -Scale sets the size of text and apps in Windows first,
  because most laptops run at 125 or 150 percent.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$App,
    [Parameter(Mandatory = $true)][string]$Output,
    [ValidateSet(100, 125, 150, 175)][int]$Scale = 100
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

# Same ffmpeg pin as package-release.ps1.
$FfmpegUrl = "https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261111/ffmpeg-x86_64-git-cd4e96eb3.7z"
$FfmpegSha256 = "b943ccb7b7760fd5d2c449ebcbedaac5ce85b64437a9d877af0761ba402ed118"

$Root = Split-Path -Parent $PSScriptRoot
$App = (Resolve-Path -LiteralPath $App).Path
New-Item -ItemType Directory -Force -Path $Output | Out-Null
$Output = (Resolve-Path -LiteralPath $Output).Path
& (Join-Path $PSScriptRoot "fetch-libmpv.ps1") -Destination $App

$archive = Join-Path $Root "artifacts/cache/ffmpeg.7z"
if (-not (Test-Path -LiteralPath $archive)) {
    Invoke-WebRequest -Uri $FfmpegUrl -OutFile $archive -MaximumRetryCount 3 -RetryIntervalSec 5
}
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash -ne $FfmpegSha256) { throw "SHA-256 mismatch for $FfmpegUrl" }
& "$env:ProgramFiles\7-Zip\7z.exe" e $archive "-o$App" "ffmpeg.exe" -r -y | Out-Null
$ffmpeg = Join-Path $App "ffmpeg.exe"
if (-not (Test-Path -LiteralPath $ffmpeg)) { throw "ffmpeg.exe was not in the pinned archive." }

$media = Join-Path ([IO.Path]::GetTempPath()) ("ieseo-media-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $media | Out-Null
function New-Clip([string]$Name, [string]$Size, [string]$Colors, [int]$Seconds) {
    $chapters = Join-Path $media "chapters.txt"
    @(";FFMETADATA1", "[CHAPTER]", "TIMEBASE=1/1", "START=0", "END=9", "title=오프닝", "[CHAPTER]", "TIMEBASE=1/1", "START=9", "END=24", "title=첫 만남",
        "[CHAPTER]", "TIMEBASE=1/1", "START=24", "END=$Seconds", "title=다시, 역 앞에서") | Set-Content -LiteralPath $chapters -Encoding utf8NoBOM
    & $ffmpeg -v error -y -f lavfi -i "gradients=s=${Size}:r=10:d=${Seconds}:$Colors" -f lavfi -i "sine=f=220:d=$Seconds" -i $chapters `
        -map 0:v -map 1:a -map_metadata 2 -c:v libx264 -preset veryfast -crf 30 -pix_fmt yuv420p -c:a aac -b:a 32k -t $Seconds (Join-Path $media $Name)
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg could not draw $Name" }
    Remove-Item -LiteralPath $chapters
}
New-Clip "봄날의 기록 S01E01 첫 만남.mp4" "960x540" "c0=0x20344f:c1=0xd08a4a:c2=0x6fa3a0:speed=0.02" 40
New-Clip "봄날의 기록 S01E02 비 오는 정류장에서 우연히 다시 마주친 두 사람의 아주 긴 하루.mp4" "960x540" "c0=0x223322:c1=0xc0b070:speed=0.02" 40
New-Clip "봄날의 기록 S01E03 돌아오는 길.mp4" "960x540" "c0=0xf4f4f0:c1=0xe0e8f0:speed=0.02" 40
"1`n00:00:01,000 --> 00:00:30,000`n그날 우리는 역 앞에서 처음 만났다.`n" | Set-Content -LiteralPath (Join-Path $media "봄날의 기록 S01E01 첫 만남.srt") -Encoding utf8NoBOM
$other = New-Item -ItemType Directory -Path (Join-Path $media "기타")
New-Clip "세로 영상.mp4" "540x960" "c0=0x402040:c1=0xe09070:speed=0.02" 40
Move-Item -LiteralPath (Join-Path $media "세로 영상.mp4") -Destination $other
& $ffmpeg -v error -y -stream_loop 60 -i (Join-Path $media "봄날의 기록 S01E01 첫 만남.mp4") -map 0:v -map 0:a -map_chapters -1 -c copy (Join-Path $other "긴 영상.mp4")
if ($LASTEXITCODE -ne 0) { throw "ffmpeg could not make the long clip" }
$english = Join-Path $media "english.txt"
"1`n00:00:01,000 --> 00:00:30,000`nWe first met in front of the station.`n" | Set-Content -LiteralPath $english -Encoding utf8NoBOM
& $ffmpeg -v error -y -i (Join-Path $media "봄날의 기록 S01E01 첫 만남.mp4") -i (Join-Path $media "봄날의 기록 S01E01 첫 만남.srt") -f srt -i $english `
    -map 0:v -map 0:a -map 1 -map 2 -map_chapters -1 -c copy -metadata:s:s:0 language=kor -metadata:s:s:0 "title=본편" -metadata:s:s:1 language=eng `
    -disposition:s:0 default -disposition:s:1 0 (Join-Path $other "봄날의 기록 특별편 비 오는 정류장에서 다시 만난 두 사람의 아주 긴 하루.mkv")
if ($LASTEXITCODE -ne 0) { throw "ffmpeg could not put subtitles into a video" }
Remove-Item -LiteralPath $english

try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { Write-Host "Screen size unchanged: $($_.Exception.Message)" }

# The setting behind Settings > Display > Scale. Windows has no documented call for it; the values are steps from the recommended one.
if ($Scale -ne 100) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class ScreenScale
{
    [StructLayout(LayoutKind.Sequential)] private struct Current { public int Type, Size; public long Adapter; public uint Source; public int Lowest, Now, Highest; }
    [StructLayout(LayoutKind.Sequential)] private struct Wanted { public int Type, Size; public long Adapter; public uint Source; public int Step; }

    [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint paths, byte[] pathInfo, ref uint modes, byte[] modeInfo, IntPtr topology);
    [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref Current packet);
    [DllImport("user32.dll")] private static extern int DisplayConfigSetDeviceInfo(ref Wanted packet);

    public static string Set(int percent)
    {
        uint paths, modes;
        Check(GetDisplayConfigBufferSizes(2, out paths, out modes), "sizes");
        var pathInfo = new byte[paths * 72];
        Check(QueryDisplayConfig(2, ref paths, pathInfo, ref modes, new byte[modes * 64], IntPtr.Zero), "query");
        var now = new Current { Type = -3, Size = Marshal.SizeOf<Current>(), Adapter = BitConverter.ToInt64(pathInfo, 0), Source = BitConverter.ToUInt32(pathInfo, 8) };
        Check(DisplayConfigGetDeviceInfo(ref now), "read");
        var step = Array.IndexOf(new[] { 100, 125, 150, 175 }, percent) + now.Lowest;
        var wanted = new Wanted { Type = -4, Size = Marshal.SizeOf<Wanted>(), Adapter = now.Adapter, Source = now.Source, Step = step };
        Check(DisplayConfigSetDeviceInfo(ref wanted), "write step " + step + " of " + now.Lowest + ".." + now.Highest);
        return "Screen scale " + percent + "% (step " + step + " of " + now.Lowest + ".." + now.Highest + ")";
    }

    private static void Check(int result, string what)
    {
        if (result != 0) throw new InvalidOperationException("The screen scale could not be set: " + what + " gave " + result);
    }
}
'@
    [ScreenScale]::Set($Scale)
    Start-Sleep -Seconds 2
}

$env:IESEO_SHOTS_SCALE = $Scale
$env:IESEO_SHOTS = $Output
$env:IESEO_SHOTS_MEDIA = $media
$process = Start-Process -FilePath (Join-Path $App "VideoPlayer.Smoke.exe") -PassThru -RedirectStandardOutput (Join-Path $Output "log.txt") -RedirectStandardError (Join-Path $Output "errors.txt")
$log = Join-Path $Output "log.txt"
$seen = 0
$since = Get-Date
# Every step writes a line when it starts and is given up after 25 seconds: a longer silence is a window that hangs. Where it hangs, only its threads can say.
while (-not $process.WaitForExit(5000)) {
    $lines = @(Get-Content $log).Count
    if ($lines -ne $seen) { $seen = $lines; $since = Get-Date; continue }
    if (((Get-Date) - $since).TotalSeconds -lt 60) { continue }
    dotnet tool install --global dotnet-stack | Out-Null
    & (Join-Path $HOME ".dotnet/tools/dotnet-stack.exe") report --process-id $process.Id
    $process.Kill($true)
    Get-Content $log, (Join-Path $Output "errors.txt")
    throw "The app hung for a minute; the stacks of its threads are above."
}
$process.WaitForExit()
Get-Content (Join-Path $Output "log.txt"), (Join-Path $Output "errors.txt")
if ($process.ExitCode -ne 0) { throw "The tour ended with $($process.ExitCode)." }
