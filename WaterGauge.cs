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
            set { if (_element != value) { _element = value; InvalidateVisual(); } }
        }

        // Keep the opening/closing motion separate from the live audio level.
        internal static readonly DependencyProperty RevealProperty = DependencyProperty.Register(
            "Reveal", typeof(double), typeof(WaterGauge),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        private const double FillSeconds = 0.24;
        private const double WaveSeconds = 1.85;
        private const double Response = 39;
        private readonly Stopwatch _clock = new Stopwatch();
        private double _startTime;
        private double _target;
        private double _level;
        private double _velocity;
        private double _phase;
        private double _lastFrame;
        private double _amplitude;
        private TimeSpan? _renderStamp;
        private RectangleGeometry _tank;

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

            // Preserve velocity on repeated keys. Restrict it to a monotonic
            // approach so a reversal can never push the fill past the target.
            double limit = Response * (_target - _level);
            _velocity = limit >= 0 ? Math.Min(limit, Math.Max(0, _velocity))
                                   : Math.Max(limit, Math.Min(0, _velocity));
            _startTime = _clock.Elapsed.TotalSeconds;
            if (!_clock.IsRunning)
            {
                _lastFrame = _startTime;
                _renderStamp = null;
                _clock.Start();
                CompositionTarget.Rendering += OnFrame;
            }
        }

        private void OnFrame(object sender, EventArgs e)
        {
            var frame = e as RenderingEventArgs;
            if (frame != null && _renderStamp == frame.RenderingTime) return;

            double now = _clock.Elapsed.TotalSeconds;
            double dt = now - _lastFrame;
            if (frame != null)
            {
                // Use the compositor's frame interval instead of UI dispatch jitter.
                if (_renderStamp.HasValue && frame.RenderingTime > _renderStamp.Value)
                    dt = (frame.RenderingTime - _renderStamp.Value).TotalSeconds;
                _renderStamp = frame.RenderingTime;
            }
            _lastFrame = now;
            Advance(dt, now - _startTime);
        }

        private void Advance(double dt, double elapsed)
        {
            if (elapsed >= WaveSeconds || (elapsed >= FillSeconds && _target == 0))
            {
                StopAnimation();
                return;
            }

            // Exact critically damped spring step, independent of refresh rate.
            if (elapsed < FillSeconds)
            {
                double offset = _level - _target;
                double slope = _velocity + Response * offset;
                double decay = Math.Exp(-Response * dt);
                _level = _target + (offset + slope * dt) * decay;
                _velocity = (_velocity - Response * slope * dt) * decay;
            }
            else
            {
                _level = _target;
                _velocity = 0;
            }

            // A short attack blends repeated impulses. Cap only decorative
            // motion after a stall, never the actual volume response.
            double step = Math.Min(0.04, dt);
            // Keep the scene moving while the indicator is readable.
            double envelope = 0.56 + 0.44 * Math.Exp(-2.6 * elapsed);
            double release = Math.Min(1, (WaveSeconds - elapsed) / 0.25);
            double previous = _amplitude / 4.8;
            double strength = previous + (envelope * release - previous) * (1 - Math.Exp(-32 * step));
            _phase += step * (Theme == Element.Water ? 1 + 0.24 * strength :
                              0.85 + 0.25 * (previous + strength));
            _amplitude = 4.8 * strength;
            InvalidateVisual();
        }

        private void StopAnimation()
        {
            if (_clock.IsRunning)
            {
                CompositionTarget.Rendering -= OnFrame;
                _clock.Stop();
            }
            _level = _target;
            _velocity = 0;
            _amplitude = 0;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width;
            double h = RenderSize.Height;
            if (w <= 0 || h <= 0) return;

            if (_tank == null || _tank.Rect.Size != RenderSize)
            {
                _tank = new RectangleGeometry(new Rect(0, 0, w, h), w / 2, w / 2);
                _tank.Freeze();
            }
            dc.DrawGeometry(Track, null, _tank);
            if (_level <= 0) return;
            double reveal = (double)GetValue(RevealProperty);
            double y = h * (1 - _level * reveal);
            double energy = _amplitude / 4.8;
            dc.PushClip(_tank);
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
