using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace VolumeIsland
{
    public sealed class WaterGauge : FrameworkElement
    {
        private Element _element = Element.Water;

        public Element Theme
        {
            get { return _element; }
            set { _element = value; InvalidateVisual(); }
        }

        private const double FillSeconds = 0.24;
        private const double WaveSeconds = 1.85;
        private readonly Stopwatch _clock = new Stopwatch();
        private double _startTime;
        private double _from;
        private double _target;
        private double _level;
        private double _phase;
        private double _lastFrame;
        private double _amplitude;

        private static readonly Brush Track = new SolidColorBrush(Color.FromRgb(46, 51, 60));
        private static readonly Brush BackWave = new SolidColorBrush(Color.FromRgb(151, 227, 255));
        private static readonly Brush Water = new LinearGradientBrush(
            new GradientStopCollection
            {
                new GradientStop(Color.FromRgb(94, 218, 255), 0),
                new GradientStop(Color.FromRgb(34, 169, 250), 0.42),
                new GradientStop(Color.FromRgb(35, 111, 239), 1)
            }, new Point(0, 0), new Point(0, 1));

        public WaterGauge()
        {
            Unloaded += (s, e) => StopAnimation();
        }

        public void SetLevel(double level, bool animate)
        {
            _target = Math.Max(0, Math.Min(1, level));
            if (!animate || !SystemParameters.ClientAreaAnimation)
            {
                StopAnimation();
                return;
            }

            // Retarget from the last frame without resetting the wave phase.
            _from = _level;
            _startTime = _clock.Elapsed.TotalSeconds;
            if (!_clock.IsRunning)
            {
                _clock.Start();
                CompositionTarget.Rendering += OnFrame;
            }
        }

        private void OnFrame(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double elapsed = now - _startTime;
            double dt = now - _lastFrame;
            _lastFrame = now;
            // Preserve motion across repeated keys, then ease all effects toward rest.
            _phase += dt * (Theme == Element.Water ? 1 : 0.24 + 0.76 * Math.Exp(-1.45 * elapsed));
            double t = Math.Min(1, elapsed / FillSeconds);
            _level = _target + (_from - _target) * Math.Pow(1 - t, 3);
            if (elapsed >= WaveSeconds || (t >= 1 && _target == 0))
            {
                StopAnimation();
                return;
            }

            _amplitude = 4.8 * Math.Exp(-1.45 * elapsed);
            InvalidateVisual();
        }

        private void StopAnimation()
        {
            CompositionTarget.Rendering -= OnFrame;
            _clock.Stop();
            _level = _target;
            _amplitude = 0;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width;
            double h = RenderSize.Height;
            if (w <= 0 || h <= 0) return;

            var tank = new RectangleGeometry(new Rect(0, 0, w, h), w / 2, w / 2);
            dc.DrawGeometry(Track, null, tank);
            if (_level <= 0) return;
            double y = h * (1 - _level);
            if (Theme != Element.Water && Theme != Element.Auto)
            {
                double energy = _amplitude / 4.8;
                dc.PushClip(tank);
                switch (Theme)
                {
                    case Element.Fire: ElementEffects.Fire(dc, w, h, y, _phase); break;
                    case Element.Wind: ElementEffects.Wind(dc, w, h, y, _phase); break;
                    case Element.Lightning: ElementEffects.Lightning(dc, w, h, y, _phase, energy); break;
                    case Element.Earth: ElementEffects.Earth(dc, w, h, y, _phase, energy); break;
                    case Element.Light: ElementEffects.Light(dc, w, h, y, _phase, energy); break;
                    case Element.Dark: ElementEffects.Dark(dc, w, h, y, _phase, energy); break;
                }
                dc.Pop();
                return;
            }
            if (_level >= 1)
            {
                dc.DrawGeometry(Water, null, tank);
                return;
            }

            // Keep the crest inside the gauge even at 1% and 99%.
            double a = Math.Min(_amplitude, Math.Min(y, h - y));
            dc.PushClip(tank);
            DrawWave(dc, BackWave, w, h, y - 0.32 * a, 0.65 * a, _phase * 4.3);
            DrawWave(dc, Water, w, h, y, a, -_phase * 5.8);
            dc.Pop();
        }

        private static void DrawWave(DrawingContext dc, Brush brush, double w, double h,
                                     double y, double amplitude, double phase)
        {
            var shape = new StreamGeometry();
            using (var path = shape.Open())
            {
                path.BeginFigure(new Point(0, h), true, true);
                const int steps = 32;
                for (int i = 0; i <= steps; i++)
                {
                    double x = (double)i / steps;
                    path.LineTo(new Point(x * w, y + amplitude * Math.Sin(x * 2 * Math.PI + phase)), false, false);
                }
                path.LineTo(new Point(w, h), false, false);
            }
            shape.Freeze();
            dc.DrawGeometry(brush, null, shape);
        }
    }
}
