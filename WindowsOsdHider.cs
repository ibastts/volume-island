using System;
using System.Runtime.InteropServices;
using System.Text;

namespace VolumeIsland
{
    public static class WindowsOsdHider
    {
        private const int SW_HIDE = 0;
        private const int SW_MINIMIZE = 6;
        private const uint EVENT_OBJECT_SHOW = 0x8002;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

        private delegate void WinEventDelegate(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime);

        private static WinEventDelegate _hookDelegate;
        private static IntPtr _hookHandle;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin,
            uint eventMax,
            IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc,
            uint idProcess,
            uint idThread,
            uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public static void StartHook()
        {
            HideDefaultVolumeOsd();
            if (_hookHandle != IntPtr.Zero) return;

            _hookDelegate = OnWinEvent;
            _hookHandle = SetWinEventHook(
                EVENT_OBJECT_SHOW,
                EVENT_OBJECT_SHOW,
                IntPtr.Zero,
                _hookDelegate,
                0,
                0,
                WINEVENT_OUTOFCONTEXT);
        }

        public static void StopHook()
        {
            if (_hookHandle != IntPtr.Zero)
            {
                UnhookWinEvent(_hookHandle);
                _hookHandle = IntPtr.Zero;
            }
            _hookDelegate = null;
        }

        private static void OnWinEvent(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime)
        {
            if (hwnd == IntPtr.Zero || idObject != 0) return;

            var cls = new StringBuilder(64);
            GetClassName(hwnd, cls, cls.Capacity);
            if (cls.ToString() != "NativeHWNDHost") return;

            TryHideIfVolumeOsd(hwnd);
        }

        public static void HideDefaultVolumeOsd()
        {
            IntPtr hwnd = IntPtr.Zero;
            while ((hwnd = FindWindowEx(IntPtr.Zero, hwnd, "NativeHWNDHost", null)) != IntPtr.Zero)
            {
                TryHideIfVolumeOsd(hwnd);
            }
        }

        private static void TryHideIfVolumeOsd(IntPtr hwnd)
        {
            IntPtr child = FindWindowEx(hwnd, IntPtr.Zero, "DirectUIHWND", null);
            if (child == IntPtr.Zero) return;

            var title = new StringBuilder(64);
            GetWindowText(hwnd, title, title.Capacity);
            if (title.Length > 0) return;

            RECT rect;
            if (!GetWindowRect(hwnd, out rect)) return;

            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;

            // Windows 10 volume/media OSD sits at top-left and expands up to ~700px wide when media controls are visible.
            if (rect.Left >= -20 && rect.Left < 300 && rect.Top >= -20 && rect.Top < 300 && width > 30 && width < 1200 && height > 30 && height < 320)
            {
                if (IsWindowVisible(hwnd))
                {
                    ShowWindow(hwnd, SW_MINIMIZE);
                    ShowWindow(hwnd, SW_HIDE);
                }
            }
        }
    }
}
