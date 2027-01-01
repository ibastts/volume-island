using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace VolumeIsland
{
    public partial class TrayMenuWindow : Window
    {
        private const int WH_MOUSE_LL = 14;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        private sealed class ThemeEntry
        {
            public Element Mode;
            public string Label;
            public Color ColorA;
            public Color ColorB;
            public Border Tile;
            public Path Orb;
            public Ellipse ActiveDot;
        }

        private sealed class PositionEntry
        {
            public string Mode;
            public string Label;
            public Border Tile;
            public Ellipse Dot;
        }

        private readonly List<ThemeEntry> _themes = new List<ThemeEntry>();
        private readonly List<PositionEntry> _positions = new List<PositionEntry>();
        private readonly LowLevelMouseProc _mouseProc;
        private IntPtr _mouseHook = IntPtr.Zero;
        private IntPtr _hwnd = IntPtr.Zero;
        private bool _isOpen;
        private bool _isClosing;
        private int _openedTick;

        private Element _selectedTheme = Element.Auto;
        private string _selectedPosition = "TopLeft";
        private bool _startupEnabled;
        private bool _showTrayEnabled = true;

        public int LastOutsideCloseTick { get; private set; }
        public bool IsMenuOpen { get { return _isOpen && !_isClosing; } }

        public event Action<Element> ThemeSelected;
        public event Action<string> PositionSelected;
        public event Action TestRequested;
        public event Action<bool> StartupToggled;
        public event Action<bool> ShowTrayToggled;
        public event Action ExitRequested;

        public TrayMenuWindow()
        {
            InitializeComponent();
            _mouseProc = MouseHookCallback;
            BuildThemeTiles();
            BuildPositionTiles();

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    CloseMenu();
                    e.Handled = true;
                }
            };
            Deactivated += (s, e) =>
            {
                if (_isOpen && !_isClosing && Environment.TickCount - _openedTick > 160)
                    CloseMenu();
            };
            Closed += (s, e) => UninstallMouseHook();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(_hwnd, GWL_EXSTYLE);
            SetWindowLong(_hwnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW);
        }

        private static Color Hex(int rgb)
        {
            return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }

        private void BuildThemeTiles()
        {
            AddThemeTile(Element.Water, "Água", 0x54F4ED, 0x087CED);
            AddThemeTile(Element.Wind, "Vento", 0x75FFD5, 0x0CA669);
            AddThemeTile(Element.Fire, "Fogo", 0xFFCC3D, 0xEC1E16);
            AddThemeTile(Element.Lightning, "Trovão", 0xFFDC55, 0x6A35E8);
            AddThemeTile(Element.Earth, "Terra", 0xA6F24B, 0xC86B28);
            AddThemeTile(Element.Light, "Luz", 0xFFFFB8, 0xFF8C27);
            AddThemeTile(Element.Dark, "Dark", 0xFFE29E, 0x1A2233);
            AddThemeTile(Element.Aurora, "Aurora", 0x64FFE0, 0x5B4BFF);
            AddThemeTile(Element.Sakura, "Sakura", 0xFFB8D9, 0xD9387C);
            AddThemeTile(Element.Cosmos, "Cosmos", 0x9BB8FF, 0x7828C8);
            AddThemeTile(Element.Dunes, "Dunas", 0xFFE47A, 0xD96528);
            AddThemeTile(Element.Grove, "Bosque", 0xC8FF68, 0x1D7A46);
            AddThemeTile(Element.Lighthouse, "Farol", 0xDCEBFF, 0x4C6B8A);
        }

        // Vector silhouettes with optical padding for the 16-DIP menu slots.
        // Use solid shapes and negative space so the smallest details survive at 100% DPI.
        private static Geometry ThemeSymbol(Element mode)
        {
            string shape;
            switch (mode)
            {
                case Element.Water:
                    shape = "M12,1 C10,5 4,10 4,15 A8,8 0 0 0 20,15 C20,10 14,5 12,1 Z M7,13 Q6,20 13,20 Q9,18 7,13 Z";
                    break;
                case Element.Wind:
                    shape = "M1,8 H12 C16,8 15,3 12,5 L10,3 C17,-2 22,11 12,11 H1 Z " +
                            "M0,13 H19 Q22,13 21,9 L24,8 Q26,16 19,16 H0 Z M4,18 H12 Q18,18 16,23 L13,22 Q14,20 11,20 H4 Z";
                    break;
                case Element.Fire:
                    shape = "M10,1 C16,4 18,8 17,12 Q20,10 20,8 C27,23 10,28 8,22 C1,19 2,12 6,8 Q6,12 9,13 Q13,9 10,1 Z " +
                            "M12,21 Q7,19 13,12 Q19,19 12,21 Z";
                    break;
                case Element.Lightning:
                    shape = "M11,1 H21 L14,10 H21 L6,24 L10,14 H3 Z";
                    break;
                case Element.Earth:
                    shape = "M11,19 V14 Q1,14 1,5 Q11,4 12,12 Q12,1 24,1 Q24,12 14,13 V19 Q20,19 22,23 H2 Q5,19 11,19 Z";
                    break;
                case Element.Light:
                    shape = "M6,12 A6,6 0 1 0 18,12 A6,6 0 1 0 6,12 Z M10,0 H14 L12,5 Z M10,24 H14 L12,19 Z " +
                            "M0,10 V14 L5,12 Z M24,10 V14 L19,12 Z M2,5 L5,2 L7,7 Z M22,5 L19,2 L17,7 Z M2,19 L5,22 L7,17 Z M22,19 L19,22 L17,17 Z";
                    break;
                case Element.Dark:
                    shape = "M11,1 A11,11 0 1 0 23,15 A10,10 0 0 1 11,1 Z M18,1 L19.4,5 L23,6.5 L19.4,8 L18,12 L16.6,8 L13,6.5 L16.6,5 Z";
                    break;
                case Element.Aurora:
                    shape = "M0,6 Q6,1 12,5 T24,4 V10 Q18,15 12,10 T0,12 Z M0,15 Q6,10 12,14 T24,13 V19 Q18,24 12,19 T0,21 Z";
                    break;
                case Element.Sakura:
                    shape = "M9,8 Q6,0 12,0 Q18,0 15,8 Q23,2 24,10 Q24,14 17,14 Q24,20 17,23 Q13,24 12,17 " +
                            "Q11,24 7,23 Q0,20 7,14 Q0,14 0,10 Q1,2 9,8 Z M10,12 A2,2 0 1 0 14,12 A2,2 0 1 0 10,12 Z";
                    break;
                case Element.Cosmos:
                    shape = "M4,13 A8,8 0 0 1 18,6 Z M6,18 A8,8 0 0 0 20,11 Z M0,16 L23,5 L24,8 L1,19 Z";
                    break;
                case Element.Dunes:
                    shape = "M14,5 A4,4 0 1 0 22,5 A4,4 0 1 0 14,5 Z M0,18 L9,6 L15,14 Q10,19 0,18 Z M0,21 Q10,21 17,14 Q21,11 24,12 V23 H0 Z";
                    break;
                case Element.Grove:
                    shape = "M12,0 L20,10 H17 L23,17 H19 L24,21 H14 V24 H10 V21 H0 L5,17 H1 L7,10 H4 Z";
                    break;
                case Element.Lighthouse:
                    shape = "M7,6 L12,1 L17,6 Z M9,8 H15 V12 H9 Z M0,6 L6,9 V11 L0,14 Z M24,6 L18,9 V11 L24,14 Z M8,14 H16 L19,24 H5 Z";
                    break;
                default:
                    throw new ArgumentOutOfRangeException("mode");
            }
            Geometry icon = Geometry.Parse(shape);
            icon.Freeze();
            return icon;
        }


        private void AddThemeTile(Element mode, string label, int c1, int c2)
        {
            Color colA = Hex(c1);
            Color colB = Hex(c2);

            var orb = new Path
            {
                Data = ThemeSymbol(mode),
                Stretch = Stretch.Uniform,
                Width = 16,
                Height = 16,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1),
                Fill = new LinearGradientBrush(colA, mode == Element.Dark ? Hex(0xD77A35) : colB, new Point(0.3, 0), new Point(0.7, 1))
            };

            var text = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(234, 240, 250)),
                VerticalAlignment = VerticalAlignment.Center
            };

            var dot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = new SolidColorBrush(colA),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(orb, 0);
            Grid.SetColumn(text, 1);
            Grid.SetColumn(dot, 2);
            row.Children.Add(orb);
            row.Children.Add(text);
            row.Children.Add(dot);

            var tile = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(2),
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1),
                Child = row
            };

            var entry = new ThemeEntry
            {
                Mode = mode,
                Label = label,
                ColorA = colA,
                ColorB = colB,
                Tile = tile,
                Orb = orb,
                ActiveDot = dot
            };
            tile.Tag = entry;
            tile.MouseEnter += OnThemeTileEnter;
            tile.MouseLeave += OnThemeTileLeave;
            tile.MouseLeftButtonUp += OnThemeTileClick;

            _themes.Add(entry);
            ThemesGrid.Children.Add(tile);
        }

        private void BuildPositionTiles()
        {
            AddPositionTile("TopLeft", "Superior esq.");
            AddPositionTile("BelowSquare", "Abaixo Square");
            AddPositionTile("Top", "Topo central");
            AddPositionTile("Bottom", "Parte inferior");
        }

        private void AddPositionTile(string mode, string label)
        {
            var dot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Margin = new Thickness(0, 0, 6, 0),
                Fill = new SolidColorBrush(Color.FromRgb(99, 230, 255)),
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.25
            };

            var text = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(220, 228, 242)),
                VerticalAlignment = VerticalAlignment.Center
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(dot);
            row.Children.Add(text);

            var tile = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(2),
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1),
                Child = row
            };

            var entry = new PositionEntry { Mode = mode, Label = label, Tile = tile, Dot = dot };
            tile.Tag = entry;
            tile.MouseEnter += OnPositionTileEnter;
            tile.MouseLeave += OnPositionTileLeave;
            tile.MouseLeftButtonUp += OnPositionTileClick;

            _positions.Add(entry);
            PositionsGrid.Children.Add(tile);
        }

        public void SyncState(Element theme, string positionMode, bool startup, bool showTray)
        {
            _selectedTheme = theme;
            _selectedPosition = positionMode;
            _startupEnabled = startup;
            _showTrayEnabled = showTray;

            RefreshThemeSelection(animate: false);
            RefreshPositionSelection(animate: false);
            ApplyToggleVisual(StartupTrack, StartupThumb, _startupEnabled, animate: false);
            ApplyToggleVisual(TrayTrack, TrayThumb, _showTrayEnabled, animate: false);
        }

        public void OpenAt(System.Drawing.Point cursorPx, Element theme, string positionMode, bool startup, bool showTray)
        {
            SyncState(theme, positionMode, startup, showTray);

            _isClosing = false;
            _isOpen = true;
            _openedTick = Environment.TickCount;

            if (!IsVisible) Show();
            UpdateLayout();

            bool fromTop = PositionNearCursor(cursorPx);
            InstallMouseHook();
            if (_hwnd != IntPtr.Zero) SetForegroundWindow(_hwnd);
            Activate();

            AnimateOpen(fromTop);
        }

        public void CloseMenu()
        {
            if (!_isOpen || _isClosing) return;
            _isClosing = true;
            UninstallMouseHook();

            var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(145)) { EasingFunction = easeIn };
            fade.Completed += (s, e) =>
            {
                _isOpen = false;
                _isClosing = false;
                Hide();
            };

            MenuCard.BeginAnimation(OpacityProperty, fade);
            CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.91, TimeSpan.FromMilliseconds(145)) { EasingFunction = easeIn });
            CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.91, TimeSpan.FromMilliseconds(145)) { EasingFunction = easeIn });
            CardTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, TimeSpan.FromMilliseconds(145)) { EasingFunction = easeIn });
        }

        private bool PositionNearCursor(System.Drawing.Point cursorPx)
        {
            var screen = System.Windows.Forms.Screen.FromPoint(cursorPx);
            var work = screen.WorkingArea;

            double scaleX = 1.0, scaleY = 1.0;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                scaleX = src.CompositionTarget.TransformFromDevice.M11;
                scaleY = src.CompositionTarget.TransformFromDevice.M22;
            }

            double curX = cursorPx.X * scaleX;
            double curY = cursorPx.Y * scaleY;
            double workL = work.Left * scaleX;
            double workT = work.Top * scaleY;
            double workR = work.Right * scaleX;
            double workB = work.Bottom * scaleY;

            double winW = ActualWidth > 10 ? ActualWidth : Width;
            double winH = ActualHeight > 10 ? ActualHeight : 490;

            bool nearTop = (curY - workT) < (workB - curY);
            double targetLeft = curX - winW * 0.5;
            double targetTop = nearTop ? curY + 6 : curY - winH - 6;

            if (targetLeft < workL + 4) targetLeft = workL + 4;
            if (targetLeft + winW > workR - 4) targetLeft = workR - winW - 4;
            if (targetTop < workT + 4) targetTop = workT + 4;
            if (targetTop + winH > workB - 4) targetTop = workB - winH - 4;

            Left = targetLeft;
            Top = targetTop;

            double originX = Math.Max(0.15, Math.Min(0.85, (curX - targetLeft) / Math.Max(1, winW)));
            double originY = nearTop ? 0.05 : 0.95;
            MenuCard.RenderTransformOrigin = new Point(originX, originY);
            return nearTop;
        }

        private void AnimateOpen(bool fromTop)
        {
            var spring = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.30 };
            var cubicOut = new CubicEase { EasingMode = EasingMode.EaseOut };

            double startY = fromTop ? -12 : 12;
            MenuCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = cubicOut });
            CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.86, 1.0, TimeSpan.FromMilliseconds(270)) { EasingFunction = spring });
            CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.86, 1.0, TimeSpan.FromMilliseconds(270)) { EasingFunction = spring });
            CardTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(startY, 0, TimeSpan.FromMilliseconds(250)) { EasingFunction = cubicOut });

            AnimateSectionStagger(SectionHeader, SectionHeaderShift, 0);
            AnimateSectionStagger(SectionThemes, SectionThemesShift, 35);
            AnimateSectionStagger(SectionPosition, SectionPositionShift, 70);
            AnimateSectionStagger(SectionFooter, SectionFooterShift, 105);
        }

        private static void AnimateSectionStagger(UIElement section, TranslateTransform shift, int delayMs)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            section.BeginAnimation(OpacityProperty, null);
            shift.BeginAnimation(TranslateTransform.YProperty, null);
            section.Opacity = 0;
            shift.Y = 8;

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = ease
            };
            var slide = new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(220))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = ease
            };
            section.BeginAnimation(OpacityProperty, fade);
            shift.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        private void RefreshThemeSelection(bool animate)
        {
            bool isAuto = _selectedTheme == Element.Auto;
            AutoCheckDot.Visibility = isAuto ? Visibility.Visible : Visibility.Collapsed;
            AnimateBorderColors(AutoCard,
                isAuto ? Color.FromArgb(44, 99, 230, 255) : Color.FromArgb(18, 255, 255, 255),
                isAuto ? Color.FromArgb(120, 99, 230, 255) : Color.FromArgb(36, 255, 255, 255),
                animate ? 160 : 0);

            string activeLabel = "Modo automático ativo";
            foreach (var entry in _themes)
            {
                bool active = entry.Mode == _selectedTheme;
                if (active) activeLabel = "Elemento fixo: " + entry.Label;
                entry.ActiveDot.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                Color bg = active
                    ? Color.FromArgb(46, entry.ColorA.R, entry.ColorA.G, entry.ColorA.B)
                    : Color.FromArgb(14, 255, 255, 255);
                Color bd = active
                    ? Color.FromArgb(135, entry.ColorA.R, entry.ColorA.G, entry.ColorA.B)
                    : Color.FromArgb(0, 255, 255, 255);
                AnimateBorderColors(entry.Tile, bg, bd, animate ? 160 : 0);
            }
            ActiveSubtitle.Text = activeLabel;
        }

        private void RefreshPositionSelection(bool animate)
        {
            foreach (var pos in _positions)
            {
                bool active = pos.Mode == _selectedPosition;
                pos.Dot.Opacity = active ? 1.0 : 0.22;
                AnimateBorderColors(pos.Tile,
                    active ? Color.FromArgb(40, 99, 230, 255) : Color.FromArgb(14, 255, 255, 255),
                    active ? Color.FromArgb(110, 99, 230, 255) : Color.FromArgb(0, 255, 255, 255),
                    animate ? 150 : 0);
            }
        }

        private static void ApplyToggleVisual(Border track, TranslateTransform thumb, bool on, bool animate)
        {
            Color targetBg = on ? Color.FromRgb(36, 178, 238) : Color.FromArgb(42, 255, 255, 255);
            double targetX = on ? 16.0 : 0.0;

            var brush = track.Background as SolidColorBrush;
            if (brush == null || brush.IsFrozen)
            {
                brush = new SolidColorBrush(targetBg);
                track.Background = brush;
            }

            if (animate)
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(targetBg, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
                thumb.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(170)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } });
            }
            else
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = targetBg;
                thumb.BeginAnimation(TranslateTransform.XProperty, null);
                thumb.X = targetX;
            }
        }

        private static void AnimateBorderColors(Border border, Color bgColor, Color borderColor, int ms)
        {
            var bg = border.Background as SolidColorBrush;
            if (bg == null || bg.IsFrozen) { bg = new SolidColorBrush(bgColor); border.Background = bg; }
            var bd = border.BorderBrush as SolidColorBrush;
            if (bd == null || bd.IsFrozen) { bd = new SolidColorBrush(borderColor); border.BorderBrush = bd; }

            if (ms <= 0)
            {
                bg.BeginAnimation(SolidColorBrush.ColorProperty, null);
                bd.BeginAnimation(SolidColorBrush.ColorProperty, null);
                bg.Color = bgColor;
                bd.Color = borderColor;
                return;
            }

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(bgColor, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
            bd.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(borderColor, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
        }

        private static void PulseScale(UIElement element, double fromScale, double toScale, int ms)
        {
            var st = element.RenderTransform as ScaleTransform;
            if (st == null) return;
            var anim = new DoubleAnimation(fromScale, toScale, TimeSpan.FromMilliseconds(ms))
            {
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 }
            };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }

        private void OnThemeTileEnter(object sender, MouseEventArgs e)
        {
            var border = sender as Border;
            if (border == null) return;
            var entry = border.Tag as ThemeEntry;
            if (entry != null)
            {
                PulseScale(entry.Orb, 1.0, 1.14, 160);
                if (entry.Mode != _selectedTheme)
                    AnimateBorderColors(border, Color.FromArgb(32, entry.ColorA.R, entry.ColorA.G, entry.ColorA.B), Color.FromArgb(64, entry.ColorA.R, entry.ColorA.G, entry.ColorA.B), 120);
            }
            else if (border == AutoCard)
            {
                PulseScale(AutoOrb, 1.0, 1.24, 160);
                if (_selectedTheme != Element.Auto)
                    AnimateBorderColors(AutoCard, Color.FromArgb(32, 255, 255, 255), Color.FromArgb(68, 255, 255, 255), 120);
            }
        }

        private void OnThemeTileLeave(object sender, MouseEventArgs e)
        {
            var border = sender as Border;
            if (border == null) return;
            var entry = border.Tag as ThemeEntry;
            if (entry != null)
            {
                PulseScale(entry.Orb, 1.14, 1.0, 140);
                if (entry.Mode != _selectedTheme)
                    AnimateBorderColors(border, Color.FromArgb(14, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 140);
            }
            else if (border == AutoCard)
            {
                PulseScale(AutoOrb, 1.24, 1.0, 140);
                if (_selectedTheme != Element.Auto)
                    AnimateBorderColors(AutoCard, Color.FromArgb(18, 255, 255, 255), Color.FromArgb(36, 255, 255, 255), 140);
            }
        }

        private void OnAutoCardClick(object sender, MouseButtonEventArgs e)
        {
            _selectedTheme = Element.Auto;
            PulseScale(AutoCard, 0.96, 1.0, 180);
            RefreshThemeSelection(animate: true);
            var h = ThemeSelected;
            if (h != null) h(Element.Auto);
        }

        private void OnThemeTileClick(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            var entry = border != null ? border.Tag as ThemeEntry : null;
            if (entry == null) return;
            _selectedTheme = entry.Mode;
            PulseScale(border, 0.94, 1.0, 180);
            RefreshThemeSelection(animate: true);
            var h = ThemeSelected;
            if (h != null) h(entry.Mode);
        }

        private void OnPositionTileEnter(object sender, MouseEventArgs e)
        {
            var border = sender as Border;
            var entry = border != null ? border.Tag as PositionEntry : null;
            if (entry == null || entry.Mode == _selectedPosition) return;
            AnimateBorderColors(border, Color.FromArgb(30, 255, 255, 255), Color.FromArgb(55, 255, 255, 255), 120);
        }

        private void OnPositionTileLeave(object sender, MouseEventArgs e)
        {
            var border = sender as Border;
            var entry = border != null ? border.Tag as PositionEntry : null;
            if (entry == null || entry.Mode == _selectedPosition) return;
            AnimateBorderColors(border, Color.FromArgb(14, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 140);
        }

        private void OnPositionTileClick(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            var entry = border != null ? border.Tag as PositionEntry : null;
            if (entry == null) return;
            _selectedPosition = entry.Mode;
            PulseScale(border, 0.95, 1.0, 180);
            RefreshPositionSelection(animate: true);
            var h = PositionSelected;
            if (h != null) h(entry.Mode);
        }

        private void OnToggleRowEnter(object sender, MouseEventArgs e)
        {
            var b = sender as Border;
            if (b != null) AnimateBorderColors(b, Color.FromArgb(20, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 110);
        }

        private void OnToggleRowLeave(object sender, MouseEventArgs e)
        {
            var b = sender as Border;
            if (b != null) AnimateBorderColors(b, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 130);
        }

        private void OnStartupToggleClick(object sender, MouseButtonEventArgs e)
        {
            _startupEnabled = !_startupEnabled;
            ApplyToggleVisual(StartupTrack, StartupThumb, _startupEnabled, animate: true);
            var h = StartupToggled;
            if (h != null) h(_startupEnabled);
        }

        private void OnTrayToggleClick(object sender, MouseButtonEventArgs e)
        {
            _showTrayEnabled = !_showTrayEnabled;
            ApplyToggleVisual(TrayTrack, TrayThumb, _showTrayEnabled, animate: true);
            var h = ShowTrayToggled;
            if (h != null) h(_showTrayEnabled);
        }

        private void OnActionPillEnter(object sender, MouseEventArgs e)
        {
            AnimateBorderColors(TestBtn, Color.FromArgb(46, 99, 230, 255), Color.FromArgb(110, 99, 230, 255), 120);
        }

        private void OnActionPillLeave(object sender, MouseEventArgs e)
        {
            AnimateBorderColors(TestBtn, Color.FromArgb(24, 255, 255, 255), Color.FromArgb(38, 255, 255, 255), 140);
        }

        private void OnTestClick(object sender, MouseButtonEventArgs e)
        {
            PulseScale(TestBtn, 0.93, 1.0, 180);
            var h = TestRequested;
            if (h != null) h();
        }

        private void OnCloseBtnEnter(object sender, MouseEventArgs e)
        {
            AnimateBorderColors(CloseBtn, Color.FromArgb(45, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 110);
        }

        private void OnCloseBtnLeave(object sender, MouseEventArgs e)
        {
            AnimateBorderColors(CloseBtn, Color.FromArgb(16, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 130);
        }

        private void OnCloseClick(object sender, MouseButtonEventArgs e)
        {
            CloseMenu();
        }

        private void OnExitBtnEnter(object sender, MouseEventArgs e)
        {
            AnimateBorderColors(ExitBtn, Color.FromArgb(52, 255, 92, 102), Color.FromArgb(120, 255, 92, 102), 110);
        }

        private void OnExitBtnLeave(object sender, MouseEventArgs e)
        {
            AnimateBorderColors(ExitBtn, Color.FromArgb(20, 255, 92, 102), Color.FromArgb(40, 255, 92, 102), 130);
        }

        private void OnExitClick(object sender, MouseButtonEventArgs e)
        {
            UninstallMouseHook();
            var h = ExitRequested;
            if (h != null) h();
        }

        private void InstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero) return;
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr modHandle = curModule != null ? GetModuleHandle(curModule.ModuleName) : IntPtr.Zero;
                _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, modHandle, 0);
            }
        }

        private void UninstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _isOpen && !_isClosing)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN || msg == WM_MBUTTONDOWN)
                {
                    if (Environment.TickCount - _openedTick > 140 && _hwnd != IntPtr.Zero)
                    {
                        var hookStruct = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                        RECT rect;
                        if (GetWindowRect(_hwnd, out rect))
                        {
                            // Shrink hit-box by the 14px transparent shadow margin so clicking outside the visible card closes it!
                            int pad = 12;
                            bool inside = hookStruct.pt.X >= rect.Left + pad &&
                                          hookStruct.pt.X <= rect.Right - pad &&
                                          hookStruct.pt.Y >= rect.Top + pad &&
                                          hookStruct.pt.Y <= rect.Bottom - pad;
                            if (!inside)
                            {
                                LastOutsideCloseTick = Environment.TickCount;
                                Dispatcher.BeginInvoke(new Action(CloseMenu));
                            }
                        }
                    }
                }
            }
            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }
    }
}
