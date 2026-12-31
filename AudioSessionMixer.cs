using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VolumeIsland
{
    public sealed class AppAudioSession
    {
        public string Key { get; set; }
        public int ProcessId { get; set; }
        public string DisplayName { get; set; }
        public float Volume { get; set; }
        public bool IsMuted { get; set; }
        public ImageSource Icon { get; set; }
        internal ISimpleAudioVolume SimpleVolume { get; set; }
    }

    internal static class AudioSessionMixer
    {
        private static readonly Guid IID_IAudioSessionManager2 = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
        private static readonly Dictionary<int, ImageSource> IconCache = new Dictionary<int, ImageSource>();

        public static List<AppAudioSession> GetActiveSessions()
        {
            var result = new List<AppAudioSession>();
            var seenPids = new Dictionary<int, AppAudioSession>();
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioSessionManager2 manager = null;
            IAudioSessionEnumerator sessionEnum = null;

            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device == null)
                    return result;

                Guid iid = IID_IAudioSessionManager2;
                object mgrObj;
                if (device.Activate(ref iid, 23, IntPtr.Zero, out mgrObj) != 0 || mgrObj == null)
                    return result;

                manager = (IAudioSessionManager2)mgrObj;
                if (manager.GetSessionEnumerator(out sessionEnum) != 0 || sessionEnum == null)
                    return result;

                int count;
                if (sessionEnum.GetCount(out count) != 0) return result;

                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl = null;
                    try
                    {
                        if (sessionEnum.GetSession(i, out ctrl) != 0 || ctrl == null) continue;

                        int state;
                        if (ctrl.GetState(out state) != 0 || state == 2) // 2 = AudioSessionStateExpired
                        {
                            Marshal.ReleaseComObject(ctrl);
                            continue;
                        }

                        var ctrl2 = ctrl as IAudioSessionControl2;
                        if (ctrl2 == null)
                        {
                            Marshal.ReleaseComObject(ctrl);
                            continue;
                        }

                        uint pid;
                        ctrl2.GetProcessId(out pid);
                        if (pid == 0 || ctrl2.IsSystemSoundsSession() == 0)
                        {
                            Marshal.ReleaseComObject(ctrl);
                            continue;
                        }

                        var simple = ctrl as ISimpleAudioVolume;
                        if (simple == null)
                        {
                            Marshal.ReleaseComObject(ctrl);
                            continue;
                        }

                        float vol;
                        bool muted;
                        simple.GetMasterVolume(out vol);
                        simple.GetMute(out muted);

                        int intPid = (int)pid;
                        if (seenPids.ContainsKey(intPid))
                        {
                            // Keep one clean row per process (prefer active state=1).
                            if (state == 1)
                            {
                                Marshal.ReleaseComObject(seenPids[intPid].SimpleVolume);
                                seenPids[intPid].SimpleVolume = simple;
                                seenPids[intPid].Volume = vol;
                                seenPids[intPid].IsMuted = muted;
                            }
                            else
                            {
                                Marshal.ReleaseComObject(ctrl);
                            }
                            continue;
                        }

                        string name = ResolveProcessName(intPid, ctrl);
                        var session = new AppAudioSession
                        {
                            Key = intPid.ToString(),
                            ProcessId = intPid,
                            DisplayName = name,
                            Volume = vol,
                            IsMuted = muted,
                            Icon = GetProcessIcon(intPid),
                            SimpleVolume = simple
                        };
                        seenPids[intPid] = session;
                        result.Add(session);
                    }
                    catch
                    {
                        if (ctrl != null) try { Marshal.ReleaseComObject(ctrl); } catch { }
                    }
                }
            }
            catch
            {
                // Ignore transient COM device errors.
            }
            finally
            {
                if (sessionEnum != null) try { Marshal.ReleaseComObject(sessionEnum); } catch { }
                if (manager != null) try { Marshal.ReleaseComObject(manager); } catch { }
                if (device != null) try { Marshal.ReleaseComObject(device); } catch { }
                if (enumerator != null) try { Marshal.ReleaseComObject(enumerator); } catch { }
            }

            result.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        public static void ReleaseSessions(IEnumerable<AppAudioSession> sessions)
        {
            if (sessions == null) return;
            foreach (var s in sessions)
            {
                if (s.SimpleVolume != null)
                {
                    try { Marshal.ReleaseComObject(s.SimpleVolume); } catch { }
                    s.SimpleVolume = null;
                }
            }
        }

        public static void SetVolume(AppAudioSession session, float level)
        {
            if (session == null || session.SimpleVolume == null) return;
            float clamped = Math.Max(0f, Math.Min(1f, level));
            try
            {
                Guid ctx = Guid.Empty;
                session.SimpleVolume.SetMasterVolume(clamped, ref ctx);
                session.Volume = clamped;
                if (clamped > 0f && session.IsMuted)
                {
                    session.SimpleVolume.SetMute(false, ref ctx);
                    session.IsMuted = false;
                }
            }
            catch { }
        }

        public static void ToggleMute(AppAudioSession session)
        {
            if (session == null || session.SimpleVolume == null) return;
            try
            {
                Guid ctx = Guid.Empty;
                bool next = !session.IsMuted;
                session.SimpleVolume.SetMute(next, ref ctx);
                session.IsMuted = next;
            }
            catch { }
        }

        private static string ResolveProcessName(int pid, IAudioSessionControl ctrl)
        {
            try
            {
                using (var proc = Process.GetProcessById(pid))
                {
                    string n = proc.ProcessName;
                    if (string.Equals(n, "chrome", StringComparison.OrdinalIgnoreCase)) return "Chrome";
                    if (string.Equals(n, "msedge", StringComparison.OrdinalIgnoreCase)) return "Edge";
                    if (string.Equals(n, "brave", StringComparison.OrdinalIgnoreCase)) return "Brave";
                    if (string.Equals(n, "firefox", StringComparison.OrdinalIgnoreCase)) return "Firefox";
                    if (string.Equals(n, "SquarePC", StringComparison.OrdinalIgnoreCase)) return "Square";
                    if (!string.IsNullOrWhiteSpace(n))
                        return char.ToUpper(n[0]) + n.Substring(1);
                }
            }
            catch { }

            try
            {
                string disp;
                if (ctrl.GetDisplayName(out disp) == 0 && !string.IsNullOrWhiteSpace(disp))
                    return disp;
            }
            catch { }

            return "App " + pid;
        }

        private static ImageSource GetProcessIcon(int pid)
        {
            ImageSource cached;
            if (IconCache.TryGetValue(pid, out cached)) return cached;

            try
            {
                using (var proc = Process.GetProcessById(pid))
                {
                    string path = proc.MainModule != null ? proc.MainModule.FileName : null;
                    if (!string.IsNullOrEmpty(path))
                    {
                        using (Icon ico = Icon.ExtractAssociatedIcon(path))
                        {
                            if (ico != null)
                            {
                                var src = Imaging.CreateBitmapSourceFromHIcon(
                                    ico.Handle,
                                    Int32Rect.Empty,
                                    BitmapSizeOptions.FromWidthAndHeight(16, 16));
                                src.Freeze();
                                IconCache[pid] = src;
                                return src;
                            }
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumerator { }

        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionManager2
        {
            int GetAudioSessionControl(ref Guid AudioSessionGuid, uint StreamFlags, out IAudioSessionControl SessionControl);
            int GetSimpleAudioVolume(ref Guid AudioSessionGuid, uint StreamFlags, out ISimpleAudioVolume AudioVolume);
            int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
        }

        [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionEnumerator
        {
            int GetCount(out int SessionCount);
            int GetSession(int SessionCount, out IAudioSessionControl Session);
        }

        [Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionControl
        {
            int GetState(out int pRetVal);
            int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        }

        [Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionControl2
        {
            int GetState(out int pRetVal);
            int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            int GetGroupingParam(out Guid pRetVal);
            int SetGroupingParam(ref Guid Override, ref Guid EventContext);
            int RegisterAudioSessionNotification(IntPtr NewNotifications);
            int UnregisterAudioSessionNotification(IntPtr NewNotifications);
            int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int GetProcessId(out uint pRetVal);
            [PreserveSig]
            int IsSystemSoundsSession();
        }
    }

    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        int SetMasterVolume(float fLevel, ref Guid EventContext);
        int GetMasterVolume(out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid EventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }
}
