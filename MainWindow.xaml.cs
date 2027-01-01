using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace VolumeIsland
{
    public partial class MainWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const string RegistryRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegistryName = "VolumeIsland";

        private AudioMonitor _audioMonitor;
        private DispatcherTimer _hideTimer;
        private DispatcherTimer _osdSuppressTimer;
        private NotifyIcon _trayIcon;
        private TrayMenuWindow _menuWindow;
        private Element _mode = Element.Auto;
        private int _sampleVersion;
        private const int MenuHotkey = 1;
        private HwndSource _source;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        private bool _isVisible;
        private bool _initialized;
        private int _lastVolume = -1;
        private bool _lastMuted;
        private string _positionMode = "TopLeft";

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private void EnsureTopmost()
        {
            if (_source == null || _source.Handle == IntPtr.Zero) return;
            // Re-assert HWND_TOPMOST so VolumeIsland appears above borderless/fullscreen-windowed games.
            SetWindowPos(_source.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);
        }

        public MainWindow(bool preview = false)
        {
            InitializeComponent();
            if (preview)
                Loaded += OnPreviewLoaded;
            else
                Loaded += OnWindowLoaded;
            Closing += OnWindowClosing;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        private async void OnPreviewLoaded(object sender, RoutedEventArgs e)
        {
            // No audio callbacks, shell hooks or tray icon in the standalone demo.
            PositionWindow();
            AnimateShow();
            foreach (Element element in new[] { Element.Water, Element.Wind, Element.Fire, Element.Lightning,
                                                Element.Earth, Element.Light, Element.Dark,
                                                Element.Aurora, Element.Sakura, Element.Cosmos,
                                                Element.Dunes, Element.Grove, Element.Lighthouse })
            foreach (int level in new[] { 72, 43 })
            {
                Gauge.Theme = element;
                ApplyVolumeVisuals(level, level == 0, true);
                AnimatePulse();
                await System.Threading.Tasks.Task.Delay(950);
            }
            AnimateHide();
            await System.Threading.Tasks.Task.Delay(310);
            System.Windows.Application.Current.Shutdown();
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            PositionWindow();
            SetupTrayIcon();
            _source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            _source.AddHook(MenuMessage);
            // Ctrl+Alt+F12 with MOD_NOREPEAT. Relaunching the app also opens this menu.
            RegisterHotKey(_source.Handle, MenuHotkey, 0x4003, (uint)Keys.F12);

            WindowsOsdHider.StartHook();

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
            _hideTimer.Tick += (s, args) =>
            {
                _hideTimer.Stop();
                AnimateHide();
            };

            _osdSuppressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _osdSuppressTimer.Tick += (s, args) => WindowsOsdHider.HideDefaultVolumeOsd();

            _audioMonitor = new AudioMonitor();
            _audioMonitor.VolumeChanged += OnVolumeChanged;

            float level;
            bool muted;
            _audioMonitor.GetCurrentVolume(out level, out muted);
            _lastVolume = (int)Math.Round(level * 100f);
            _lastMuted = muted;
            ApplyVolumeVisuals(_lastVolume, _lastMuted, animateBar: false);
            _initialized = true;
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _initialized = false;
            _sampleVersion++;
            if (_source != null)
            {
                UnregisterHotKey(_source.Handle, MenuHotkey);
                _source.RemoveHook(MenuMessage);
            }
            WindowsOsdHider.StopHook();
            if (_hideTimer != null) _hideTimer.Stop();
            if (_osdSuppressTimer != null) _osdSuppressTimer.Stop();
            if (_audioMonitor != null) _audioMonitor.Dispose();
            if (_menuWindow != null) _menuWindow.Close();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                if (_trayIcon.ContextMenuStrip != null) _trayIcon.ContextMenuStrip.Dispose();
                _trayIcon.Dispose();
            }
        }

        private void PositionWindow()
        {
            Rect area = SystemParameters.WorkArea;
            Left = _positionMode == "TopLeft" ? area.Left + 5 : area.Left + (area.Width - Width) / 2;
            switch (_positionMode)
            {
                case "Bottom":
                    Top = area.Bottom - Height - 5;
                    break;
                case "BelowSquare":
                    Top = area.Top + 58;
                    break;
                default:
                    Top = area.Top + 5;
                    break;
            }
        }

        private void OnVolumeChanged(object sender, VolumeChangedEventArgs e)
        {
            if (!_initialized) return;

            int percent = (int)Math.Round(e.Level * 100f);
            bool muted = e.IsMuted;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_initialized) return;
                WindowsOsdHider.HideDefaultVolumeOsd();
                _osdSuppressTimer.Start();

                bool changed = percent != _lastVolume || muted != _lastMuted;
                _lastVolume = percent;
                _lastMuted = muted;

                if (!_isVisible)
                {
                    PositionWindow();
                    SelectTheme();
                    AnimateShow();
                }
                else if (changed)
                {
                    AnimatePulse();
                }

                ApplyVolumeVisuals(percent, muted, animateBar: true);

                _hideTimer.Stop();
                _hideTimer.Start();
            }));
        }

        private void ApplyVolumeVisuals(int percent, bool muted, bool animateBar)
        {
            int level = muted ? 0 : Math.Max(0, Math.Min(100, percent));
            VolumeText.Text = level.ToString();
            VolumeText.Opacity = SpeakerBase.Opacity = level > 0 ? 1 : 0.7;
            Wave1.Visibility = level > 0 ? Visibility.Visible : Visibility.Collapsed;
            Wave2.Visibility = level >= 50 ? Visibility.Visible : Visibility.Collapsed;
            MuteCross.Visibility = muted ? Visibility.Visible : Visibility.Collapsed;
            Gauge.SetLevel(level / 100.0, animateBar);
        }

        // Reuse frozen timelines. Starting from the current value also handles
        // a new key press while the pill is still fading out.
        private static DoubleAnimationUsingKeyFrames Settle(double peak, double rest, int rise, int total)
        {
            var animation = new DoubleAnimationUsingKeyFrames();
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(peak, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(rise)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(rest, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(total)),
                new SineEase { EasingMode = EasingMode.EaseInOut }));
            animation.Freeze();
            return animation;
        }

        private static readonly DoubleAnimationUsingKeyFrames Pop = Settle(1.055, 1, 230, 465);
        private static readonly DoubleAnimationUsingKeyFrames Lift = Settle(-3, 0, 235, 460);
        private static readonly DoubleAnimationUsingKeyFrames IconPulse = Settle(1.105, 1, 74, 210);
        private static readonly DoubleAnimationUsingKeyFrames TextPulse = Settle(1.055, 1, 70, 190);
        private readonly System.Diagnostics.Stopwatch _pulseClock = new System.Diagnostics.Stopwatch();

        private static void Scale(ScaleTransform target, DoubleAnimationBase animation)
        {
            target.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
            target.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
        }

        private void AnimateShow()
        {
            EnsureTopmost();
            if (_isVisible) return;
            _isVisible = true;
            _pulseClock.Reset();
            if (!SystemParameters.ClientAreaAnimation)
            {
                SetPillState(true);
                return;
            }
            IslandPill.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(125))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            Scale(PillScale, Pop);
            // Only reveal from the bottom after a full dismissal. On a quick
            // return the current animation value is the new starting point.
            var reveal = new DoubleAnimation(1, TimeSpan.FromMilliseconds(390))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            if (IslandPill.Opacity < 0.01) reveal.From = 0.045;
            Gauge.BeginAnimation(WaterGauge.RevealProperty, reveal);
            PillTranslate.BeginAnimation(TranslateTransform.YProperty, Lift);
        }

        private void AnimatePulse()
        {
            EnsureTopmost();
            if (!SystemParameters.ClientAreaAnimation) return;
            // One pulse per burst. The number and fill still track every event.
            bool burst = _pulseClock.IsRunning && _pulseClock.ElapsedMilliseconds < 135;
            _pulseClock.Restart();
            if (burst) return;
            Scale(IconScale, IconPulse);
            Scale(TextScale, TextPulse);
        }

        private void AnimateHide()
        {
            _isVisible = false;
            if (_osdSuppressTimer != null) _osdSuppressTimer.Stop();
            if (!SystemParameters.ClientAreaAnimation)
            {
                SetPillState(false);
                return;
            }
            var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
            var duration = TimeSpan.FromMilliseconds(245);
            IslandPill.BeginAnimation(OpacityProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
            Gauge.BeginAnimation(WaterGauge.RevealProperty, new DoubleAnimation(0.045, duration) { EasingFunction = ease });
            Scale(PillScale, new DoubleAnimation(0.62, duration) { EasingFunction = ease });
            PillTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(29, duration) { EasingFunction = ease });
        }

        private void SetPillState(bool visible)
        {
            IslandPill.BeginAnimation(OpacityProperty, null);
            PillTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            Gauge.BeginAnimation(WaterGauge.RevealProperty, null);
            Scale(PillScale, null);
            Scale(IconScale, null);
            Scale(TextScale, null);
            IslandPill.Opacity = visible ? 1 : 0;
            PillScale.ScaleX = PillScale.ScaleY = 1;
            PillTranslate.Y = 0;
        }

        private void ShowCurrentVolume()
        {
            float level;
            bool muted;
            _audioMonitor.GetCurrentVolume(out level, out muted);
            PositionWindow();
            SelectTheme();
            AnimateShow();
            ApplyVolumeVisuals((int)Math.Round(level * 100f), muted, true);
            _hideTimer.Stop();
            _hideTimer.Start();
        }

        private async void SelectTheme()
        {
            int version = ++_sampleVersion;
            if (_mode != Element.Auto)
            {
                Gauge.Theme = _mode;
                return;
            }

            // Never block the audio callback or the UI waiting for the display driver.
            Element selected;
            try { selected = await System.Threading.Tasks.Task.Run(() => ScreenTheme.Sample()); }
            catch (Exception) { selected = Element.Water; }
            if (version == _sampleVersion && _initialized) Gauge.Theme = selected;
        }

        private IntPtr MenuMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0312 && wParam.ToInt32() == MenuHotkey)
            {
                ShowMenu();
                handled = true;
            }
            return IntPtr.Zero;
        }

        internal void ShowMenu()
        {
            if (!_initialized || _menuWindow == null) return;
            if (_menuWindow.IsMenuOpen)
            {
                _menuWindow.CloseMenu();
                return;
            }
            _menuWindow.OpenAt(
                System.Windows.Forms.Cursor.Position,
                _mode,
                _positionMode,
                IsStartupEnabled(),
                _trayIcon != null && _trayIcon.Visible);
        }

        private void SetupTrayIcon()
        {
            _menuWindow = new TrayMenuWindow();
            _menuWindow.ThemeSelected += mode =>
            {
                _mode = mode;
                ShowCurrentVolume();
            };
            _menuWindow.PositionSelected += pos =>
            {
                _positionMode = pos;
                ShowCurrentVolume();
            };
            _menuWindow.TestRequested += () => ShowCurrentVolume();
            _menuWindow.StartupToggled += enable => SetStartup(enable);
            _menuWindow.ShowTrayToggled += visible =>
            {
                if (_trayIcon != null) _trayIcon.Visible = visible;
            };
            _menuWindow.ExitRequested += () => System.Windows.Application.Current.Shutdown();

            _trayIcon = new NotifyIcon
            {
                Icon = LoadTrayIcon(),
                Text = "VolumeIsland",
                Visible = true
            };
            _trayIcon.MouseUp += (s, e) =>
            {
                if (e.Button != MouseButtons.Left && e.Button != MouseButtons.Right) return;
                if (Math.Abs(Environment.TickCount - _menuWindow.LastOutsideCloseTick) < 260) return;
                ShowMenu();
            };
        }

        private static System.Drawing.Icon LoadTrayIcon()
        {
            // Load the embedded multi-size .ico at the exact tray size so it stays sharp at any DPI.
            try
            {
                var info = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/VolumeIsland.ico"));
                if (info != null)
                {
                    using (var stream = info.Stream)
                        return new System.Drawing.Icon(stream, SystemInformation.SmallIconSize);
                }
            }
            catch { }
            return CreateMinimalWhiteIcon();
        }

        private static System.Drawing.Icon CreateMinimalWhiteIcon()
        {
            using (var bmp = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                using (var brush = new SolidBrush(System.Drawing.Color.White))
                {
                    g.FillRectangle(brush, 2, 6, 4, 4);
                    g.FillPolygon(brush, new[]
                    {
                        new System.Drawing.Point(5, 6),
                        new System.Drawing.Point(10, 2),
                        new System.Drawing.Point(10, 14),
                        new System.Drawing.Point(5, 10)
                    });
                }
                using (var pen = new System.Drawing.Pen(System.Drawing.Color.White, 1.5f))
                {
                    g.DrawArc(pen, 10, 5, 4, 6, -60, 120);
                }
                return System.Drawing.Icon.FromHandle(bmp.GetHicon());
            }
        }

        private static bool IsStartupEnabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, false))
            {
                return key != null && key.GetValue(AppRegistryName) != null;
            }
        }

        private static void SetStartup(bool enable)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, true))
            {
                if (key == null) return;
                if (enable)
                {
                    string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                    key.SetValue(AppRegistryName, "\"" + exePath + "\"");
                }
                else
                {
                    key.DeleteValue(AppRegistryName, false);
                }
            }
        }
    }
}
