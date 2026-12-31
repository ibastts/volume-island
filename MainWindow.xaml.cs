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
                                                Element.Earth, Element.Light, Element.Dark })
            foreach (int level in new[] { 72, 43 })
            {
                Gauge.Theme = element;
                ApplyVolumeVisuals(level, level == 0, true);
                AnimatePulse();
                await System.Threading.Tasks.Task.Delay(950);
            }
            AnimateHide();
            await System.Threading.Tasks.Task.Delay(260);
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
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.ContextMenuStrip.Dispose();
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

        private void AnimateShow()
        {
            _isVisible = true;
            EnsureTopmost();

            var springEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.36 };
            var cubicOut = new CubicEase { EasingMode = EasingMode.EaseOut };

            IslandPill.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(200)) { EasingFunction = cubicOut });
            PillScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(320)) { EasingFunction = springEase });
            PillScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(320)) { EasingFunction = springEase });
            PillTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(300)) { EasingFunction = springEase });
        }

        private void AnimatePulse()
        {
            EnsureTopmost();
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
            if (_osdSuppressTimer != null) _osdSuppressTimer.Stop();

            var cubicIn = new CubicEase { EasingMode = EasingMode.EaseIn };

            IslandPill.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = cubicIn });
            PillScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.9, TimeSpan.FromMilliseconds(230)) { EasingFunction = cubicIn });
            PillScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.9, TimeSpan.FromMilliseconds(230)) { EasingFunction = cubicIn });
            PillTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, TimeSpan.FromMilliseconds(220)) { EasingFunction = cubicIn });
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
            if (!_initialized) return;
            var menu = _trayIcon.ContextMenuStrip;
            if (menu.Visible) menu.Close();
            else menu.Show(System.Windows.Forms.Cursor.Position);
        }

        private ToolStripMenuItem ThemeItem(string label, Element mode)
        {
            var item = new ToolStripMenuItem(label) { Checked = mode == _mode, Tag = mode };
            item.Click += (s, e) =>
            {
                _mode = mode;
                foreach (ToolStripItem entry in _trayIcon.ContextMenuStrip.Items)
                {
                    var option = entry as ToolStripMenuItem;
                    if (option != null && option.Tag is Element)
                        option.Checked = (Element)option.Tag == mode;
                }
                ShowCurrentVolume();
            };
            return item;
        }

        private void SetupTrayIcon()
        {
            var menu = new ContextMenuStrip();

            var posTopLeft = new ToolStripMenuItem("Posição: Superior esquerda") { Checked = true };
            var posBelowSquare = new ToolStripMenuItem("Posição: Abaixo do Square");
            var posTop = new ToolStripMenuItem("Posição: Topo central");
            var posBottom = new ToolStripMenuItem("Posição: Parte inferior");

            Action<string> setPosition = mode =>
            {
                _positionMode = mode;
                posTopLeft.Checked = mode == "TopLeft";
                posBelowSquare.Checked = mode == "BelowSquare";
                posTop.Checked = mode == "Top";
                posBottom.Checked = mode == "Bottom";
                ShowCurrentVolume();
            };

            posTopLeft.Click += (s, e) => setPosition("TopLeft");
            posBelowSquare.Click += (s, e) => setPosition("BelowSquare");
            posTop.Click += (s, e) => setPosition("Top");
            posBottom.Click += (s, e) => setPosition("Bottom");

            var testShow = new ToolStripMenuItem("Testar animação");
            testShow.Click += (s, e) => ShowCurrentVolume();

            var startupItem = new ToolStripMenuItem("Iniciar com o Windows") { Checked = IsStartupEnabled() };
            startupItem.Click += (s, e) =>
            {
                bool enable = !startupItem.Checked;
                SetStartup(enable);
                startupItem.Checked = enable;
            };

            var showTrayItem = new ToolStripMenuItem("Mostrar ícone na bandeja") { CheckOnClick = true, Checked = true };
            showTrayItem.Click += (s, e) => _trayIcon.Visible = showTrayItem.Checked;

            var exitItem = new ToolStripMenuItem("Sair");
            exitItem.Click += (s, e) => System.Windows.Application.Current.Shutdown();

            menu.Items.Add(ThemeItem("Automático pela cor da tela", Element.Auto));
            menu.Items.Add(ThemeItem("Água", Element.Water));
            menu.Items.Add(ThemeItem("Vento", Element.Wind));
            menu.Items.Add(ThemeItem("Fogo", Element.Fire));
            menu.Items.Add(ThemeItem("Trovão", Element.Lightning));
            menu.Items.Add(ThemeItem("Terra", Element.Earth));
            menu.Items.Add(ThemeItem("Luz", Element.Light));
            menu.Items.Add(ThemeItem("Dark", Element.Dark));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(testShow);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(posTopLeft);
            menu.Items.Add(posBelowSquare);
            menu.Items.Add(posTop);
            menu.Items.Add(posBottom);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(startupItem);
            menu.Items.Add(showTrayItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon
            {
                Icon = LoadTrayIcon(),
                Text = "VolumeIsland",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) ShowMenu();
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
