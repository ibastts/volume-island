using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace VolumeIsland
{
    public sealed class AppMixerRow : INotifyPropertyChanged
    {
        private int _volumePercent;
        private bool _isMuted;
        private readonly Action<AppAudioSession, float> _onVolumeWrite;

        internal AppAudioSession Session { get; private set; }
        public string DisplayName { get { return Session.DisplayName; } }
        public ImageSource Icon { get { return Session.Icon; } }

        public int VolumePercent
        {
            get { return _volumePercent; }
            set
            {
                int clamped = Math.Max(0, Math.Min(100, value));
                if (_volumePercent == clamped) return;
                _volumePercent = clamped;
                _onVolumeWrite(Session, clamped / 100f);
                OnChanged("VolumePercent");
                OnChanged("VolumePercentText");
                if (clamped > 0 && _isMuted)
                {
                    _isMuted = false;
                    OnChanged("IconOpacity");
                }
            }
        }

        public string VolumePercentText { get { return _isMuted ? "M" : _volumePercent.ToString(); } }
        public double IconOpacity { get { return _isMuted ? 0.35 : 1.0; } }

        public AppMixerRow(AppAudioSession session, Action<AppAudioSession, float> onVolumeWrite)
        {
            Session = session;
            _onVolumeWrite = onVolumeWrite;
            _volumePercent = (int)Math.Round(session.Volume * 100f);
            _isMuted = session.IsMuted;
        }

        public void SyncMute(bool muted)
        {
            _isMuted = muted;
            OnChanged("IconOpacity");
            OnChanged("VolumePercentText");
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnChanged(string name)
        {
            var h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
        }
    }

    public partial class MainWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const string RegistryRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegistryName = "VolumeIsland";
        private const int MenuHotkey = 1;
        private const int ControllerHotkey = 2;

        private static readonly Geometry PlayGeometry = Geometry.Parse("M6,4 L14,9 L6,14 Z");
        private static readonly Geometry PauseGeometry = Geometry.Parse("M5,4 L8,4 L8,14 L5,14 Z M11,4 L14,4 L14,14 L11,14 Z");

        private AudioMonitor _audioMonitor;
        private readonly MediaController _mediaController = new MediaController();
        private readonly ObservableCollection<AppMixerRow> _mixerRows = new ObservableCollection<AppMixerRow>();
        private List<AppAudioSession> _activeSessions = new List<AppAudioSession>();

        private DispatcherTimer _hideTimer;
        private DispatcherTimer _osdSuppressTimer;
        private DispatcherTimer _controllerRefreshTimer;
        private NotifyIcon _trayIcon;
        private Element _mode = Element.Auto;
        private int _sampleVersion;
        private HwndSource _source;
        private bool _isVisible;
        private bool _isExpanded;
        private bool _isPointerInside;
        private bool _suppressSliderWrite;
        private bool _initialized;
        private int _lastVolume = -1;
        private bool _lastMuted;
        private string _positionMode = "TopLeft";

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        public MainWindow(bool preview = false)
        {
            InitializeComponent();
            AppSessionsList.ItemsSource = _mixerRows;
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

        private void SetClickThrough(bool clickThrough)
        {
            if (_source == null || _source.Handle == IntPtr.Zero) return;
            int exStyle = GetWindowLong(_source.Handle, GWL_EXSTYLE);
            if (clickThrough)
                exStyle |= WS_EX_TRANSPARENT;
            else
                exStyle &= ~WS_EX_TRANSPARENT;
            SetWindowLong(_source.Handle, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        private void EnsureTopmost()
        {
            if (_source == null || _source.Handle == IntPtr.Zero) return;
            SetWindowPos(_source.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);
        }

        private async void OnPreviewLoaded(object sender, RoutedEventArgs e)
        {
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
            // Ctrl+Alt+F12 opens tray menu; Ctrl+Alt+V toggles the expanded universal controller.
            RegisterHotKey(_source.Handle, MenuHotkey, 0x4003, (uint)Keys.F12);
            RegisterHotKey(_source.Handle, ControllerHotkey, 0x4003, (uint)Keys.V);

            WindowsOsdHider.StartHook();

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
            _hideTimer.Tick += (s, args) =>
            {
                if (_isPointerInside) return;
                _hideTimer.Stop();
                AnimateHide();
            };

            _osdSuppressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _osdSuppressTimer.Tick += (s, args) => WindowsOsdHider.HideDefaultVolumeOsd();

            _controllerRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            _controllerRefreshTimer.Tick += (s, args) => RefreshControllerAsync();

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
                UnregisterHotKey(_source.Handle, ControllerHotkey);
                _source.RemoveHook(MenuMessage);
            }
            WindowsOsdHider.StopHook();
            if (_hideTimer != null) _hideTimer.Stop();
            if (_osdSuppressTimer != null) _osdSuppressTimer.Stop();
            if (_controllerRefreshTimer != null) _controllerRefreshTimer.Stop();
            AudioSessionMixer.ReleaseSessions(_activeSessions);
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
            Left = _positionMode == "TopLeft" ? area.Left + 5 : area.Left + (area.Width - 96) / 2;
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

                if (!_isPointerInside)
                {
                    _hideTimer.Stop();
                    _hideTimer.Start();
                }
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
            SetClickThrough(false);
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
            _isPointerInside = false;
            CollapseController();
            SetClickThrough(true);
            if (_osdSuppressTimer != null) _osdSuppressTimer.Stop();

            var cubicIn = new CubicEase { EasingMode = EasingMode.EaseIn };

            IslandPill.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = cubicIn });
            PillScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.9, TimeSpan.FromMilliseconds(230)) { EasingFunction = cubicIn });
            PillScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.9, TimeSpan.FromMilliseconds(230)) { EasingFunction = cubicIn });
            PillTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, TimeSpan.FromMilliseconds(220)) { EasingFunction = cubicIn });
        }

        private void ExpandController()
        {
            if (_isExpanded) return;
            _isExpanded = true;
            EnsureTopmost();

            var springEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
            var cubicOut = new CubicEase { EasingMode = EasingMode.EaseOut };

            ControllerPanel.Visibility = Visibility.Visible;
            IslandPill.BeginAnimation(WidthProperty, new DoubleAnimation(304, TimeSpan.FromMilliseconds(280)) { EasingFunction = springEase });
            ControllerPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = cubicOut });

            RefreshControllerAsync();
            _controllerRefreshTimer.Start();
        }

        private void CollapseController()
        {
            if (!_isExpanded) return;
            _isExpanded = false;
            _controllerRefreshTimer.Stop();

            var cubicIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(140)) { EasingFunction = cubicIn };
            fade.Completed += (s, e) =>
            {
                if (!_isExpanded) ControllerPanel.Visibility = Visibility.Collapsed;
            };
            ControllerPanel.BeginAnimation(OpacityProperty, fade);
            IslandPill.BeginAnimation(WidthProperty, new DoubleAnimation(58, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        private async void RefreshControllerAsync()
        {
            if (!_initialized || !_isExpanded) return;

            var media = await _mediaController.GetStateAsync();
            if (!_initialized || !_isExpanded) return;

            MediaTitleText.Text = media.Title;
            MediaSubText.Text = media.Subtitle;
            MediaSourceBadge.Text = media.SourceLabel;
            PlayPauseGlyph.Data = media.IsPlaying ? PauseGeometry : PlayGeometry;

            var sessions = AudioSessionMixer.GetActiveSessions();
            AudioSessionMixer.ReleaseSessions(_activeSessions);
            _activeSessions = sessions;

            _suppressSliderWrite = true;
            _mixerRows.Clear();
            foreach (var s in sessions)
                _mixerRows.Add(new AppMixerRow(s, AudioSessionMixer.SetVolume));
            _suppressSliderWrite = false;
        }

        private void OnPillMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_isVisible) return;
            _isPointerInside = true;
            _hideTimer.Stop();
            ExpandController();
        }

        private void OnPillMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            _isPointerInside = false;
            if (_isVisible)
            {
                _hideTimer.Interval = TimeSpan.FromMilliseconds(1400);
                _hideTimer.Stop();
                _hideTimer.Start();
            }
        }

        private void OnMasterWheel(object sender, MouseWheelEventArgs e)
        {
            if (_audioMonitor == null) return;
            float delta = e.Delta > 0 ? 0.04f : -0.04f;
            float cur;
            bool muted;
            _audioMonitor.GetCurrentVolume(out cur, out muted);
            _audioMonitor.SetMasterVolume(cur + delta);
        }

        private void OnMasterIconClick(object sender, MouseButtonEventArgs e)
        {
            if (_audioMonitor != null) _audioMonitor.ToggleMute();
        }

        private async void OnPrevClick(object sender, RoutedEventArgs e)
        {
            await _mediaController.PreviousAsync();
            RefreshControllerAsync();
        }

        private async void OnPlayPauseClick(object sender, RoutedEventArgs e)
        {
            await _mediaController.TogglePlayPauseAsync();
            await System.Threading.Tasks.Task.Delay(120);
            RefreshControllerAsync();
        }

        private async void OnNextClick(object sender, RoutedEventArgs e)
        {
            await _mediaController.NextAsync();
            RefreshControllerAsync();
        }

        private void OnMediaSourceClick(object sender, MouseButtonEventArgs e)
        {
            _mediaController.CycleSource();
            RefreshControllerAsync();
        }

        private void OnAppSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressSliderWrite) return;
        }

        private void OnAppMuteClick(object sender, MouseButtonEventArgs e)
        {
            var fe = sender as FrameworkElement;
            var row = fe != null ? fe.DataContext as AppMixerRow : null;
            if (row == null) return;
            AudioSessionMixer.ToggleMute(row.Session);
            row.SyncMute(row.Session.IsMuted);
        }

        private void OnAppRowWheel(object sender, MouseWheelEventArgs e)
        {
            var fe = sender as FrameworkElement;
            var row = fe != null ? fe.DataContext as AppMixerRow : null;
            if (row == null) return;
            row.VolumePercent += e.Delta > 0 ? 4 : -4;
            e.Handled = true;
        }

        private void ToggleUniversalController()
        {
            if (_isVisible && _isExpanded)
            {
                AnimateHide();
                return;
            }
            float level;
            bool muted;
            _audioMonitor.GetCurrentVolume(out level, out muted);
            PositionWindow();
            SelectTheme();
            AnimateShow();
            ApplyVolumeVisuals((int)Math.Round(level * 100f), muted, true);
            ExpandController();
            _hideTimer.Interval = TimeSpan.FromMilliseconds(3500);
            _hideTimer.Stop();
            _hideTimer.Start();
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
            _hideTimer.Interval = TimeSpan.FromMilliseconds(1800);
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

            Element selected;
            try { selected = await System.Threading.Tasks.Task.Run(() => ScreenTheme.Sample()); }
            catch (Exception) { selected = Element.Water; }
            if (version == _sampleVersion && _initialized) Gauge.Theme = selected;
        }

        private IntPtr MenuMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0312)
            {
                int id = wParam.ToInt32();
                if (id == MenuHotkey)
                {
                    ShowMenu();
                    handled = true;
                }
                else if (id == ControllerHotkey)
                {
                    ToggleUniversalController();
                    handled = true;
                }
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

            var openController = new ToolStripMenuItem("Abrir controlador universal (Ctrl+Alt+V)");
            openController.Click += (s, e) => ToggleUniversalController();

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

            menu.Items.Add(openController);
            menu.Items.Add(new ToolStripSeparator());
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
