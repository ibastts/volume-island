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
using MediaColor = System.Windows.Media.Color;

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
        private bool _isVisible;
        private bool _initialized;
        private int _lastVolume = -1;
        private bool _lastMuted;
        private string _positionMode = "BelowSquare"; // BelowSquare | Top | Bottom

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        public MainWindow()
        {
            InitializeComponent();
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

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            PositionWindow();
            SetupTrayIcon();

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
            WindowsOsdHider.StopHook();
            if (_hideTimer != null) _hideTimer.Stop();
            if (_osdSuppressTimer != null) _osdSuppressTimer.Stop();
            if (_audioMonitor != null) _audioMonitor.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
        }

        private void PositionWindow()
        {
            double screenWidth = SystemParameters.PrimaryScreenWidth;
            double screenHeight = SystemParameters.PrimaryScreenHeight;
            Left = (screenWidth - Width) / 2.0;

            switch (_positionMode)
            {
                case "Top":
                    Top = 8;
                    break;
                case "Bottom":
                    Top = screenHeight - Height - 58;
                    break;
                default: // BelowSquare
                    Top = 54;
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
                WindowsOsdHider.HideDefaultVolumeOsd();
                _osdSuppressTimer.Start();

                bool changed = percent != _lastVolume || muted != _lastMuted;
                _lastVolume = percent;
                _lastMuted = muted;

                if (!_isVisible)
                {
                    PositionWindow();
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
            VolumeText.Text = muted ? "0" : percent.ToString();

            // Update speaker icon state
            if (muted || percent == 0)
            {
                Wave1.Visibility = Visibility.Collapsed;
                Wave2.Visibility = Visibility.Collapsed;
                MuteCross.Visibility = muted ? Visibility.Visible : Visibility.Collapsed;
                SpeakerBase.Fill = new SolidColorBrush(MediaColor.FromArgb(0xB3, 0xFF, 0xFF, 0xFF));
                VolumeText.Foreground = new SolidColorBrush(MediaColor.FromArgb(0xB3, 0xFF, 0xFF, 0xFF));
                ProgressFill.Background = new SolidColorBrush(MediaColor.FromArgb(0x70, 0xFF, 0xFF, 0xFF));
            }
            else
            {
                MuteCross.Visibility = Visibility.Collapsed;
                Wave1.Visibility = Visibility.Visible;
                Wave2.Visibility = percent >= 50 ? Visibility.Visible : Visibility.Collapsed;
                SpeakerBase.Fill = System.Windows.Media.Brushes.White;
                VolumeText.Foreground = System.Windows.Media.Brushes.White;
                ProgressFill.Background = System.Windows.Media.Brushes.White;
            }

            double trackWidth = ProgressTrack.ActualWidth > 0 ? ProgressTrack.ActualWidth : 154.0;
            double targetWidth = muted ? 0.0 : trackWidth * Math.Max(0, Math.Min(100, percent)) / 100.0;

            if (animateBar)
            {
                var widthAnim = new DoubleAnimation(targetWidth, TimeSpan.FromMilliseconds(140))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                ProgressFill.BeginAnimation(WidthProperty, widthAnim);
            }
            else
            {
                ProgressFill.BeginAnimation(WidthProperty, null);
                ProgressFill.Width = targetWidth;
            }
        }

        private void AnimateShow()
        {
            _isVisible = true;

            var springEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.36 };
            var cubicOut = new CubicEase { EasingMode = EasingMode.EaseOut };

            IslandPill.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(200)) { EasingFunction = cubicOut });
            IslandPill.BeginAnimation(WidthProperty, new DoubleAnimation(130, 264, TimeSpan.FromMilliseconds(320)) { EasingFunction = springEase });
            PillScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.74, 1.0, TimeSpan.FromMilliseconds(320)) { EasingFunction = springEase });
            PillScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.74, 1.0, TimeSpan.FromMilliseconds(320)) { EasingFunction = springEase });
            PillTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-14, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = springEase });
        }

        private void AnimatePulse()
        {
            var bounceOut = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 };
            var iconAnim = new DoubleAnimationUsingKeyFrames();
            iconAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.16, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90)), new CubicEase { EasingMode = EasingMode.EaseOut }));
            iconAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220)), bounceOut));

            IconScale.BeginAnimation(ScaleTransform.ScaleXProperty, iconAnim);
            IconScale.BeginAnimation(ScaleTransform.ScaleYProperty, iconAnim);

            var textAnim = new DoubleAnimationUsingKeyFrames();
            textAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
            textAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180))));
            TextScale.BeginAnimation(ScaleTransform.ScaleXProperty, textAnim);
            TextScale.BeginAnimation(ScaleTransform.ScaleYProperty, textAnim);
        }

        private void AnimateHide()
        {
            _isVisible = false;
            _osdSuppressTimer.Stop();

            var cubicIn = new CubicEase { EasingMode = EasingMode.EaseIn };

            IslandPill.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = cubicIn });
            IslandPill.BeginAnimation(WidthProperty, new DoubleAnimation(140, TimeSpan.FromMilliseconds(230)) { EasingFunction = cubicIn });
            PillScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.76, TimeSpan.FromMilliseconds(230)) { EasingFunction = cubicIn });
            PillScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.76, TimeSpan.FromMilliseconds(230)) { EasingFunction = cubicIn });
            PillTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, TimeSpan.FromMilliseconds(220)) { EasingFunction = cubicIn });
        }

        private void SetupTrayIcon()
        {
            var menu = new ContextMenuStrip();

            var posBelowSquare = new ToolStripMenuItem("Posição: Abaixo do Square") { Checked = true };
            var posTop = new ToolStripMenuItem("Posição: Topo da tela");
            var posBottom = new ToolStripMenuItem("Posição: Parte inferior");

            Action<string> setPosition = mode =>
            {
                _positionMode = mode;
                posBelowSquare.Checked = mode == "BelowSquare";
                posTop.Checked = mode == "Top";
                posBottom.Checked = mode == "Bottom";
                PositionWindow();
            };

            posBelowSquare.Click += (s, e) => setPosition("BelowSquare");
            posTop.Click += (s, e) => setPosition("Top");
            posBottom.Click += (s, e) => setPosition("Bottom");

            var testShow = new ToolStripMenuItem("Testar animação");
            testShow.Click += (s, e) =>
            {
                float level;
                bool muted;
                _audioMonitor.GetCurrentVolume(out level, out muted);
                int percent = (int)Math.Round(level * 100f);
                PositionWindow();
                AnimateShow();
                ApplyVolumeVisuals(percent, muted, animateBar: true);
                _hideTimer.Stop();
                _hideTimer.Start();
            };

            var startupItem = new ToolStripMenuItem("Iniciar com o Windows") { Checked = IsStartupEnabled() };
            startupItem.Click += (s, e) =>
            {
                bool enable = !startupItem.Checked;
                SetStartup(enable);
                startupItem.Checked = enable;
            };

            var hideTrayItem = new ToolStripMenuItem("Ocultar ícone da bandeja");
            hideTrayItem.Click += (s, e) => _trayIcon.Visible = false;

            var exitItem = new ToolStripMenuItem("Sair");
            exitItem.Click += (s, e) => System.Windows.Application.Current.Shutdown();

            menu.Items.Add(testShow);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(posBelowSquare);
            menu.Items.Add(posTop);
            menu.Items.Add(posBottom);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(startupItem);
            menu.Items.Add(hideTrayItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon
            {
                Icon = CreateMinimalWhiteIcon(),
                Text = "VolumeIsland",
                ContextMenuStrip = menu,
                Visible = true
            };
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
