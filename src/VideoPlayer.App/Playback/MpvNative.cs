using System.Runtime.InteropServices;
using System.Text;
using VideoPlayer.Core.Playback;

namespace VideoPlayer.App.Playback;

internal static class MpvNative
{
    private const string Library = "libmpv-2";

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mpv_create();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_initialize(IntPtr ctx);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_destroy(IntPtr ctx);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_set_option_string(IntPtr ctx, byte[] name, byte[] data);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_set_property_string(IntPtr ctx, byte[] name, byte[] data);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mpv_get_property_string(IntPtr ctx, byte[] name);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_command(IntPtr ctx, IntPtr[] args);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_free(IntPtr data);

    public static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value + "\0");

    // What mpv is asked at this moment. It answers between two steps of its own work (starting the video output is one), and the window waits
    // that long. The picture tour reads this to tell which question the window waited for.
    private static volatile string? _asking;

    public static string? ReadString(IntPtr ctx, string name)
    {
        _asking = name;
        var ptr = mpv_get_property_string(ctx, Utf8(name));
        _asking = null;
        if (ptr == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUTF8(ptr);
        }
        finally
        {
            mpv_free(ptr);
        }
    }

    public static int Set(IntPtr ctx, string name, string value)
    {
        _asking = name;
        var code = mpv_set_property_string(ctx, Utf8(name), Utf8(value));
        _asking = null;
        return code;
    }

    public static int Option(IntPtr ctx, string name, string value)
        => mpv_set_option_string(ctx, Utf8(name), Utf8(value));

    public static int Command(IntPtr ctx, params string[] args)
    {
        if (args.Length == 0)
        {
            return -1;
        }

        // The argument list, not one command string: mpv expands $$ and ${...} in a string, so a file with such a name would not open.
        var list = new IntPtr[args.Length + 1];
        try
        {
            for (var i = 0; i < args.Length; i++)
            {
                list[i] = Marshal.StringToCoTaskMemUTF8(args[i]);
            }

            _asking = args[0];
            var code = mpv_command(ctx, list);
            _asking = null;
            return code;
        }
        finally
        {
            foreach (var argument in list)
            {
                Marshal.FreeCoTaskMem(argument);
            }
        }
    }

    public const int StringFormat = 1;
    public const int EventNone = 0;
    public const int EventStartFile = 6;
    public const int EventEndFile = 7;
    public const int EventFileLoaded = 8;
    public const int EventPlaybackRestart = 21;
    public const int EventPropertyChange = 22;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void WakeupCallback(IntPtr data);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int mpv_observe_property(IntPtr ctx, ulong replyUserdata, byte[] name, int format);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr mpv_wait_event(IntPtr ctx, double timeout);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern void mpv_set_wakeup_callback(IntPtr ctx, WakeupCallback? callback, IntPtr data);

    public static int Observe(IntPtr ctx, ulong replyUserdata, string name, int format)
        => mpv_observe_property(ctx, replyUserdata, Utf8(name), format);

    public static void SetWakeupCallback(IntPtr ctx, WakeupCallback? callback)
        => mpv_set_wakeup_callback(ctx, callback, IntPtr.Zero);

    public static MpvEventView WaitEvent(IntPtr ctx, double timeoutSeconds)
    {
        var ptr = mpv_wait_event(ctx, timeoutSeconds);
        if (ptr == IntPtr.Zero)
        {
            return default;
        }

        var raw = Marshal.PtrToStructure<MpvEventRaw>(ptr);
        return new MpvEventView(raw.EventId, raw.Error, raw.ReplyUserdata, raw.Data);
    }

    public static (int Reason, int Error) ReadEndFile(IntPtr data)
    {
        if (data == IntPtr.Zero)
        {
            return (OpenSignal.NoEnd, 0);
        }

        var end = Marshal.PtrToStructure<MpvEventEndFileRaw>(data);
        return (end.Reason, end.Error);
    }

    public static (string? Name, string? Value) ReadPropertyChange(IntPtr data)
    {
        if (data == IntPtr.Zero)
        {
            return (null, null);
        }

        var property = Marshal.PtrToStructure<MpvEventPropertyRaw>(data);
        var name = property.Name == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(property.Name);
        string? value = null;
        // mpv_event_property.data for MPV_FORMAT_STRING is char**: *(char **)data.
        if (property.Format == StringFormat && property.Data != IntPtr.Zero)
        {
            var text = Marshal.ReadIntPtr(property.Data);
            if (text != IntPtr.Zero)
            {
                value = Marshal.PtrToStringUTF8(text);
            }
        }

        return (name, value);
    }

    public readonly record struct MpvEventView(int Id, int Error, ulong ReplyUserdata, IntPtr Data);

    // libmpv-2 mpv_event: two ints, then uint64, then pointer. 24 bytes on 64-bit.
    [StructLayout(LayoutKind.Sequential)]
    private struct MpvEventRaw
    {
        public int EventId;
        public int Error;
        public ulong ReplyUserdata;
        public IntPtr Data;
    }

    // First two fields of mpv_event_end_file. Later playlist ids are not read.
    [StructLayout(LayoutKind.Sequential)]
    private struct MpvEventEndFileRaw
    {
        public int Reason;
        public int Error;
    }

    // mpv_event_property. For MPV_FORMAT_STRING, Data is char**.
    [StructLayout(LayoutKind.Sequential)]
    private struct MpvEventPropertyRaw
    {
        public IntPtr Name;
        public int Format;
        public IntPtr Data;
    }
}
