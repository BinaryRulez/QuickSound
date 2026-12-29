using System;
using System.Runtime.InteropServices;

namespace QuickSound.Audio
{
    // Windows Core Audio interfaces. Methods that are never called are kept as placeholders:
    // only their position matters.

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        IMMDeviceCollection EnumAudioEndpoints(Flow flow, int stateMask);
        [PreserveSig] int GetDefaultAudioEndpoint(Flow flow, int role, out IMMDevice device);
        IMMDevice GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        int GetCount();
        IMMDevice Item(int index);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object Activate(ref Guid iid, int context, IntPtr parameters);
        IPropertyStore OpenPropertyStore(int access);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetId();
        int GetState();
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        void _GetCount();
        void _GetAt();
        [PreserveSig] int GetValue(ref PropertyKey key, ref PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct PropertyKey
    {
        public Guid Set;
        public int Id;
        public PropertyKey(string set, int id) { Set = new Guid(set); Id = id; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropVariant
    {
        public short Type, Reserved1, Reserved2, Reserved3;
        public IntPtr Value, More;
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        void _RegisterControlChangeNotify();
        void _UnregisterControlChangeNotify();
        void _GetChannelCount();
        void _SetMasterVolumeLevel();
        void SetMasterVolumeLevelScalar(float level, ref Guid context);
        void _GetMasterVolumeLevel();
        float GetMasterVolumeLevelScalar();
        void _SetChannelVolumeLevel();
        void _SetChannelVolumeLevelScalar();
        void _GetChannelVolumeLevel();
        void _GetChannelVolumeLevelScalar();
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [return: MarshalAs(UnmanagedType.Bool)] bool GetMute();
    }

    // ---- Which device is the active one. Not documented by Microsoft, and the same since Windows 7:
    // ---- every program that switches devices relies on it.

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    internal class PolicyConfigClient { }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPolicyConfig
    {
        void _GetMixFormat();
        void _GetDeviceFormat();
        void _ResetDeviceFormat();
        void _SetDeviceFormat();
        void _GetProcessingPeriod();
        void _SetProcessingPeriod();
        void _GetShareMode();
        void _SetShareMode();
        void _GetPropertyValue();
        void _SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    // ---- Volume of each program

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionManager2
    {
        void _GetAudioSessionControl();
        void _GetSimpleAudioVolume();
        IAudioSessionEnumerator GetSessionEnumerator();
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionEnumerator
    {
        int GetCount();
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetSession(int index);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl2
    {
        int GetState();
        void _GetDisplayName();
        void _SetDisplayName();
        void _GetIconPath();
        void _SetIconPath();
        void _GetGroupingParam();
        void _SetGroupingParam();
        void _RegisterAudioSessionNotification();
        void _UnregisterAudioSessionNotification();
        void _GetSessionIdentifier();
        void _GetSessionInstanceIdentifier();
        [PreserveSig] int GetProcessId(out int process);
        [PreserveSig] int IsSystemSoundsSession(); // 0 = yes
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        void SetMasterVolume(float level, ref Guid context);
        float GetMasterVolume();
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [return: MarshalAs(UnmanagedType.Bool)] bool GetMute();
    }

    // ---- Recording and playing

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioClient
    {
        void Initialize(int shareMode, uint flags, long duration, long period, IntPtr format, IntPtr session);
        int GetBufferSize();
        void _GetStreamLatency();
        int GetCurrentPadding();
        void _IsFormatSupported();
        IntPtr GetMixFormat();
        void _GetDevicePeriod();
        void Start();
        void Stop();
        void _Reset();
        void SetEventHandle(IntPtr handle);
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetService(ref Guid iid);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out int frames, out int flags, out long position, out long time);
        void ReleaseBuffer(int frames);
        int GetNextPacketSize();
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioRenderClient
    {
        IntPtr GetBuffer(int frames);
        void ReleaseBuffer(int frames, int flags);
    }

    // ---- What is inside the sound card: used for the microphone boost and for Bluetooth

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDeviceTopology
    {
        int GetConnectorCount();
        IConnector GetConnector(int index);
    }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IConnector
    {
        void _GetType();
        void _GetDataFlow();
        void _ConnectTo();
        void _Disconnect();
        void _IsConnected();
        [PreserveSig] int GetConnectedTo(out IConnector other);
        void _GetConnectorIdConnectedTo();
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetDeviceIdConnectedTo();
    }

    [ComImport, Guid("AE2DE0E4-5BCA-4F2D-AA46-5D13F8FDB3A9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPart
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetName();
        void _GetLocalId();
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetGlobalId();
        void _GetPartType();
        void _GetSubType();
        void _GetControlInterfaceCount();
        void _GetControlInterface();
        [PreserveSig] int EnumPartsIncoming(out IPartsList parts);
        void _EnumPartsOutgoing();
        void _GetTopologyObject();
        [PreserveSig] int Activate(int context, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object control);
    }

    [ComImport, Guid("6DAA848C-5EB0-45CC-AEA5-998A2CDA1FFB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPartsList
    {
        int GetCount();
        IPart GetPart(int index);
    }

    [ComImport, Guid("7FB7B48F-531D-44A2-BCB3-5AD5A134B3DC"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioVolumeLevel
    {
        int GetChannelCount();
        void GetLevelRange(int channel, out float min, out float max, out float step);
        float GetLevel(int channel);
        void _SetLevel();
        void SetLevelUniform(float decibels, ref Guid context);
    }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IKsControl
    {
        [PreserveSig] int KsProperty(ref KsProperty property, int length, IntPtr data, int dataLength, out int returned);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KsProperty
    {
        public Guid Set;
        public int Id, Flags;
    }

    internal static class Com
    {
        public static Guid NoContext = Guid.Empty;
        private const int AllContexts = 23;

        public static IMMDeviceEnumerator Enumerator() => (IMMDeviceEnumerator)new MMDeviceEnumerator();

        public static T Activate<T>(this IMMDevice device)
        {
            var iid = typeof(T).GUID;
            return (T)device.Activate(ref iid, AllContexts, IntPtr.Zero);
        }

        public static T Activate<T>(this IPart part) where T : class
        {
            var iid = typeof(T).GUID;
            return part.Activate(AllContexts, ref iid, out object control) == 0 ? (T)control : null;
        }

        public static T GetService<T>(this IAudioClient client)
        {
            var iid = typeof(T).GUID;
            return (T)client.GetService(ref iid);
        }

        /// <summary>The device in use, or null.</summary>
        public static IMMDevice Default(this IMMDeviceEnumerator enumerator, Flow flow) =>
            enumerator.GetDefaultAudioEndpoint(flow, 0, out var device) == 0 ? device : null;

        public static string ReadText(this IPropertyStore store, PropertyKey key)
        {
            var value = new PropVariant();
            if (store.GetValue(ref key, ref value) != 0) return null;
            const short UnicodeText = 31;
            string text = value.Type == UnicodeText ? Marshal.PtrToStringUni(value.Value) : null;
            PropVariantClear(ref value);
            return text;
        }

        /// <summary>What Windows answers when a device or a program goes away in the middle of a call, or when a driver refuses one.</summary>
        public static bool IsFailure(Exception ex) => ex is COMException || ex is UnauthorizedAccessException || ex is ArgumentException ||
            ex is InvalidCastException || ex is NotImplementedException || ex is System.IO.IOException;

        [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);
    }
}
