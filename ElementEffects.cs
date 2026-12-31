using System;
using System.Windows;
using System.Windows.Media;

namespace VolumeIsland
{
    internal static class ElementEffects
    {
        private static readonly Brush Breeze = Gradient(0xCAFFF4, 0x74E0CE, 0x329C9F);
        private static readonly Brush Mist = new SolidColorBrush(Color.FromArgb(125, 210, 255, 248));
        private static readonly Brush Flame = Gradient(0xFFAB35, 0xFF5625, 0xCE2338);
        private static readonly Brush Core = Gradient(0xFFF2A2, 0xFFBA36, 0xFF6521);
        private static readonly Brush Ember = new SolidColorBrush(Color.FromRgb(255, 198, 82));
        private static readonly Pen Gust = new Pen(new SolidColorBrush(Color.FromArgb(224, 255, 255, 255)), 1.45)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        private static readonly Pen Trail = new Pen(new SolidColorBrush(Color.FromArgb(132, 242, 255, 254)), 1.0)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        private static Color Rgb(int value)
        {
            return Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }

        private static Brush Gradient(int top, int middle, int bottom)
        {
            var brush = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Rgb(top), 0), new GradientStop(Rgb(middle), 0.45),
                new GradientStop(Rgb(bottom), 1)
            }, new Point(0, 0), new Point(0, 1));
            brush.Freeze();
            return brush;
        }

        private static readonly Brush Storm = Gradient(0xAD86FF, 0x6834DD, 0x30208F);
        private static readonly Brush Contact = new RadialGradientBrush(
            Color.FromArgb(220, 234, 230, 255), Color.FromArgb(0, 152, 119, 255));
        private static readonly Pen Halo = new Pen(new SolidColorBrush(Color.FromArgb(55, 139, 176, 255)), 7)
            { LineJoin = PenLineJoin.Round };
        private static readonly Pen Corona = new Pen(new SolidColorBrush(Color.FromArgb(145, 188, 214, 255)), 3)
            { LineJoin = PenLineJoin.Round };
        private static readonly Pen Arc = new Pen(Brushes.White, 1.25) { LineJoin = PenLineJoin.Round };
        private static readonly Pen Branch = new Pen(new SolidColorBrush(Rgb(0xCDEBFF)), 0.75)
            { LineJoin = PenLineJoin.Round };

        // Irregular bends and one short upward return keep the silhouette of a strike.
        private static readonly double[] BoltX = { 0, -0.12, -0.06, -0.10, -0.24, 0.08, -0.06, 0.04,
                                                 -0.12, 0.06, 0.04, 0.18, -0.04, 0.02, 0 };
        private static readonly double[] BoltY = { 0, 0.10, 0.17, 0.22, 0.36, 0.32, 0.48, 0.53,
                                                  0.61, 0.68, 0.71, 0.79, 0.87, 0.94, 1 };

        public static void Lightning(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double height = h - y;
            double t = time * 6.5;
            double spread = Math.Min(1, height / 65);
            double charge = 0.45 + 0.55 * energy;
            var top = new Point(w * (0.5 + 0.14 * Math.Sin(t)), y);

            double lift = Math.Min(Math.Min(y, height), 3.2 * charge);
            var body = new StreamGeometry();
            using (var line = body.Open())
            {
                line.BeginFigure(new Point(0, h), true, true);
                line.LineTo(new Point(0, y), false, false);
                for (int i = 1; i < 10; i++)
                {
                    double x = i <= 5 ? top.X * i / 5 : top.X + (w - top.X) * (i - 5) / 5;
                    double dy = i == 5 ? 0 : lift * Math.Sin(i * 2.4 + t);
                    line.LineTo(new Point(x, y + dy), true, false);
                }
                line.LineTo(new Point(w, y), true, false);
                line.LineTo(new Point(w, h), false, false);
            }
            body.Freeze();
            dc.DrawGeometry(Storm, null, body);
            dc.PushClip(body);
            dc.PushOpacity(charge);
            dc.DrawEllipse(Contact, null, top, w * 0.65, 18);
            dc.DrawEllipse(Contact, null, new Point(w / 2, h), w / 2, 22);
            dc.Pop();

            // Interpolate each kink over time so key repeats never regenerate the bolt.
            var bolt = new StreamGeometry();
            var forks = new StreamGeometry();
            using (var path = bolt.Open())
            using (var branches = forks.Open())
            {
                path.BeginFigure(top, false, false);
                for (int i = 1; i < BoltX.Length - 1; i++)
                {
                    double sway = Math.Sin(t * 0.65 + i * 1.17) * 0.11
                        + Math.Sin(t * 1.35 + i * 2.83) * 0.065;
                    var p = new Point(w * (0.5 + spread * (BoltX[i] + sway)), y + BoltY[i] * height);
                    path.LineTo(p, true, false);
                    if (i % 4 != 2 || height < 19) continue;

                    double direction = (i / 4) % 2 == 0 ? -1 : 1;
                    double reach = direction * w * (0.32 + 0.09 * Math.Sin(t + i));
                    double drop = Math.Min(17, height * 0.18);
                    branches.BeginFigure(p, false, false);
                    branches.LineTo(new Point(p.X + reach * 0.53, p.Y + drop * 0.25), true, false);
                    branches.LineTo(new Point(p.X + reach * 0.43, p.Y + drop * 0.52), true, false);
                    branches.LineTo(new Point(p.X + reach, p.Y + drop), true, false);
                }
                path.LineTo(new Point(w / 2, h), true, false);
            }
            bolt.Freeze();
            forks.Freeze();
            dc.PushOpacity(charge);
            dc.DrawGeometry(null, Halo, bolt);
            dc.DrawGeometry(null, Corona, bolt);
            dc.DrawGeometry(null, Branch, forks);
            dc.Pop();
            dc.DrawGeometry(null, Arc, bolt);
            dc.Pop();

            dc.DrawGeometry(null, Corona, body);
            dc.DrawGeometry(null, Arc, body);
        }

        private static readonly Brush Sand = Gradient(0xFFE3A3, 0xD68C41, 0x8F4628);
        private static readonly Brush Clay = Gradient(0xC87738, 0x9B502D, 0x582E25);
        private static readonly Brush Rock = Gradient(0x8B472C, 0x623421, 0x361D1B);
        private static readonly Brush Dust = new SolidColorBrush(Rgb(0xFFD594));
        private static readonly Brush Sunlight = Gradient(0xFFFEF3, 0xFFE684, 0xFFAD32);
        private static readonly Brush Night = Gradient(0x534683, 0x211F41, 0x080917);
        private static readonly Brush Moonlight = new SolidColorBrush(Rgb(0xE3DEFF));
        private static readonly Brush MistViolet = new SolidColorBrush(Color.FromArgb(73, 144, 125, 215));
        private static readonly Brush Aura = new RadialGradientBrush(
            Color.FromArgb(230, 255, 250, 190), Color.FromArgb(0, 255, 212, 83));
        private static readonly Brush Moon = new SolidColorBrush(Rgb(0xECEAFF));
        private static readonly Pen Rim = new Pen(Moonlight, 1.1);
        private static readonly Pen SunRim = new Pen(Brushes.White, 1.3);

        // A profile runs from left to right. Only the exposed edge gets a stroke.
        private static StreamGeometry Layer(double w, double h, params double[] heights)
        {
            var shape = new StreamGeometry();
            using (var path = shape.Open())
            {
                path.BeginFigure(new Point(0, h), true, true);
                for (int i = 0; i < heights.Length; i++)
                    path.LineTo(new Point(w * i / (heights.Length - 1), heights[i]), i != 0, false);
                path.LineTo(new Point(w, h), false, false);
            }
            shape.Freeze();
            return shape;
        }

        public static void Earth(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double depth = h - y;
            double a = Math.Min(Math.Min(y, depth), 4 + 3 * energy);
            double drift = Math.Sin(4 * time);
            double s = Math.Min(depth / 38, 1);
            var ridge = Layer(w, h, y + a * 0.42, y - a * 0.23, y - a * (0.83 + 0.16 * drift),
                y - a * 0.08, y + a * 0.32, y - a * (0.42 - 0.21 * drift), y + a * 0.28);
            dc.DrawGeometry(Sand, null, ridge);
            dc.PushClip(ridge);
            double b = y + s * (10 + 2 * Math.Sin(time * 4.2));
            dc.DrawGeometry(Clay, null, Layer(w, h, b - 2 * s, b + 4 * s, b + 7 * s,
                b + 2 * s, b - 4 * s, b - 6 * s, b - 2 * s));
            double c = y + s * (24 - 3 * drift);
            dc.DrawGeometry(Rock, null, Layer(w, h, c - 8 * s, c - 3 * s, c - 4 * s,
                c + 4 * s, c + 8 * s, c + 3 * s, c));
            // Narrow sediment seams follow the rock as it settles.
            for (int i = 0; i < 5; i++)
            {
                double seam = c + 9 + i * 19;
                if (seam > h + 5) break;
                dc.PushOpacity(0.32 - i * 0.035);
                dc.DrawGeometry(Clay, null, Layer(w, h, seam - 4, seam, seam + 2, seam, seam - 4));
                dc.Pop();
            }
            dc.Pop();
            for (int i = 0; i < 9; i++)
            {
                double age = (time * (1.15 + i * 0.06) + 0.381 * i) % 1;
                double x = w * (0.09 + 0.1 * i) + 1.5 * Math.Sin(time * 6 + i);
                double r = s * (0.6 + i % 3 * 0.27);
                dc.PushOpacity(Math.Sin(age * Math.PI) * energy);
                dc.DrawEllipse(Dust, null, new Point(x, y - (1 - age * age) * (12 + i % 4 * 3)), r, r);
                dc.Pop();
            }
        }

        private static StreamGeometry Swell(double w, double h, double y, double a, double phase)
        {
            var shape = new StreamGeometry();
            double offset = a * Math.Sin(phase);
            using (var path = shape.Open())
            {
                path.BeginFigure(new Point(0, h), true, true);
                path.LineTo(new Point(0, y + offset), false, false);
                path.BezierTo(new Point(w * 0.36, y - 1.5 * a), new Point(w * 0.62, y + 1.5 * a),
                    new Point(w, y - offset), true, true);
                path.LineTo(new Point(w, h), false, false);
            }
            shape.Freeze();
            return shape;
        }

        private static void Sparkles(DrawingContext dc, Brush brush, double w, double h, double y,
                                     double time, double energy, bool rising)
        {
            for (int i = 0; i < 12; i++)
            {
                double age = (time * (0.57 + 0.071 * (i % 5)) + i * 0.618) % 1;
                double x = w * (0.12 + 0.76 * ((i * 0.267 + 0.15) % 1)) + 2 * Math.Sin(i + time * 4);
                double cy = rising ? y + 10 - age * 34 : h - age * (h - y);
                double pulse = Math.Sin(age * Math.PI);
                double r = (0.65 + 0.32 * (i % 3)) * pulse;
                dc.PushOpacity(pulse * (0.4 + energy * 0.6));
                if (i % 3 == 0)
                {
                    dc.DrawEllipse(brush, null, new Point(x, cy), r * 0.47, r * 3.9);
                    dc.DrawEllipse(brush, null, new Point(x, cy), r * 3, r * 0.47);
                }
                else dc.DrawEllipse(brush, null, new Point(x, cy), r, r);
                dc.Pop();
            }
        }

        public static void Light(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double a = Math.Min(Math.Min(y, h - y), 2.8 * energy);
            var surface = Swell(w, h, y, a, time * 6);
            dc.PushOpacity(0.46 + 0.46 * energy);
            dc.DrawEllipse(Aura, null, new Point(w * 0.5, y), w, 16);
            dc.Pop();
            dc.DrawGeometry(Sunlight, SunRim, surface);
            dc.PushClip(surface);
            // Diagonal shafts sweep upward through the gold fill.
            for (int i = 0; i < 3; i++)
            {
                double t = (time * 0.78 + i / 3.0) % 1;
                double cy = h + 28 - (h - y + 56) * t;
                dc.PushOpacity(Math.Sin(Math.PI * t) * 0.60);
                dc.PushTransform(new RotateTransform(-32, w / 2, cy));
                dc.DrawRectangle(Brushes.White, null, new Rect(-w, cy - 4, 3 * w, 8));
                dc.DrawRectangle(Brushes.White, null, new Rect(-w, cy + 7, 3 * w, 1.4));
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
            Sparkles(dc, Brushes.White, w, h, y, time, energy, true);
        }

        public static void Dark(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double a = Math.Min(Math.Min(y, h - y), 1.8 + 4.5 * energy);
            var edge = Swell(w, h, y, a, time * 5);
            dc.DrawGeometry(Night, Rim, edge);
            dc.PushClip(edge);
            double depth = h - y;
            dc.DrawGeometry(MistViolet, null, Swell(w, h, y + depth * 0.49, 7, time * 4));
            dc.DrawGeometry(Night, null, Swell(w, h, y + depth * 0.53, 6, time * 4 + 0.8));
            Sparkles(dc, Moonlight, w, h, y, time * 0.62, energy, false);
            double r = Math.Min(6, depth * 0.16);
            if (r > 1)
            {
                var center = new Point(w * 0.52 + 3 * Math.Sin(time * 2), y + Math.Min(16, depth * 0.42));
                var cutout = new Point(center.X + 0.51 * r, center.Y - 0.37 * r);
                var crescent = new CombinedGeometry(GeometryCombineMode.Exclude,
                    new EllipseGeometry(center, r, r), new EllipseGeometry(cutout, r * 0.94, r * 0.94));
                dc.DrawGeometry(Moon, null, crescent);
            }
            dc.Pop();
        }

        public static void Wind(DrawingContext dc, double w, double h, double y, double time)
        {
            double lift = Math.Min(3.8, Math.Min(y, h - y));
            double tilt = lift * Math.Sin(4.5 * time);
            var body = new StreamGeometry();
            using (var path = body.Open())
            {
                path.BeginFigure(new Point(0, h), true, true);
                path.LineTo(new Point(0, y + tilt), false, false);
                path.BezierTo(new Point(w * 0.45, y + lift), new Point(w * 0.6, y - lift),
                    new Point(w, y - tilt), false, false);
                path.LineTo(new Point(w, h), false, false);
            }
            body.Freeze();
            dc.DrawGeometry(Mist, null, new RectangleGeometry(new Rect(0, y, w, h - y)));
            dc.DrawGeometry(Breeze, null, body);
            dc.PushClip(body);
            // Curled gusts drift through the fill at different speeds.
            for (int i = 0; i < 6; i++)
            {
                double cy = y + 13 + 23 * i + 2.5 * Math.Sin(4 * time + i);
                if (cy > h + 9) break;
                double x = ((time * (0.66 + 0.09 * (i % 3)) + 0.52 + 0.38 * i) % 1) * (w + 46) - 10;
                var lines = new StreamGeometry();
                using (var path = lines.Open())
                {
                    path.BeginFigure(new Point(x - 34, cy + 4), false, false);
                    path.BezierTo(new Point(x - 24, cy + 5), new Point(x - 11, cy), new Point(x, cy), true, true);
                    path.BezierTo(new Point(x + 9, cy), new Point(x + 7, cy - 10), new Point(x + 1, cy - 8), true, true);
                    path.QuadraticBezierTo(new Point(x - 2, cy - 7), new Point(x - 1, cy - 5), true, true);
                }
                dc.DrawGeometry(null, Gust, lines);
                dc.DrawLine(Trail, new Point(x - 22, cy + 7), new Point(x - 4, cy + 4));
                dc.DrawLine(Trail, new Point(x - 25, cy - 3), new Point(x - 15, cy - 5));
            }
            dc.Pop();
        }

        public static void Fire(DrawingContext dc, double w, double h, double y, double time)
        {
            double height = h - y;
            double scale = Math.Min(1, Math.Min(height / 14, y / 11));
            // Two offset flame fronts. Keep the average outer edge near the volume mark.
            DrawFlames(dc, Flame, w, h, y + 5 * scale, 13 * scale, time, 5);
            double inset = Math.Min(height * 0.43, 18);
            DrawFlames(dc, Core, w, h, y + inset, Math.Min(12, inset), time + 1.7, 4);
            if (scale <= 0) return;
            for (int i = 0; i < 5; i++)
            {
                double age = (time * (0.9 + 0.13 * i) + i * 0.37) % 1;
                double x = w * (0.12 + 0.19 * i) + 2 * Math.Sin(time * 7 + i);
                double r = scale * (1 - age);
                dc.DrawEllipse(Ember, null, new Point(x, y - (3 + age * 22) * scale), r, 1.8 * r);
            }
        }

        private static void DrawFlames(DrawingContext dc, Brush brush, double w, double h,
                                       double baseline, double size, double time, int count)
        {
            double step = w / count;
            var shape = new StreamGeometry();
            using (var path = shape.Open())
            {
                path.BeginFigure(new Point(0, h), true, true);
                path.LineTo(new Point(0, baseline), false, false);
                for (int i = 0; i < count; i++)
                {
                    double x = step * i;
                    double offset = time * 8.2 + i * 2.3;
                    double length = size * (0.83 + 0.26 * Math.Sin(offset) + 0.12 * Math.Sin(1.7 * offset));
                    double tip = x + step * (0.52 + 0.3 * Math.Sin(offset * 0.7));
                    path.BezierTo(new Point(x + step * 0.06, baseline - length * 0.44),
                        new Point(x + step * 0.66, baseline - length * 0.48),
                        new Point(tip, baseline - length), false, false);
                    path.BezierTo(new Point(tip + step * 0.48, baseline - length * 0.52),
                        new Point(x + step * 0.61, baseline - length * 0.35),
                        new Point(x + step, baseline), false, false);
                }
                path.LineTo(new Point(w, h), false, false);
            }
            shape.Freeze();
            dc.DrawGeometry(brush, null, shape);
        }
    }
}
