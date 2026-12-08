using System;
using System.Runtime.InteropServices;

namespace AuroraDock
{
    internal interface IVolumeController : IDisposable
    {
        void Read(out double volume, out bool muted);
        void SetVolume(double volume);
        void SetMuted(bool muted);
    }

    internal sealed class SystemVolume : IVolumeController
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, uint state, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr callback);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr callback);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            [PreserveSig] int Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
            [PreserveSig] int OpenPropertyStore(uint access, out IntPtr store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out uint state);
        }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr callback);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr callback);
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
            [PreserveSig] int GetMasterVolumeLevel(out float level);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
            [PreserveSig] int GetVolumeStepInfo(out uint step, out uint count);
            [PreserveSig] int VolumeStepUp(ref Guid context);
            [PreserveSig] int VolumeStepDown(ref Guid context);
            [PreserveSig] int QueryHardwareSupport(out uint mask);
            [PreserveSig] int GetVolumeRange(out float minimum, out float maximum, out float increment);
        }
        IDeviceEnumerator enumerator;
        IEndpointVolume endpoint;
        string deviceId;
        Guid eventContext = Guid.NewGuid();
        static void Release(object value) { if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value); }
        void EnsureEndpoint()
        {
            if (enumerator == null) enumerator = (IDeviceEnumerator)new DeviceEnumerator();
            IDevice device;
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(0, 0, out device));
            try
            {
                string id; Marshal.ThrowExceptionForHR(device.GetId(out id));
                if (endpoint != null && id == deviceId) return;
                Guid iid = typeof(IEndpointVolume).GUID; object activated;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, IntPtr.Zero, out activated));
                var next = (IEndpointVolume)activated;
                Release(endpoint); endpoint = next; deviceId = id;
            }
            finally { Release(device); }
        }
        public void Read(out double volume, out bool muted)
        {
            EnsureEndpoint(); float scalar;
            Marshal.ThrowExceptionForHR(endpoint.GetMasterVolumeLevelScalar(out scalar));
            Marshal.ThrowExceptionForHR(endpoint.GetMute(out muted)); volume = scalar * 100;
        }
        public void SetVolume(double volume)
        {
            EnsureEndpoint();
            Marshal.ThrowExceptionForHR(endpoint.SetMasterVolumeLevelScalar((float)(Math.Max(0, Math.Min(100, volume)) / 100), ref eventContext));
        }
        public void SetMuted(bool muted) { EnsureEndpoint(); Marshal.ThrowExceptionForHR(endpoint.SetMute(muted, ref eventContext)); }
        public void Dispose() { Release(endpoint); endpoint = null; deviceId = null; Release(enumerator); enumerator = null; }
    }
}
