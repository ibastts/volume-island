using System;
using System.Runtime.InteropServices;

namespace VolumeIsland
{
    public sealed class VolumeChangedEventArgs : EventArgs
    {
        public float Level { get; private set; }
        public bool IsMuted { get; private set; }

        public VolumeChangedEventArgs(float level, bool isMuted)
        {
            Level = level;
            IsMuted = isMuted;
        }
    }

    public sealed class AudioMonitor : IDisposable
    {
        private IMMDeviceEnumerator _enumerator;
        private IMMDevice _device;
        private IAudioEndpointVolume _endpointVolume;
        private AudioEndpointVolumeCallback _callback;
        private MMNotificationClient _deviceClient;
        private readonly object _lock = new object();

        public event EventHandler<VolumeChangedEventArgs> VolumeChanged;

        public AudioMonitor()
        {
            InitializeEndpoint();
        }

        public void GetCurrentVolume(out float level, out bool muted)
        {
            level = 0f;
            muted = false;
            lock (_lock)
            {
                if (_endpointVolume == null) return;
                try
                {
                    _endpointVolume.GetMasterVolumeLevelScalar(out level);
                    _endpointVolume.GetMute(out muted);
                }
                catch
                {
                    level = 0f;
                    muted = false;
                }
            }
        }

        public void SetMasterVolume(float level)
        {
            lock (_lock)
            {
                if (_endpointVolume == null) return;
                float clamped = Math.Max(0f, Math.Min(1f, level));
                try
                {
                    _endpointVolume.SetMasterVolumeLevelScalar(clamped, Guid.Empty);
                    if (clamped > 0f)
                    {
                        bool muted;
                        _endpointVolume.GetMute(out muted);
                        if (muted) _endpointVolume.SetMute(false, Guid.Empty);
                    }
                }
                catch { }
            }
        }

        public void ToggleMute()
        {
            lock (_lock)
            {
                if (_endpointVolume == null) return;
                try
                {
                    bool muted;
                    _endpointVolume.GetMute(out muted);
                    _endpointVolume.SetMute(!muted, Guid.Empty);
                }
                catch { }
            }
        }

        private void InitializeEndpoint()
        {
            lock (_lock)
            {
                CleanupEndpoint();

                try
                {
                    _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                    if (_deviceClient == null)
                    {
                        _deviceClient = new MMNotificationClient(this);
                        _enumerator.RegisterEndpointNotificationCallback(_deviceClient);
                    }

                    IMMDevice device;
                    int hr = _enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out device);
                    if (hr != 0 || device == null) return;
                    _device = device;

                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    object obj;
                    hr = _device.Activate(ref iid, 23, IntPtr.Zero, out obj);
                    if (hr != 0 || obj == null) return;

                    _endpointVolume = (IAudioEndpointVolume)obj;
                    _callback = new AudioEndpointVolumeCallback(this);
                    _endpointVolume.RegisterControlChangeNotify(_callback);
                }
                catch
                {
                    // Ignore audio device errors if no output device is connected.
                }
            }
        }

        internal void OnDefaultDeviceChanged()
        {
            InitializeEndpoint();
            float level;
            bool muted;
            GetCurrentVolume(out level, out muted);
            var handler = VolumeChanged;
            if (handler != null) handler(this, new VolumeChangedEventArgs(level, muted));
        }

        internal void OnNotify(float level, bool muted)
        {
            var handler = VolumeChanged;
            if (handler != null) handler(this, new VolumeChangedEventArgs(level, muted));
        }

        private void CleanupEndpoint()
        {
            if (_endpointVolume != null && _callback != null)
            {
                try { _endpointVolume.UnregisterControlChangeNotify(_callback); } catch { }
            }
            if (_endpointVolume != null)
            {
                Marshal.ReleaseComObject(_endpointVolume);
                _endpointVolume = null;
            }
            if (_device != null)
            {
                Marshal.ReleaseComObject(_device);
                _device = null;
            }
            _callback = null;
        }

        public void Dispose()
        {
            lock (_lock)
            {
                CleanupEndpoint();
                if (_enumerator != null)
                {
                    if (_deviceClient != null)
                    {
                        try { _enumerator.UnregisterEndpointNotificationCallback(_deviceClient); } catch { }
                    }
                    Marshal.ReleaseComObject(_enumerator);
                    _enumerator = null;
                }
                _deviceClient = null;
            }
        }

        private sealed class AudioEndpointVolumeCallback : IAudioEndpointVolumeCallback
        {
            private readonly AudioMonitor _owner;
            public AudioEndpointVolumeCallback(AudioMonitor owner) { _owner = owner; }

            public int OnNotify(IntPtr pNotifyData)
            {
                var data = (AUDIO_VOLUME_NOTIFICATION_DATA)Marshal.PtrToStructure(pNotifyData, typeof(AUDIO_VOLUME_NOTIFICATION_DATA));
                _owner.OnNotify(data.fMasterVolume, data.bMuted);
                return 0;
            }
        }

        private sealed class MMNotificationClient : IMMNotificationClient
        {
            private readonly AudioMonitor _owner;
            public MMNotificationClient(AudioMonitor owner) { _owner = owner; }

            public void OnDeviceStateChanged(string deviceId, uint newState) { }
            public void OnDeviceAdded(string pwstrDeviceId) { }
            public void OnDeviceRemoved(string deviceId) { }
            public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

            public void OnDefaultDeviceChanged(EDataFlow flow, ERole role, string defaultDeviceId)
            {
                if (flow == EDataFlow.eRender && role == ERole.eMultimedia)
                {
                    _owner.OnDefaultDeviceChanged();
                }
            }
        }

        private enum EDataFlow { eRender = 0, eCapture = 1, eAll = 2 }
        private enum ERole { eConsole = 0, eMultimedia = 1, eCommunications = 2 }

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid fmtid;
            public int pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AUDIO_VOLUME_NOTIFICATION_DATA
        {
            public Guid guidEventContext;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bMuted;
            public float fMasterVolume;
            public uint nChannels;
            public float afChannelVolumes;
        }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumerator { }

        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(EDataFlow dataFlow, uint dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppEndpoint);
            int GetDevice(string pwstrId, out IMMDevice ppDevice);
            int RegisterEndpointNotificationCallback(IMMNotificationClient pClient);
            int UnregisterEndpointNotificationCallback(IMMNotificationClient pClient);
        }

        [Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMNotificationClient
        {
            void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceId, uint newState);
            void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId);
            void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string deviceId);
            void OnDefaultDeviceChanged(EDataFlow flow, ERole role, [MarshalAs(UnmanagedType.LPWStr)] string defaultDeviceId);
            void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, PropertyKey key);
        }

        [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolumeCallback
        {
            [PreserveSig]
            int OnNotify(IntPtr pNotifyData);
        }

        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
            int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback pNotify);
            int GetChannelCount(out uint pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }
    }
}
