using System.Runtime.InteropServices;

namespace Pluperfect.VGMusicEditor.Playback;

/// <summary>Moves an OpenAL device opened on the system's default output onto the new default when the system's changes.</summary>
internal sealed partial class DefaultAudioOutput
{
    private static readonly Lock Gate = new();
    private static bool _asked;
    private static bool _listening;
    private static int _changes;
    private static ReopenDevice? _reopen;
    // Held for as long as OpenAL may call it.
    private static EventProc? _proc;

    private readonly IntPtr _device;
    private int _seen;

    private DefaultAudioOutput(IntPtr device)
    {
        _device = device;
        _seen = Volatile.Read(ref _changes);
    }

    /// <summary>Watches <paramref name="device"/>; null when this OpenAL cannot report a change of default.</summary>
    public static DefaultAudioOutput? Watch(IntPtr device) =>
        device != IntPtr.Zero && Listen(device) ? new DefaultAudioOutput(device) : null;

    /// <summary>Called on the thread that plays through the device: reopens it on the system's default if that changed since the last call.</summary>
    public void Follow()
    {
        int changes = Volatile.Read(ref _changes);
        if (changes == _seen) return;
        _seen = changes;
        _reopen!(_device, IntPtr.Zero, IntPtr.Zero);
    }

    private static bool Listen(IntPtr device)
    {
        lock (Gate)
        {
            if (_asked) return _listening;
            _asked = true;

            if (!alcIsExtensionPresent(device, "ALC_SOFT_system_events") || !alcIsExtensionPresent(device, "ALC_SOFT_reopen_device"))
                return false;

            // Asked of the library rather than written down, since the extensions' header is not part of the package.
            int changed = alcGetEnumValue(device, "ALC_EVENT_TYPE_DEFAULT_DEVICE_CHANGED_SOFT");
            int playback = alcGetEnumValue(device, "ALC_PLAYBACK_DEVICE_SOFT");
            int supported = alcGetEnumValue(device, "ALC_EVENT_SUPPORTED_SOFT");
            if (Proc<EventIsSupported>(device, "alcEventIsSupportedSOFT")(changed, playback) != supported) return false;

            // OpenAL calls this on its own thread, so it only counts the change.
            _proc = (eventType, deviceType, _, _, _, _) =>
            {
                if (eventType == changed && deviceType == playback) Interlocked.Increment(ref _changes);
            };
            Proc<EventCallback>(device, "alcEventCallbackSOFT")(Marshal.GetFunctionPointerForDelegate(_proc), IntPtr.Zero);
            if (!Proc<EventControl>(device, "alcEventControlSOFT")(1, [changed], true)) return false;

            _reopen = Proc<ReopenDevice>(device, "alcReopenDeviceSOFT");
            _listening = true;
            return true;
        }
    }

    private static T Proc<T>(IntPtr device, string name) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(alcGetProcAddress(device, name));

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void EventProc(int eventType, int deviceType, IntPtr device, int length, IntPtr message, IntPtr userParam);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EventIsSupported(int eventType, int deviceType);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void EventCallback(IntPtr callback, IntPtr userParam);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private delegate bool EventControl(int count, int[] events, [MarshalAs(UnmanagedType.U1)] bool enable);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private delegate bool ReopenDevice(IntPtr device, IntPtr name, IntPtr attributes);

    private const string Lib = "openal";

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool alcIsExtensionPresent(IntPtr device, string name);

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int alcGetEnumValue(IntPtr device, string name);

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr alcGetProcAddress(IntPtr device, string name);
}
