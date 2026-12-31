using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Control;

namespace VolumeIsland
{
    public sealed class MediaState
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string SourceLabel { get; set; }
        public bool IsPlaying { get; set; }
        public bool HasSession { get; set; }
    }

    internal sealed class MediaController
    {
        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private int _selectedIndex;

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        private const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        private const byte VK_MEDIA_PREV_TRACK = 0xB1;
        private const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        public async Task<MediaState> GetStateAsync()
        {
            var fallback = new MediaState
            {
                Title = "Nenhuma mídia ativa",
                Subtitle = "YouTube, Square ou player",
                SourceLabel = "Global",
                IsPlaying = false,
                HasSession = false
            };

            try
            {
                if (_manager == null)
                    _manager = await AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());

                if (_manager == null) return fallback;

                var sessions = _manager.GetSessions();
                if (sessions == null || sessions.Count == 0) return fallback;

                if (_selectedIndex >= sessions.Count) _selectedIndex = 0;
                var active = _manager.GetCurrentSession();
                var session = _selectedIndex == 0 && active != null ? active : sessions[_selectedIndex];
                if (session == null) session = sessions[0];

                var props = await AwaitOp(session.TryGetMediaPropertiesAsync());
                var playback = session.GetPlaybackInfo();

                string title = props != null && !string.IsNullOrWhiteSpace(props.Title)
                    ? props.Title
                    : FormatAppName(session.SourceAppUserModelId);
                string artist = props != null ? (props.Artist ?? string.Empty) : string.Empty;
                string src = FormatAppName(session.SourceAppUserModelId);

                return new MediaState
                {
                    Title = title,
                    Subtitle = string.IsNullOrWhiteSpace(artist) ? src : artist + " · " + src,
                    SourceLabel = src,
                    IsPlaying = playback != null && playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    HasSession = true
                };
            }
            catch
            {
                return fallback;
            }
        }

        public async Task TogglePlayPauseAsync()
        {
            var session = await GetTargetSessionAsync();
            if (session != null)
            {
                try { await AwaitOp(session.TryTogglePlayPauseAsync()); return; }
                catch { }
            }
            SendMediaKey(VK_MEDIA_PLAY_PAUSE);
        }

        public async Task NextAsync()
        {
            var session = await GetTargetSessionAsync();
            if (session != null)
            {
                try { await AwaitOp(session.TrySkipNextAsync()); return; }
                catch { }
            }
            SendMediaKey(VK_MEDIA_NEXT_TRACK);
        }

        public async Task PreviousAsync()
        {
            var session = await GetTargetSessionAsync();
            if (session != null)
            {
                try { await AwaitOp(session.TrySkipPreviousAsync()); return; }
                catch { }
            }
            SendMediaKey(VK_MEDIA_PREV_TRACK);
        }

        public void CycleSource()
        {
            try
            {
                if (_manager == null) return;
                var sessions = _manager.GetSessions();
                if (sessions != null && sessions.Count > 1)
                    _selectedIndex = (_selectedIndex + 1) % sessions.Count;
            }
            catch { }
        }

        private async Task<GlobalSystemMediaTransportControlsSession> GetTargetSessionAsync()
        {
            try
            {
                if (_manager == null)
                    _manager = await AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                if (_manager == null) return null;

                var sessions = _manager.GetSessions();
                if (sessions == null || sessions.Count == 0) return null;
                if (_selectedIndex >= sessions.Count) _selectedIndex = 0;

                var active = _manager.GetCurrentSession();
                return _selectedIndex == 0 && active != null ? active : sessions[_selectedIndex];
            }
            catch
            {
                return null;
            }
        }

        private static Task<T> AwaitOp<T>(IAsyncOperation<T> op)
        {
            var tcs = new TaskCompletionSource<T>();
            op.Completed = delegate(IAsyncOperation<T> info, AsyncStatus status)
            {
                if (status == AsyncStatus.Completed)
                    tcs.TrySetResult(info.GetResults());
                else if (status == AsyncStatus.Canceled)
                    tcs.TrySetCanceled();
                else
                    tcs.TrySetException(info.ErrorCode ?? new Exception("WinRT async error"));
            };
            return tcs.Task;
        }

        private static string FormatAppName(string appId)
        {
            if (string.IsNullOrWhiteSpace(appId)) return "Mídia";
            string lower = appId.ToLowerInvariant();
            if (lower.Contains("chrome")) return "Chrome";
            if (lower.Contains("msedge")) return "Edge";
            if (lower.Contains("brave")) return "Brave";
            if (lower.Contains("firefox")) return "Firefox";
            if (lower.Contains("spotify")) return "Spotify";
            if (lower.Contains("square")) return "Square";
            string file = Path.GetFileNameWithoutExtension(appId);
            if (string.IsNullOrWhiteSpace(file)) return "Mídia";
            return char.ToUpper(file[0]) + file.Substring(1);
        }

        private static void SendMediaKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }
    }
}
