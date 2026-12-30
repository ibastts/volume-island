using System;
using System.Runtime.InteropServices;
using System.Text;

namespace VolumeIsland
{
    public static class WindowsOsdHider
    {
        private const int SW_HIDE = 0;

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

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public static void HideDefaultVolumeOsd()
        {
            IntPtr hwnd = IntPtr.Zero;
            while ((hwnd = FindWindowEx(IntPtr.Zero, hwnd, "NativeHWNDHost", string.Empty)) != IntPtr.Zero)
            {
                IntPtr child = FindWindowEx(hwnd, IntPtr.Zero, "DirectUIHWND", null);
                if (child == IntPtr.Zero) continue;

                var title = new StringBuilder(64);
                GetWindowText(hwnd, title, title.Capacity);
                if (title.Length > 0) continue;

                RECT rect;
                if (GetWindowRect(hwnd, out rect))
                {
                    int width = rect.Right - rect.Left;
                    int height = rect.Bottom - rect.Top;
                    // Windows 10 volume/media OSD sits at top-left and is compact.
                    if (rect.Left >= 0 && rect.Left < 180 && rect.Top >= 0 && rect.Top < 180 && width > 50 && width < 500 && height > 50 && height < 220)
                    {
                        if (IsWindowVisible(hwnd))
                        {
                            ShowWindow(hwnd, SW_HIDE);
                        }
                    }
                }
            }
        }
    }
}
