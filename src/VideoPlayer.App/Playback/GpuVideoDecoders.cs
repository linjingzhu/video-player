using System.Runtime.InteropServices;

namespace VideoPlayer.App.Playback;

/// <summary>
/// Which of YouTube's video formats the default GPU can decode, asked from Direct3D 11 once per run.
/// Any failure reads as "unknown", and the YouTube format choice then stays as yt-dlp makes it.
/// </summary>
internal static class GpuVideoDecoders
{
    private const int DriverTypeHardware = 1;
    private const int SdkVersion = 7;
    // Positions in the ID3D11VideoDevice table (d3d11.h): 3 IUnknown methods, 8 Create methods, then these two.
    private const int GetVideoDecoderProfileCountSlot = 11;
    private const int GetVideoDecoderProfileSlot = 12;

    private static readonly Guid VideoDeviceId = new("10EC4D5B-975A-4689-B9E4-D0AAC30FE333");
    private static readonly Guid Av1Main = new("B8BE4CCB-CF53-46BA-8D59-D6B8A6DA5D2A");
    private static readonly Guid Vp9Profile0 = new("463707F8-A1D0-4585-876D-83AA6D60B89E");
    private static readonly Lazy<HashSet<Guid>> Profiles = new(ReadProfiles);

    public static bool Av1 => Profiles.Value.Contains(Av1Main);
    public static bool Vp9 => Profiles.Value.Contains(Vp9Profile0);

    private static HashSet<Guid> ReadProfiles()
    {
        var found = new HashSet<Guid>();
        var device = IntPtr.Zero;
        var video = IntPtr.Zero;
        try
        {
            if (D3D11CreateDevice(IntPtr.Zero, DriverTypeHardware, IntPtr.Zero, 0, IntPtr.Zero, 0, SdkVersion, out device, IntPtr.Zero, IntPtr.Zero) < 0)
            {
                return found;
            }

            var id = VideoDeviceId;
            if (Marshal.QueryInterface(device, ref id, out video) < 0)
            {
                return found;
            }

            var table = Marshal.ReadIntPtr(video);
            var count = Method<ProfileCount>(table, GetVideoDecoderProfileCountSlot)(video);
            var read = Method<ProfileAt>(table, GetVideoDecoderProfileSlot);
            for (uint index = 0; index < count; index++)
            {
                if (read(video, index, out var profile) >= 0)
                {
                    found.Add(profile);
                }
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            found.Clear();
        }
        finally
        {
            Release(video);
            Release(device);
        }

        return found;
    }

    private static T Method<T>(IntPtr table, int slot) where T : Delegate
        => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(table, slot * IntPtr.Size));

    private static void Release(IntPtr unknown)
    {
        if (unknown != IntPtr.Zero)
        {
            Marshal.Release(unknown);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ProfileCount(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int ProfileAt(IntPtr self, uint index, out Guid profile);

    [DllImport("d3d11.dll", ExactSpelling = true)]
    private static extern int D3D11CreateDevice(
        IntPtr adapter,
        int driverType,
        IntPtr software,
        uint flags,
        IntPtr featureLevels,
        uint featureLevelCount,
        uint sdkVersion,
        out IntPtr device,
        IntPtr featureLevel,
        IntPtr immediateContext);
}
