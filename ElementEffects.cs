using System;
using System.Windows;
using System.Windows.Media;

namespace VolumeIsland
{
    internal static class ElementEffects
    {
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

        private static readonly Brush Lagoon = Gradient(0x54F4ED, 0x0CBFE6, 0x007CBF);
        private static readonly Brush Ocean = Gradient(0x14CDF1, 0x087CED, 0x062877);
        private static readonly Brush Deep = Gradient(0x0C5CD1, 0x0641A8, 0x041855);
        private static readonly Brush Spindrift = new SolidColorBrush(Rgb(0xE7FFFF));
        private static readonly Brush Scales = new SolidColorBrush(Rgb(0xB4FAFF));
        private static readonly Pen Bubble = new Pen(new SolidColorBrush(Color.FromArgb(175, 168, 250, 255)), 0.62);
        private static readonly Pen Surf = new Pen(Spindrift, 1.45) { LineJoin = PenLineJoin.Round };
        private static readonly Geometry Fish = Geometry.Parse("M-4,0 Q0,-4.2 5,0 Q0,4.2 -4,0 Z");
        private static readonly Geometry Tail = Geometry.Parse("M-3,0 L-6,-2.3 Q-5.2,0 -6,2.3 Z");
        private static readonly Brush Sunbeam = new LinearGradientBrush(
            Colors.White, Color.FromArgb(0, 255, 255, 255), new Point(0, 0), new Point(0, 1));
        private static readonly Geometry Beam = Geometry.Parse("M0,0 L5,0 15,78 -4,78 Z");

        public static void Water(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double depth = h - y;
            double size = Math.Min(1, depth / 30);
            double phase = time * 4.8;
            double crest = Math.Min(Math.Min(y / 10, depth / 15), 0.45 + 0.55 * energy);
            double drift = w * 0.48 + w * 0.13 * Math.Sin(phase);
            double lip = crest * (8.5 + 1.5 * Math.Sin(phase + 0.7));
            double reach = (9 + 2 * Math.Cos(phase)) * Math.Min(1, crest * 3);
            double swell = 4.4 * crest;

            // The receding wave is visible through the hollow under the breaking lip.
            dc.DrawGeometry(Lagoon, null, Swell(w, h, y, swell, -phase * 0.84));
            var wave = new StreamGeometry();
            using (var path = wave.Open())
            {
                path.BeginFigure(new Point(0, h), true, true);
                path.LineTo(new Point(0, y + swell), false, false);
                path.BezierTo(new Point(drift * 0.58, y + swell), new Point(drift * 0.5, y - lip),
                              new Point(drift, y - lip), true, true);
                path.BezierTo(new Point(drift + 6, y - lip), new Point(drift + reach, y - lip * 0.6),
                              new Point(drift + reach, y - lip * 0.06), true, true);
                path.BezierTo(new Point(drift + reach - 4, y - lip * 0.57), new Point(drift - 2, y - lip * 0.3),
                              new Point(drift + 2, y + lip * 0.58), true, true);
                path.BezierTo(new Point(drift + 6, y + lip * 1.04), new Point(w - 4, y + swell),
                              new Point(w, y + swell * 0.4), true, true);
                path.LineTo(new Point(w, h), false, false);
            }
            wave.Freeze();
            dc.DrawGeometry(Ocean, Surf, wave);
            dc.PushClip(wave);

            // Refracted light and two currents move independently beneath the surface.
            dc.PushOpacity(0.14 * size);
            for (int i = 0; i < 3; i++)
            {
                dc.PushTransform(new TranslateTransform(8 + 15 * i + 4 * Math.Sin(phase + i), y - 9));
                dc.PushTransform(new RotateTransform(16 + 5 * Math.Sin(time * 2 + i)));
                dc.DrawGeometry(Sunbeam, null, Beam);
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
            dc.PushOpacity(0.48);
            dc.DrawGeometry(Deep, null, Swell(w, h, y + 0.58 * depth, 7 * size, phase * 0.85));
            dc.Pop();
            dc.DrawGeometry(Deep, null, Swell(w, h, y + 0.79 * depth, 5 * size, -phase));

            for (int i = 0; i < 10; i++)
            {
                double age = (time * (0.53 + i % 3 * 0.12) + i * 0.381) % 1;
                double x = w * (0.11 + 0.78 * ((i * 0.63) % 1)) + 2.1 * Math.Sin(phase + i);
                double cy = h - depth * age;
                double r = size * (0.8 + (i % 3) * 0.5);
                dc.PushOpacity(Math.Sin(age * Math.PI));
                dc.DrawEllipse(null, Bubble, new Point(x, cy), r, r);
                dc.DrawEllipse(Brushes.White, null, new Point(x - r * 0.32, cy - r * 0.34), r * 0.26, r * 0.26);
                dc.Pop();
            }

            // A small shoal swims with the current, each tail beating out of phase.
            for (int i = 0; i < 3; i++)
            {
                double x = w * (0.62 - i * 0.17) + 7 * Math.Sin(time * 2.6 - i * 0.4);
                double cy = y + depth * (i == 0 ? 0.50 : i == 1 ? 0.68 : 0.35);
                double scale = size * (1.08 - 0.18 * i);
                dc.PushTransform(new TranslateTransform(x, cy + size * 2 * Math.Sin(phase + i)));
                dc.PushTransform(new ScaleTransform(scale, scale));
                dc.PushTransform(new RotateTransform(-9 + 9 * Math.Cos(phase + i)));
                dc.DrawGeometry(Scales, null, Fish);
                dc.DrawEllipse(Deep, null, new Point(2.3, -0.25), 0.47, 0.47);
                dc.PushTransform(new ScaleTransform(0.7 + 0.3 * Math.Sin(time * 16 + i), 1, -3, 0));
                dc.DrawGeometry(Scales, null, Tail);
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();

            // Foam follows the crest. Spray fades before it falls back into the water.
            for (int i = 0; i < 7; i++)
            {
                double u = i / 6.0;
                double r = (1.35 + 0.55 * Math.Sin(phase * 2 + i)) * crest;
                var center = new Point(drift - 4 + 12 * u, y - lip * (1 - 1.8 * Math.Pow(u - 0.35, 2)));
                dc.DrawEllipse(Spindrift, null, center, 1.25 * r, r);
                double age = (time * 1.5 + i * 0.37) % 1;
                double drop = (0.45 + i % 3 * 0.32) * crest * Math.Sin(Math.PI * age);
                var spray = new Point(drift + age * (9 + i * 1.5),
                                      y - lip * (1 - age * age) - 4 * age * (1 - age) * (4 + i) * crest);
                dc.DrawEllipse(Spindrift, null, spray, drop, 1.28 * drop);
            }
        }

        private static readonly Pen CloudEdge = new Pen(new SolidColorBrush(Rgb(0xD5C6FF)), 1.1);
        private static readonly Brush Storm = Gradient(0x9360FF, 0x5326CE, 0x281166);
        private static readonly Brush Thunderhead = Gradient(0xECE5FF, 0xAE91FF, 0x7857D0);
        private static readonly Brush Nimbus = Gradient(0x9A76F4, 0x5336AC, 0x261955);
        private static readonly Brush Flash = new RadialGradientBrush(
            Color.FromArgb(240, 255, 236, 128), Color.FromArgb(0, 245, 126, 255));
        private static readonly Pen Halo = new Pen(new SolidColorBrush(Color.FromArgb(100, 255, 172, 74)), 7)
            { LineJoin = PenLineJoin.Round };
        private static readonly Pen Corona = new Pen(new SolidColorBrush(Rgb(0xFFDC55)), 3.2)
            { LineJoin = PenLineJoin.Miter, MiterLimit = 2.2 };
        private static readonly Pen Arc = new Pen(Brushes.White, 1.3) { LineJoin = PenLineJoin.Round };
        private static readonly Pen Rain = new Pen(new SolidColorBrush(Rgb(0xB6CCFF)), 0.83)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        private static readonly Pen Branch = new Pen(new SolidColorBrush(Rgb(0xFFF3A9)), 0.8);

        // The lower edge of a bank of storm clouds is made of overlapping lobes.
        private static void StormCloud(DrawingContext dc, Brush brush, double y, double x, double size)
        {
            var cloud = new StreamGeometry();
            using (var path = cloud.Open())
            {
                path.BeginFigure(new Point(x, y - 22), true, true);
                path.LineTo(new Point(x, y), false, false);
                for (int i = 0; i < 5; i++)
                {
                    double r = i % 2 == 0 ? 9 : 6;
                    double d = r * size;
                    path.BezierTo(new Point(x + 1, y + d), new Point(x + 2 * r - 1, y + d),
                                  new Point(x + r * 2, y), false, false);
                    x += 2 * r;
                }
                path.LineTo(new Point(x, y - 22), false, false);
            }
            cloud.Freeze();
            dc.DrawGeometry(brush, null, cloud);
        }

        public static void Lightning(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double depth = h - y;
            double size = Math.Min(1, depth / 38);
            double phase = time * 5;
            double crest = Math.Min(Math.Min(y, depth), 4.5 * size);
            double drift = Math.Sin(phase) * 4;
            var clouds = new StreamGeometry();
            using (var line = clouds.Open())
            {
                double x = w * 0.48 + drift;
                line.BeginFigure(new Point(0, h), true, true);
                line.LineTo(new Point(0, y + 0.6 * crest), false, false);
                line.BezierTo(new Point(2, y - crest), new Point(x - 11, y - crest),
                              new Point(x - 9, y), true, true);
                line.BezierTo(new Point(x - 7, y - 2.2 * crest), new Point(x + 6, y - 2.2 * crest),
                              new Point(x + 8, y + 0.1 * crest), true, true);
                line.BezierTo(new Point(x + 11, y - 0.86 * crest), new Point(w - 1, y - 0.76 * crest),
                              new Point(w, y + 0.64 * crest), true, true);
                line.LineTo(new Point(w, h), false, false);
            }
            clouds.Freeze();
            dc.DrawGeometry(Storm, CloudEdge, clouds);
            dc.PushClip(clouds);
            // Slanted rain accelerates toward the base, with two different depth planes.
            for (int i = 0; i < 20; i++)
            {
                double age = (time * (1.65 + 0.27 * (i % 4)) + i * 0.617) % 1;
                double x = ((i * 0.347) % 1) * (w + 12) - 12 * age;
                double cy = y + depth * (0.14 + 0.86 * age * age);
                double length = (3 + i % 4) * size;
                dc.PushOpacity((i % 2 == 0 ? 0.9 : 0.48) * Math.Sin(Math.PI * age));
                dc.DrawLine(Rain, new Point(x, cy), new Point(x - length * 0.39, cy + length));
                dc.Pop();
            }
            StormCloud(dc, Thunderhead, y + 7 * size, -13 + drift, size);
            StormCloud(dc, Nimbus, y + 2 * size, -5 - drift, size);

            double origin = y + 8 * size;
            double height = h - origin;
            double reach = Math.Min(1, height / 62);
            double bend = Math.Sin(phase * 1.48);
            double cx = w * 0.5;
            var start = new Point(cx + drift * size, origin);
            var end = new Point(cx + 4 * bend * size, h - 2 * size);
            var upper = new Point(cx - (9 + 3 * bend) * reach, origin + height * 0.37);
            var lower = new Point(cx + (8 + 3 * Math.Cos(phase)) * reach, origin + height * 0.62);
            double pulse = Math.Pow(0.5 + 0.5 * Math.Cos(phase * 1.75), 4);
            double charge = 0.47 + 0.33 * energy + 0.2 * pulse;
            dc.PushOpacity(charge);
            dc.DrawEllipse(Flash, null, start, 20, 18);
            dc.DrawEllipse(Flash, null, end, 22, 14);
            dc.Pop();

            double complexity = Math.Min(1, Math.Max(0, (height - 21) / 20));
            var bolt = new StreamGeometry();
            using (var path = bolt.Open())
            {
                path.BeginFigure(start, false, false);
                double kink = reach * complexity;
                path.LineTo(new Point(cx - 3 * kink, origin + height * 0.16), true, false);
                path.LineTo(new Point(cx + kink, origin + height * 0.19), true, false);
                path.LineTo(upper, true, false);
                path.LineTo(new Point(cx + reach * (6 + bend), origin + height * 0.32), true, false);
                path.LineTo(new Point(cx - 5 * reach, origin + height * 0.65), true, false);
                path.LineTo(new Point(cx + (lower.X - cx) * complexity, lower.Y), true, false);
                path.LineTo(new Point(cx - 2 * reach, origin + height * 0.84), true, false);
                path.LineTo(end, true, false);
            }
            bolt.Freeze();
            dc.PushOpacity(charge);
            dc.DrawGeometry(null, Halo, bolt);
            dc.Pop();
            dc.DrawGeometry(null, Corona, bolt);
            dc.DrawGeometry(null, Arc, bolt);
            dc.PushOpacity(complexity);
            for (int i = 0; i < 2; i++)
            {
                Point p = i == 0 ? upper : lower;
                double dx = (i == 0 ? -1 : 1) * reach * (8 + 2 * Math.Sin(phase * 2 + i));
                double dy = height * 0.22;
                var fork = new StreamGeometry();
                using (var path = fork.Open())
                {
                    path.BeginFigure(p, false, false);
                    path.LineTo(new Point(p.X + dx * 0.72, p.Y + dy * 0.24), true, false);
                    path.LineTo(new Point(p.X + dx * 0.43, p.Y + dy * 0.55), true, false);
                    path.LineTo(new Point(p.X + dx, p.Y + dy), true, false);
                }
                dc.DrawGeometry(null, Branch, fork);
            }
            dc.Pop();
            dc.Pop();
        }

        private static readonly Brush Soil = Gradient(0xD97A36, 0x964123, 0x48212A);
        private static readonly Brush Bedrock = Gradient(0x813723, 0x502332, 0x251729);
        private static readonly Brush Moss = Gradient(0xCAFC56, 0x84D337, 0x318243);
        private static readonly Brush Canopy = Gradient(0x0A6857, 0x154D3C, 0x213127);
        private static readonly Brush Sap = Gradient(0xFFF7B1, 0xFFCD74, 0xF69745);
        private static readonly Brush Amber = Gradient(0xFFF49E, 0xFFB123, 0xE5541F);
        private static readonly Brush Honey = new SolidColorBrush(Rgb(0xFF932D));
        private static readonly Brush Glint = new SolidColorBrush(Rgb(0xFFFFCA));
        private static readonly Brush WarmGlow = new RadialGradientBrush(
            Color.FromArgb(203, 255, 169, 27), Color.FromArgb(0, 255, 117, 0));
        private static readonly Geometry SeedRoot = Geometry.Parse("M20,0 Q28,30 19,62 Q32,30 24,0 Z");

        // The underground illustration uses a 44 x 100 view box. Tapered roots
        // follow the seedling, while the crystals stay anchored to the floor.
        private static readonly Geometry Shelf = Geometry.Parse(
            "M0,16 L9,24 21,19 35,26 44,22 V30 L34,33 21,24 9,28 0,21 Z " +
            "M0,48 L12,43 27,53 44,42 V48 L28,58 11,47 0,53 Z");
        private static readonly Geometry Cavern = Geometry.Parse(
            "M0,56 L11,60 18,68 32,61 44,60 V100 H0 Z");
        private static readonly Geometry Roots = Geometry.Parse(
            "F1 M19,0 C19,13 29,15 22,27 S16,44 24,54 Q28,59 22,71 " +
            "Q31,60 26,52 C21,42 18,42 25,28 S24,11 24,0 Z " +
            "M24,17 Q12,14 7,36 Q13,18 24,20 Z M11,25 Q8,23 3,24 Q9,24 11,27 Z " +
            "M23,27 Q33,26 38,11 Q31,23 23,24 Z M32,21 Q39,22 41,29 Q39,20 33,20 Z " +
            "M20,42 Q31,37 37,47 Q32,34 20,39 Z M22,50 Q9,50 7,64 Q12,51 24,53 Z " +
            "M15,52 Q10,49 6,43 Q9,51 14,54 Z M26,57 Q33,55 35,61 Q32,54 26,55 Z");
        private static readonly Geometry Turf = Geometry.Parse(
            "M0,1 Q5,-2 10,0 Q15,-2 21,-1 Q28,-3 35,0 Q39,-1 44,1 V5 " +
            "Q41,4 37,7 Q33,10 30,6 Q27,3 23,6 Q18,10 14,6 Q10,4 8,6 Q4,8 0,5 Z");
        private static readonly Geometry Blade = Geometry.Parse("M0,0 Q-1,-11 15,-10 Q14,3 0,0 Z");
        private static readonly Geometry BladeFold = Geometry.Parse("M0,0 Q6,-6 15,-10 Q14,3 0,0 Z");
        private static readonly Geometry Stem = Geometry.Parse("M-1.3,0 Q-2,-6 1,-10 Q0,-5 1.3,0 Z");
        private static readonly Geometry Quartz = Geometry.Parse("M0,-18 L5,-12 4,0 -4,0 -5,-12 Z");
        private static readonly Geometry Facet = Geometry.Parse("M0,-18 L5,-12 4,0 0,0 1,-11 Z");
        private static readonly Geometry Crown = Geometry.Parse("M0,-18 L1,-11 -5,-12 Z");

        private static void Crystal(DrawingContext dc, double x, double angle, double size)
        {
            dc.PushTransform(new TranslateTransform(x, 0));
            dc.PushTransform(new RotateTransform(angle));
            dc.PushTransform(new ScaleTransform(size, size));
            dc.DrawGeometry(Amber, null, Quartz);
            dc.DrawGeometry(Honey, null, Facet);
            dc.DrawGeometry(Glint, null, Crown);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        public static void Earth(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            // Keep the sprout visible under the rounded cap even at 100%.
            double ground = Math.Max(y, Math.Min(h * 0.5, 24));
            double depth = h - ground;
            double size = Math.Min(1, depth / 22);
            double pulse = 0.5 + 0.5 * Math.Sin(time * 8);
            dc.PushTransform(new TranslateTransform(0, ground));
            dc.PushTransform(new ScaleTransform(w / 44, 1));
            if (ground > y)
                dc.DrawRectangle(Canopy, null, new Rect(0, y - ground, 44, ground - y + 1));

            dc.PushTransform(new ScaleTransform(1, depth / 100));
            dc.DrawRectangle(Soil, null, new Rect(0, 0, 44, 100));
            dc.PushOpacity(0.36 * Math.Min(1, depth / 42));
            dc.DrawGeometry(Honey, null, Shelf);
            dc.Pop();
            dc.DrawGeometry(Bedrock, null, Cavern);
            double branching = Math.Min(1, Math.Max(0, (depth - 21) / 22));
            dc.PushOpacity(size * (1 - branching));
            dc.DrawGeometry(Sap, null, SeedRoot);
            dc.Pop();
            dc.PushOpacity(branching);
            dc.DrawGeometry(Sap, null, Roots);
            // A soft glint climbs through the roots toward the leaves.
            double travel = (time * 1.45) % 1;
            dc.PushClip(Roots);
            dc.PushOpacity(Math.Sin(Math.PI * travel));
            dc.DrawRectangle(Glint, null, new Rect(0, 72 - travel * 77, 44, 9));
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();

            double gems = Math.Min(1, Math.Max(0, (depth - 23) / 39));
            if (gems > 0)
            {
                dc.PushTransform(new TranslateTransform(22, depth));
                dc.PushTransform(new ScaleTransform(gems, gems));
                dc.DrawEllipse(WarmGlow, null, new Point(0, -11), 16 + pulse * 6, 24);
                Crystal(dc, -3, -32, 1 + 0.1 * pulse);
                Crystal(dc, 3, 34, 0.9 - 0.1 * pulse);
                double height = 1.48 + 0.1 * pulse + Math.Max(0, depth - 76) * 0.012;
                Crystal(dc, 0, 5, height);
                double shine = 0.5 + 2.2 * pulse;
                Point tip = new Point(1.5 * height, -17.8 * height);
                dc.DrawEllipse(Glint, null, tip, 0.48, shine * 1.6);
                dc.DrawEllipse(Glint, null, tip, shine, 0.48);
                dc.Pop();
                dc.Pop();
            }

            dc.PushTransform(new ScaleTransform(1, size));
            dc.DrawGeometry(Moss, null, Turf);
            dc.Pop();

            // The two halves open at different angles as the shoot springs up.
            double grow = Math.Sqrt(size) * (1 - 0.28 * energy + 0.09 * Math.Sin(time * 9) * energy);
            dc.PushTransform(new TranslateTransform(22, 0));
            dc.PushTransform(new RotateTransform(7 * Math.Sin(time * 5)));
            dc.PushTransform(new ScaleTransform(grow, grow));
            dc.DrawGeometry(LeafGold, null, Stem);
            for (int i = 0; i < 2; i++)
            {
                dc.PushTransform(new TranslateTransform(0, i == 0 ? -9 : -6));
                dc.PushTransform(new ScaleTransform(i == 0 ? 1 : -0.83, i == 0 ? 1 : 0.83));
                dc.PushTransform(new RotateTransform(8 + 10 * Math.Sin(time * 6 + i) - 22 * energy));
                dc.DrawGeometry(LeafGold, null, Blade);
                dc.DrawGeometry(i == 0 ? LeafGreen : LeafShade, null, BladeFold);
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
            dc.Pop();
            for (int i = 0; i < 6; i++)
            {
                double age = (time * (0.8 + i * 0.12) + 0.38 * i) % 1;
                double x = 22 + (i % 2 == 0 ? -1 : 1) * (11 + 3 * (i % 3) + 3 * Math.Sin(time * 6 + i));
                double cy = -age * 25 * size;
                double r = size * Math.Sin(age * Math.PI) * (0.72 + 0.4 * energy);
                dc.DrawEllipse(Glint, null, new Point(x, cy), r, r);
                if (i % 3 == 0)
                    dc.DrawEllipse(Glint, null, new Point(x, cy), r * 0.35, r * 2.8);
            }
            dc.Pop();
            dc.Pop();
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

        private static readonly Brush Breeze = Gradient(0x58EB8C, 0x0CA669, 0x004F43);
        private static readonly Brush LeafGold = new SolidColorBrush(Rgb(0xEEFF80));
        private static readonly Brush LeafGreen = new SolidColorBrush(Rgb(0x85F442));
        private static readonly Brush LeafShade = new SolidColorBrush(Rgb(0x26A652));
        private static readonly Brush Air = new LinearGradientBrush(
            Rgb(0xF6FFDC), Rgb(0x75FFD5), new Point(0, 0), new Point(1, 1));
        private static readonly Geometry Leaf = Geometry.Parse("M-5,0 Q-1,-6 5,-1 Q2,5 -5,0 Z");
        private static readonly Geometry LeafFold = Geometry.Parse("M-5,0 Q1,0 5,-1 Q2,5 -5,0 Z");
        private static readonly Pen Foam = new Pen(new SolidColorBrush(Rgb(0xC1FFD5)), 1.2);
        private static readonly Pen Thread = new Pen(Brushes.White, 0.7);

        public static void Wind(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double depth = h - y;
            double size = Math.Min(1, depth / 32);
            double lift = Math.Min(Math.Min(y, depth), 3 + energy * 3);
            var surface = Swell(w, h, y, lift, time * 6);
            dc.DrawGeometry(Breeze, Foam, surface);
            dc.PushClip(surface);
            // A single helix narrows as it descends. The back turns are translucent.
            double turns = 1.05 + size * 1.35 + depth / 32;
            double spin = time * 8;
            for (int side = 0; side < 2; side++)
            {
                var ribbon = new StreamGeometry();
                using (var path = ribbon.Open())
                {
                    int segments = (int)(turns * 32);
                    bool drawing = false;
                    for (int i = 0; i <= segments; i++)
                    {
                        double t = (double)i / segments;
                        double theta = t * turns * 2 * Math.PI + spin;
                        double z = Math.Cos(theta);
                        if (side == 1 && z < 0) { drawing = false; continue; }
                        double radius = Math.Sqrt(size) * w * (0.46 - 0.37 * t);
                        double cx = w / 2 + 5 * t * Math.Sin(6 * t + time * 3);
                        double cy = y + 2 + t * (depth - 3);
                        var pt = new Point(cx + radius * Math.Sin(theta), cy + radius * 0.17 * z);
                        if (!drawing) path.BeginFigure(pt, false, false);
                        else path.LineTo(pt, true, true);
                        drawing = true;
                    }
                }
                ribbon.Freeze();
                dc.PushOpacity(side == 0 ? 0.24 : 0.86);
                dc.DrawGeometry(null, side == 0 ? BackTurn : FrontTurn, ribbon);
                if (side == 1)
                {
                    dc.PushTransform(new TranslateTransform(0, -2.6 * size));
                    dc.DrawGeometry(null, Thread, ribbon);
                    dc.Pop();
                }
                dc.Pop();
            }
            dc.Pop();

            // Leaves spiral upward, banking as they pass the viewer.
            for (int i = 0; i < 6; i++)
            {
                double age = (time * 0.87 + i / 6.0) % 1;
                double theta = time * 7.2 + i * 2.4;
                double z = Math.Cos(theta);
                double scale = Math.Sqrt(size) * (0.86 + 0.22 * z);
                double x = w / 2 + Math.Sin(theta) * (7 + age * 11);
                double cy = h - age * (depth + 15 * size) + 2 * Math.Sin(theta * 2);
                dc.PushOpacity(Math.Min(1, Math.Sin(Math.PI * age) * 2.6));
                dc.PushTransform(new TranslateTransform(x, cy));
                dc.PushTransform(new RotateTransform(-24 + 42 * Math.Sin(theta + 0.5)));
                dc.PushTransform(new ScaleTransform(scale, scale * (0.76 + 0.24 * z)));
                dc.DrawGeometry(i % 2 == 0 ? LeafGold : LeafGreen, null, Leaf);
                dc.DrawGeometry(LeafShade, null, LeafFold);
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
        }

        private static readonly Pen BackTurn = new Pen(Air, 2.9);
        private static readonly Pen FrontTurn = new Pen(Air, 1.65)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        private static readonly Brush Dawn = Gradient(0xFFBE42, 0xFF8C27, 0xFE5928);
        private static readonly Brush Cloud = Gradient(0xFFFDF0, 0xFFDF97, 0xFFAE45);
        private static readonly Brush Sunshine = new SolidColorBrush(Rgb(0xFFFFED));
        private static readonly Brush Rays = new SolidColorBrush(Rgb(0xFFF8AE));
        private static readonly Brush Burst = new RadialGradientBrush(
            new GradientStopCollection {
                new GradientStop(Rgb(0xFFFFFF), 0),
                new GradientStop(Rgb(0xFFFB8F), 0.29),
                new GradientStop(Color.FromArgb(0, 255, 213, 45), 1) });
        private static readonly Pen SunRim = new Pen(Brushes.White, 1.2);

        private static void CloudBank(DrawingContext dc, double h, double y, double drift,
                                      double size, double opacity)
        {
            // Merged scallops form a single, continuous bank of clouds.
            var bank = new StreamGeometry();
            using (var path = bank.Open())
            {
                double x = -15 + drift;
                path.BeginFigure(new Point(x, h + 1), true, true);
                path.LineTo(new Point(x, y), false, false);
                for (int i = 0; i < 6; i++)
                {
                    double r = i % 3 == 1 ? 11 : 6;
                    path.BezierTo(new Point(x + 1, y - r * size), new Point(x + 2 * r - 1, y - r * size),
                        new Point(x + 2 * r, y), false, false);
                    x += 2 * r;
                }
                path.LineTo(new Point(x, h + 1), false, false);
            }
            dc.PushOpacity(opacity);
            dc.DrawGeometry(Cloud, null, bank);
            dc.Pop();
        }

        public static void Light(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double depth = h - y;
            double size = Math.Min(1, depth / 39);
            double a = Math.Min(Math.Min(y, depth), 2.8 * energy);
            var surface = Swell(w, h, y, a, time * 6);
            dc.DrawGeometry(Dawn, SunRim, surface);
            dc.PushClip(surface);
            double cx = w / 2 + 2.4 * Math.Sin(time * 2.7);
            double cy = y + depth * 0.37 + 1.8 * size * Math.Cos(time * 4);
            var sun = new Point(cx, cy);
            double radius = Math.Min(depth * 0.28, Math.Sqrt(size) * (6.8 + energy * 1.6));
            // The long shafts and the short pointed rays turn in opposite directions.
            for (int layer = 0; layer < 2; layer++)
            {
                var rays = new StreamGeometry();
                using (var path = rays.Open())
                {
                    int n = layer == 0 ? 10 : 12;
                    for (int i = 0; i < n; i++)
                    {
                        double theta = 2 * Math.PI * i / n + time * (layer == 0 ? -0.54 : 0.94);
                        double dx = Math.Cos(theta), dy = Math.Sin(theta);
                        double length = layer == 0 ? h * 1.5 : radius * (i % 2 == 0 ? 2.15 : 1.6);
                        double half = layer == 0 ? 0.23 * length : 1.45 * size;
                        double start = layer == 0 ? 0 : radius + 1.5 * size;
                        double end = layer == 0 ? length : start;
                        path.BeginFigure(new Point(cx + dx * (layer == 0 ? 0 : length),
                                                   cy + dy * (layer == 0 ? 0 : length)), true, true);
                        path.LineTo(new Point(cx + dx * end - dy * half, cy + dy * end + dx * half), false, false);
                        path.LineTo(new Point(cx + dx * end + dy * half, cy + dy * end - dx * half), false, false);
                    }
                }
                dc.PushOpacity(layer == 0 ? 0.27 : 0.98);
                dc.DrawGeometry(layer == 0 ? Rays : Sunshine, null, rays);
                dc.Pop();
                if (layer == 0) dc.DrawEllipse(Burst, null, sun, radius * 3.2, radius * 3.2);
            }
            dc.DrawEllipse(Brushes.White, null, sun, radius, radius);
            CloudBank(dc, h, y + depth * 0.77, -5 + 7 * Math.Sin(time * 2.9), size, 0.62);
            CloudBank(dc, h, y + depth * 0.9, 5 + 6 * Math.Cos(time * 3.8), size, 1);
            dc.Pop();
            dc.PushOpacity(size);
            Sparkles(dc, Sunshine, w, h, y, time, energy, true);
            dc.Pop();
        }

        private static readonly Brush Abyss = Gradient(0x232733, 0x0E1017, 0x030306);
        private static readonly Brush StormCloudBack = Gradient(0xC8D2E8, 0x383F52, 0x0A0C12);
        private static readonly Brush StormAbyss = Gradient(0x1A1D28, 0x090A0F, 0x030306);
        private static readonly Brush Void = new SolidColorBrush(Rgb(0x030306));
        private static readonly Brush DarkSmoke = new RadialGradientBrush(
            new GradientStopCollection {
                new GradientStop(Color.FromArgb(235, 3, 4, 7), 0.68),
                new GradientStop(Color.FromArgb(132, 6, 7, 12), 0.84),
                new GradientStop(Color.FromArgb(0, 10, 12, 18), 1) });
        private static readonly Brush OuterSmoke = new SolidColorBrush(Color.FromArgb(88, 6, 7, 12));
        private static readonly Brush Moonlight = new SolidColorBrush(Rgb(0xF0F4FF));
        private static readonly Brush EclipseGlow = new RadialGradientBrush(
            new GradientStopCollection {
                new GradientStop(Color.FromArgb(242, 255, 255, 255), 0),
                new GradientStop(Color.FromArgb(158, 220, 228, 245), 0.34),
                new GradientStop(Color.FromArgb(54, 134, 146, 175), 0.70),
                new GradientStop(Color.FromArgb(0, 14, 16, 23), 1) });
        private static readonly Brush GodRayFade = new RadialGradientBrush(
            new GradientStopCollection {
                new GradientStop(Color.FromArgb(250, 255, 255, 255), 0.07),
                new GradientStop(Color.FromArgb(165, 232, 238, 250), 0.30),
                new GradientStop(Color.FromArgb(46, 162, 174, 200), 0.66),
                new GradientStop(Color.FromArgb(0, 16, 18, 26), 1) });
        private static readonly Brush CoronaHalo = new RadialGradientBrush(
            new GradientStopCollection {
                new GradientStop(Colors.White, 0.42),
                new GradientStop(Color.FromArgb(232, 245, 248, 255), 0.58),
                new GradientStop(Color.FromArgb(96, 202, 212, 234), 0.78),
                new GradientStop(Color.FromArgb(0, 180, 192, 220), 1) });
        private static readonly Brush InnerCorona = new RadialGradientBrush(
            new GradientStopCollection {
                new GradientStop(Colors.White, 0.76),
                new GradientStop(Color.FromArgb(210, 242, 246, 255), 0.90),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) });
        private static readonly Brush MoonCore = new RadialGradientBrush(
            new GradientStopCollection {
                new GradientStop(Colors.White, 0),
                new GradientStop(Rgb(0xFAFCFF), 0.70),
                new GradientStop(Rgb(0xD8DFEE), 1) }) { GradientOrigin = new Point(0.40, 0.36) };
        private static readonly Brush LunarShade = new RadialGradientBrush(
            Color.FromArgb(36, 112, 122, 146), Color.FromArgb(0, 112, 122, 146));
        private static readonly Brush SilverRim = new LinearGradientBrush(
            new GradientStopCollection {
                new GradientStop(Rgb(0x8E98B0), 0),
                new GradientStop(Rgb(0xF5F8FF), 0.5),
                new GradientStop(Rgb(0x7C869E), 1) }, new Point(0, 0), new Point(1, 0));
        private static readonly Pen Dusk = new Pen(SilverRim, 1.35);
        private static readonly Pen SmokeArc = new Pen(new SolidColorBrush(Color.FromArgb(115, 6, 7, 12)), 1.05)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        private static readonly Geometry ShadowShardA = Geometry.Parse("M-2.4,-0.4 L-0.3,-2.1 2.5,-0.7 1.1,1.8 -1.6,1.5 Z");
        private static readonly Geometry ShadowShardB = Geometry.Parse("M-1.9,-1.4 L1.6,-2.0 2.2,0.8 -0.6,2.2 -2.3,0.5 Z");

        private static StreamGeometry SmokyRing(double baseR, double ox, double oy, double ripple, double time, double phaseShift)
        {
            var ring = new StreamGeometry();
            using (var path = ring.Open())
            {
                const int steps = 64;
                for (int i = 0; i <= steps; i++)
                {
                    double theta = 2 * Math.PI * i / steps;
                    double wave = ripple * (0.42 * Math.Sin(theta * 6 - time * 5.8 + phaseShift)
                                          + 0.34 * Math.Cos(theta * 9 + time * 8.2 - phaseShift)
                                          + 0.24 * Math.Sin(theta * 13 - time * 11.4));
                    double r = baseR + wave + 0.38 * Math.Sin(theta - 0.75);
                    var pt = new Point(ox + r * Math.Cos(theta), oy + r * Math.Sin(theta));
                    if (i == 0) path.BeginFigure(pt, true, true);
                    else path.LineTo(pt, true, true);
                }
            }
            ring.Freeze();
            return ring;
        }

        public static void Dark(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double depth = h - y;
            double a = Math.Min(Math.Min(y, depth), 2 + 4 * energy);
            var surface = Swell(w, h, y, a, time * 5);
            dc.DrawGeometry(Abyss, Dusk, surface);
            dc.PushClip(surface);
            double size = Math.Min(1, depth / 30);
            double cx = w * 0.5 + size * 1.5 * Math.Cos(time * 2.8);
            double cy = y + depth * 0.40 + size * 1.5 * Math.Sin(time * 2.8);
            var center = new Point(cx, cy);
            dc.DrawEllipse(EclipseGlow, null, center, w * 0.96, size * 40);

            // Two overlapping counter-drifting god-ray fans create soft crepuscular shafts.
            for (int layer = 0; layer < 2; layer++)
            {
                var shafts = new StreamGeometry();
                using (var path = shafts.Open())
                {
                    int n = layer == 0 ? 12 : 8;
                    const double reach = 148;
                    double spin = layer == 0 ? -time * 0.32 : time * 0.21 + 0.24;
                    for (int i = 0; i < n; i++)
                    {
                        double theta = 2 * Math.PI * i / n + spin;
                        double dx = Math.Cos(theta), dy = Math.Sin(theta);
                        double half = (layer == 0
                            ? (i % 3 == 0 ? 0.14 : i % 2 == 0 ? 0.08 : 0.11)
                            : (i % 2 == 0 ? 0.17 : 0.09)) * reach;
                        path.BeginFigure(new Point(0, 0), true, true);
                        path.LineTo(new Point(dx * reach - dy * half, dy * reach + dx * half), false, false);
                        path.LineTo(new Point(dx * reach + dy * half, dy * reach - dx * half), false, false);
                    }
                }
                shafts.Freeze();
                dc.PushTransform(new TranslateTransform(cx, cy));
                dc.PushOpacity((layer == 0 ? 0.24 + 0.10 * energy : 0.17 + 0.08 * energy) * size);
                dc.DrawGeometry(GodRayFade, null, shafts);
                dc.Pop();
                dc.Pop();
            }

            // Dark rock/shadow fragments float slowly through the light shafts.
            double outerR = (10.5 + 0.55 * energy) * size;
            for (int i = 0; i < 6; i++)
            {
                double age = (time * (0.30 + 0.07 * (i % 3)) + i * 0.167) % 1;
                double side = i % 2 == 0 ? -1 : 1;
                double angle = -0.52 + (i % 3) * 0.48;
                double dist = outerR * 1.28 + age * (w * 0.38);
                double sx = cx + side * Math.Cos(angle) * dist;
                double sy = cy + Math.Sin(angle) * dist * 1.25 + (i - 2.5) * 3.0 * size;
                double shardScale = size * (0.44 + 0.22 * (i % 3)) * Math.Sin(Math.PI * age);
                dc.PushOpacity(0.78 * Math.Sin(Math.PI * age));
                dc.PushTransform(new TranslateTransform(sx, sy));
                dc.PushTransform(new RotateTransform(time * (28 * side) + i * 53));
                dc.PushTransform(new ScaleTransform(shardScale, shardScale));
                dc.DrawGeometry(Void, null, i % 2 == 0 ? ShadowShardA : ShadowShardB);
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }

            // Moonlit storm clouds roll below the eclipse.
            double mistY = cy + 17 * size + depth * 0.14;
            double amplitude = Math.Min(7.5, depth * 0.085);
            dc.PushOpacity(0.46);
            dc.DrawGeometry(StormCloudBack, null, Swell(w, h, mistY, amplitude, time * 4.1));
            dc.Pop();
            dc.DrawGeometry(StormAbyss, null, Swell(w, h, mistY + 4.2 * size, amplitude * 0.9, time * 4.1 + 1.0));
            dc.PushOpacity(size * 0.88);
            Sparkles(dc, Moonlight, w, h, y, time * 0.72, energy, false);
            dc.Pop();

            // Eclipse: blazing corona, multi-layered smoky black Getsuga ring, radiant full moon core.
            double moonR = 7.3 + 0.35 * energy;
            double ringR = 10.4 + 0.55 * energy;
            double ripple = 0.52 + 0.42 * energy;
            dc.PushTransform(new TranslateTransform(cx, cy));
            dc.PushTransform(new ScaleTransform(size, size));
            Point origin = new Point(0, 0);

            dc.DrawEllipse(CoronaHalo, null, origin, ringR * 1.95, ringR * 1.95);
            dc.DrawEllipse(DarkSmoke, null, new Point(0.35, 0.45), ringR + 2.5, ringR + 2.5);
            dc.DrawGeometry(OuterSmoke, null, SmokyRing(ringR + 1.15, 0.38, 0.46, ripple * 1.05, time, 0.0));

            // Thin tangential dark wisps orbit tightly along the smoky rim.
            for (int i = 0; i < 3; i++)
            {
                double a0 = time * 2.4 + i * 2 * Math.PI / 3;
                double a1 = a0 + 0.85;
                double wr = ringR + 1.45 + 0.35 * Math.Sin(time * 5 + i);
                var wisp = new StreamGeometry();
                using (var path = wisp.Open())
                {
                    var p0 = new Point(wr * Math.Cos(a0), wr * Math.Sin(a0));
                    var pm = new Point((wr + 0.8) * Math.Cos((a0 + a1) * 0.5), (wr + 0.8) * Math.Sin((a0 + a1) * 0.5));
                    var p1 = new Point(wr * Math.Cos(a1), wr * Math.Sin(a1));
                    path.BeginFigure(p0, false, false);
                    path.QuadraticBezierTo(pm, p1, true, true);
                }
                wisp.Freeze();
                dc.DrawGeometry(null, SmokeArc, wisp);
            }

            dc.DrawGeometry(Void, null, SmokyRing(ringR, 0.28, 0.35, ripple * 0.82, time, 2.6));

            dc.DrawEllipse(InnerCorona, null, origin, moonR + 0.95, moonR + 0.95);
            dc.DrawEllipse(MoonCore, null, origin, moonR, moonR);
            dc.PushClip(new EllipseGeometry(origin, moonR, moonR));
            double drift = 1.9 * Math.Sin(time * 1.6);
            dc.DrawEllipse(LunarShade, null, new Point(-2.1 + drift, -1.6), 5.2, 2.7);
            dc.DrawEllipse(LunarShade, null, new Point(2.4 - drift * 0.8, 2.3), 5.8, 3.0);
            dc.Pop();

            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private static readonly Brush Heat = Gradient(0xA41431, 0xC40F1E, 0x6A0829);
        private static readonly Brush Flame = Gradient(0xFF921F, 0xFF4B0D, 0xEC1E16);
        private static readonly Brush Core = Gradient(0xFFED57, 0xFFAA09, 0xFF420A);
        private static readonly Brush WhiteHeat = Gradient(0xFFFFEF, 0xFFFFB0, 0xFFCC3D);
        private static readonly Brush Coal = Gradient(0x7A1724, 0x411024, 0x210E20);
        private static readonly Brush Cinder = Gradient(0xFF7024, 0xFFDE46, 0xFFFBBD);
        private static readonly Brush HeatHaze = new RadialGradientBrush(
            Color.FromArgb(190, 255, 103, 12), Color.FromArgb(0, 255, 39, 8));
        private static readonly Geometry CoalBed = Geometry.Parse(
            "M0,-22 L10,-15 14,-9 7,-4 0,-7 Z M0,-5 L8,-2 15,-7 20,1 H0 Z " +
            "M11,-15 L20,-18 28,-12 24,-6 16,-9 Z M17,-7 L25,-4 32,-8 36,1 H22 Z " +
            "M26,-6 L30,-13 38,-18 44,-14 44,-9 34,-10 Z M34,-8 L44,-7 V1 H38 Z");
        private static readonly Geometry Spark = Geometry.Parse(
            "M0,0 C-3,-2 1,-4 0,-7 C4,-3 1,0 0,0 Z");

        // A broad curling plume between two shorter tongues. Their tips move
        // independently, while the roots of all three stay joined at the coals.
        private static void Plume(DrawingContext dc, Brush brush, double radius, double height,
                                  double phase, double motion)
        {
            double bend = motion * Math.Sin(phase);
            double whip = motion * Math.Sin(phase * 1.47 + 1);
            double left = 0.77 + 0.13 * motion * Math.Sin(phase * 1.3);
            double right = 0.68 + 0.15 * motion * Math.Cos(phase * 1.13);
            var shape = new StreamGeometry();
            using (var p = shape.Open())
            {
                p.BeginFigure(new Point(-0.76, 0), true, true);
                p.BezierTo(new Point(-1.35, -0.33), new Point(-0.61, -0.48),
                    new Point(-0.91 + 0.13 * whip, -left), false, false);
                p.BezierTo(new Point(-0.56, -left + 0.09), new Point(-0.62, -0.49),
                    new Point(-0.39, -0.48), false, false);
                p.BezierTo(new Point(-0.62 + 0.29 * bend, -0.72), new Point(0.27 + 0.36 * whip, -0.81),
                    new Point(-0.06 + 0.32 * bend, -1), false, false);
                p.BezierTo(new Point(0.62 + 0.24 * whip, -0.78), new Point(0.12 + 0.19 * bend, -0.62),
                    new Point(0.46, -0.43), false, false);
                p.BezierTo(new Point(0.63, -0.52), new Point(0.48, -right + 0.14),
                    new Point(0.78 + 0.16 * bend, -right), false, false);
                p.BezierTo(new Point(0.52, -0.47), new Point(1.48, -0.35),
                    new Point(0.71, 0), false, false);
            }
            shape.Freeze();
            dc.PushTransform(new ScaleTransform(radius, height));
            dc.DrawGeometry(brush, null, shape);
            dc.Pop();
        }

        public static void Fire(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double depth = h - y;
            double size = Math.Min(1, depth / 22);
            double motion = 0.46 + 0.54 * energy;
            double phase = time * 11;
            double flicker = motion * Math.Sin(phase * 1.76);
            double lift = Math.Min(y, (9 + 4 * energy + 3 * flicker) * Math.Sqrt(size));
            double height = depth + lift;
            dc.PushTransform(new TranslateTransform(w / 2, h));
            dc.PushTransform(new ScaleTransform(w / 44, 1));

            // Let the outer flames lick the sides without moving the fill at 100%.
            double ripple = Math.Min(y, 9 * size);
            double left = ripple * (0.65 + 0.35 * Math.Sin(phase * 1.3));
            double right = ripple * (0.65 + 0.35 * Math.Cos(phase * 1.6));
            var edge = new StreamGeometry();
            using (var p = edge.Open())
            {
                p.BeginFigure(new Point(-22, 0), true, true);
                p.LineTo(new Point(-22, -depth + left), false, false);
                p.BezierTo(new Point(-17, -depth), new Point(-18, -depth - left * 0.47),
                    new Point(-17, -depth - left), false, false);
                p.QuadraticBezierTo(new Point(-11, -depth), new Point(-11, -depth + left), false, false);
                p.BezierTo(new Point(0, -depth + ripple * 2), new Point(15, -depth + right),
                    new Point(14, -depth - right), false, false);
                p.QuadraticBezierTo(new Point(18, -depth), new Point(22, -depth + right), false, false);
                p.LineTo(new Point(22, 0), false, false);
            }
            edge.Freeze();
            dc.DrawGeometry(Heat, null, edge);
            dc.DrawEllipse(HeatHaze, null, new Point(0, -depth * 0.86), 29, 31 * size);
            double radius = 23 * Math.Sqrt(Math.Min(1, depth / 36));
            Plume(dc, Flame, radius, height, phase, motion);
            Plume(dc, Core, -radius * 0.76, height * (0.78 + 0.055 * flicker), phase - 1.7, motion);
            Plume(dc, WhiteHeat, radius * 0.47, height * (0.51 + 0.075 * motion * Math.Cos(phase)),
                phase + 1.4, motion);

            // Flecks peel away from the sides and fade as they rise past the tips.
            for (int i = 0; i < 11; i++)
            {
                double age = (time * (1.1 + 0.21 * (i % 4)) + i * 0.618) % 1;
                double drift = Math.Sin(phase * 0.64 + i * 2.4);
                double x = (i % 2 == 0 ? -1 : 1) * (15 + 4 * drift - 8 * age * age);
                double cy = -height * (0.18 + age * 0.88) - age * 24 * size;
                double r = size * (0.52 + 0.25 * (i % 3)) * Math.Sin(Math.PI * age);
                dc.PushOpacity(Math.Sin(Math.PI * age));
                dc.PushTransform(new TranslateTransform(x, cy));
                dc.PushTransform(new RotateTransform(26 * drift));
                dc.PushTransform(new ScaleTransform(r, r));
                if (i % 3 == 0)
                    dc.DrawEllipse(HeatHaze, null, new Point(0, -2), 4, 7);
                dc.DrawGeometry(i % 3 == 0 ? WhiteHeat : Cinder, null, Spark);
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }

            double bed = Math.Min(1, depth / 68) * size;
            dc.PushTransform(new TranslateTransform(-22, 0));
            dc.PushTransform(new ScaleTransform(1, bed));
            dc.DrawEllipse(HeatHaze, null, new Point(22, -9), 27, 14 + 3 * flicker);
            dc.DrawGeometry(Coal, null, CoalBed);
            dc.PushOpacity(0.36 + 0.19 * flicker);
            dc.DrawEllipse(HeatHaze, null, new Point(20 + 8 * Math.Sin(phase * 0.6), -8), 13, 8);
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }
    }
}
