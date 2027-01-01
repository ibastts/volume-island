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
            double energy = _amplitude / 4.8;
            dc.PushClip(tank);
            switch (Theme)
            {
                case Element.Fire: ElementEffects.Fire(dc, w, h, y, _phase, energy); break;
                case Element.Wind: ElementEffects.Wind(dc, w, h, y, _phase, energy); break;
                case Element.Lightning: ElementEffects.Lightning(dc, w, h, y, _phase, energy); break;
                case Element.Earth: ElementEffects.Earth(dc, w, h, y, _phase, energy); break;
                case Element.Light: ElementEffects.Light(dc, w, h, y, _phase, energy); break;
                case Element.Dark: ElementEffects.Dark(dc, w, h, y, _phase, energy); break;
                case Element.Aurora: ElementEffects.Aurora(dc, w, h, y, _phase, energy); break;
                case Element.Sakura: ElementEffects.Sakura(dc, w, h, y, _phase, energy); break;
                case Element.Cosmos: ElementEffects.Cosmos(dc, w, h, y, _phase, energy); break;
                case Element.Dunes: ElementEffects.Dunes(dc, w, h, y, _phase, energy); break;
                case Element.Grove: ElementEffects.Grove(dc, w, h, y, _phase, energy); break;
                case Element.Lighthouse: ElementEffects.Lighthouse(dc, w, h, y, _phase, energy); break;
                default: ElementEffects.Water(dc, w, h, y, _phase, energy); break;
            }
            dc.Pop();
        }
    }
}
