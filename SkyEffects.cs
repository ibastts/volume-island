using System;
using System.Windows;
using System.Windows.Media;

namespace VolumeIsland
{
    internal static partial class ElementEffects
    {
        // Draw in a 44-unit viewport, with y = 0 at the current volume mark.
        private static void BeginSky(DrawingContext dc, double w, double h, double y, double phase,
                                     double energy, Brush sky, Pen edge)
        {
            dc.PushTransform(new TranslateTransform(0, y));
            dc.PushTransform(new ScaleTransform(w / 44, 1));
            var line = Swell(44, h - y, 0, Math.Min(Math.Min(y, (h - y) * 0.13), 1 + 2.6 * energy), phase);
            dc.DrawGeometry(sky, edge, line);
            dc.PushClip(line);
        }

        private static void EndSky(DrawingContext dc)
        {
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private static readonly Brush Starlight = new SolidColorBrush(Rgb(0xF2FCFF));
        private static void Stars(DrawingContext dc, double depth, double time)
        {
            int count = 6 + (int)(depth / 4);
            for (int i = 0; i < count; i++)
            {
                double light = 0.61 + 0.39 * Math.Cos(time * (4 + i % 4) + i * 3.7);
                var p = new Point(2 + (i * 17.35 + i * i * 0.37 + 3) % 40, depth * ((0.137 + 0.38196 * i) % 1));
                double r = (i % 6 == 0 ? 0.83 : 0.48) * light;
                dc.DrawEllipse(Starlight, null, p, r, r);
                if (i % 6 != 0) continue;
                dc.DrawEllipse(Starlight, null, p, r * 2.4, r * 0.27);
                dc.DrawEllipse(Starlight, null, p, r * 0.27, r * 3.5);
            }
        }

        private static readonly Brush PolarNight = Gradient(0x070F31, 0x0A426A, 0x199E9C);
        private static readonly Brush PolarGlow = new RadialGradientBrush(
            Color.FromArgb(185, 60, 255, 197), Color.FromArgb(0, 36, 255, 180));
        private static readonly Pen PolarEdge = new Pen(new SolidColorBrush(Rgb(0x80FFE0)), 1.15);
        private static readonly Brush AuroraMint = new LinearGradientBrush(
            Color.FromArgb(0, 48, 255, 160), Color.FromArgb(197, 49, 255, 178), 90);
        private static readonly Brush AuroraViolet = new LinearGradientBrush(
            Color.FromArgb(0, 85, 90, 255), Color.FromArgb(182, 183, 115, 255), 90);
        private static readonly Pen AuroraRay = new Pen(AuroraMint, 1.75);
        private static readonly Pen VioletRay = new Pen(AuroraViolet, 1.8);
        private static readonly Brush Glacier = Gradient(0x4474AA, 0x153A62, 0x092444);
        private static readonly Brush Frost = Gradient(0xEDFFFF, 0xA6E8FF, 0x467BA6);
        private static readonly Brush Fjord = Gradient(0x17888F, 0x09526A, 0x061A3A);
        private static readonly Brush SpruceInk = new SolidColorBrush(Rgb(0x031429));
        private static readonly Geometry Peaks = Geometry.Parse(
            "M0,0 V-13 L7,-18 13,-13 23,-26 32,-12 39,-19 44,-13 V0 Z");
        private static readonly Geometry SnowCaps = Geometry.Parse(
            "M0,-13 L7,-18 13,-13 7,-15 5,-12 6,-16 Z M9,-8 L23,-26 32,-12 24,-19 " +
            "26,-13 21,-18 18,-12 19,-17 Z M30,-10 L39,-19 44,-13 39,-16 38,-12 37,-15 Z");
        private static readonly Geometry Pine = Geometry.Parse(
            "M0,-19 L3,-11 1.6,-11.8 4,-6 2,-7 5,-1 0.8,-2 0.8,1 -0.8,1 -0.8,-2 -5,-1 -2,-7 -4,-6 -1.6,-11.8 -3,-11 Z");

        public static void Aurora(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double d = h - y;
            BeginSky(dc, w, h, y, 4 * time, energy, PolarNight, PolarEdge);
            double foot = d - Math.Min(28, d * 0.24);
            double mountain = Math.Min(1, d / 78);
            double sky = foot - 12 * mountain;
            Stars(dc, sky, time);
            dc.DrawEllipse(PolarGlow, null, new Point(22, sky * 0.89), 32, sky * 0.43);

            // Two independently travelling folds. Each luminous ray fades upward.
            for (int layer = 0; layer < 2; layer++)
            {
                double phase = time * (layer == 0 ? -3.6 : 4.3) + layer;
                var rim = new StreamGeometry();
                using (var path = rim.Open())
                {
                    for (int i = -2; i <= 46; i++)
                    {
                        double fold = Math.Sin(phase + i * 0.122) + 0.32 * Math.Sin(0.25 * i - phase * 1.4);
                        double edge = sky * (0.36 + layer * 0.24 + fold * (0.135 + 0.025 * energy));
                        var p = new Point(i, edge);
                        if (i == -2) path.BeginFigure(p, false, false);
                        else path.LineTo(p, true, true);
                        double length = sky * (0.33 + 0.059 * Math.Cos(i * 1.75 + phase) + 0.06 * fold);
                        dc.DrawLine(layer == 0 ? VioletRay : AuroraRay, new Point(i + 2.5, edge - length), p);
                    }
                }
                dc.PushOpacity(layer == 0 ? 0.32 : 0.84);
                dc.DrawGeometry(null, PolarEdge, rim);
                dc.Pop();
            }

            dc.PushTransform(new TranslateTransform(0, foot));
            dc.PushTransform(new ScaleTransform(1, mountain));
            dc.DrawGeometry(Glacier, null, Peaks);
            dc.DrawGeometry(Frost, null, SnowCaps);
            dc.Pop();
            dc.Pop();
            dc.DrawRectangle(Fjord, null, new Rect(0, foot, 44, d - foot));
            for (int i = 0; i < 7; i++)
            {
                double drift = Math.Sin(7 * time + i * 4.2);
                dc.PushOpacity((0.85 - i * 0.1) * mountain);
                dc.DrawEllipse(PolarGlow, null, new Point(21 + 3 * drift, foot + (d - foot) * (i + 0.6) / 7),
                    15 - i + 3 * drift, 1.7);
                dc.Pop();
            }
            for (int i = 0; i < 8; i++)
            {
                double x = i < 4 ? 2 + 3 * i : 42 - 3 * (i - 4);
                double height = mountain * (1.23 - 0.2 * (i % 4) + 0.18 * Math.Sin(i * 4));
                dc.PushTransform(new TranslateTransform(x, foot + (d - foot) * 0.44));
                dc.PushTransform(new ScaleTransform(Math.Min(0.85, mountain + 0.22), height));
                dc.DrawGeometry(SpruceInk, null, Pine);
                dc.Pop();
                dc.Pop();
            }
            EndSky(dc);
        }

        private static readonly Brush BlossomSky = Gradient(0x671444, 0xEC647E, 0xFFC589);
        private static readonly Brush RoseGlow = new RadialGradientBrush(
            Color.FromArgb(225, 255, 194, 114), Color.FromArgb(0, 253, 97, 115));
        private static readonly Brush PaperSun = Gradient(0xFFFDEC, 0xFFECAF, 0xFFB682);
        private static readonly Brush DistantHill = Gradient(0xC04A6C, 0x812951, 0x5D1E49);
        private static readonly Brush Ink = new SolidColorBrush(Rgb(0x300F32));
        private static readonly Brush PlumLake = Gradient(0xFF996E, 0xB83864, 0x481238);
        private static readonly Brush PetalPink = new SolidColorBrush(Rgb(0xFF96B7));
        private static readonly Brush PetalLight = new SolidColorBrush(Rgb(0xFFE2E5));
        private static readonly Pen PetalRim = new Pen(PetalPink, 1.15);
        private static readonly Geometry Torii = Geometry.Parse(
            "F1 M-16,-26 Q0,-23 16,-26 L14,-22 Q0,-20 -14,-22 Z " +
            "M-13,-18 H13 V-16 H-13 Z M-1.4,-22 H1.4 V-17 H-1.4 Z " +
            "M-9,-22 H-6 L-7.6,0 H-11 Z M6,-22 H9 L11,0 H7.6 Z M-13,-2 H13 V0 H-13 Z");
        private static readonly Geometry Twig = Geometry.Parse(
            "M-2,2 Q5,12 15,10 L24,4 19,10 31,13 17,12 Q8,14 1,9 L8,20 -2,14 Z " +
            "M8,11 L10,8 8,3 12,8 11,12 Z M19,11 L25,16 21,15 17,11 Z");
        private static readonly Geometry Blossom = Geometry.Parse(
            "M0,0 C-5,-1 -3,-5 -0.4,-3 C0,-6 4,-5 3,-2 C6,-1 5,2 2,2 C3,5 -1,5 -1,2 C-4,4 -5,0 0,0 Z");
        private static readonly Geometry Petal = Geometry.Parse("M-2,0 Q-1,-2 2,-0.9 L1.6,0 2,0.55 Q0,2 -2,0 Z");

        public static void Sakura(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double d = h - y;
            BeginSky(dc, w, h, y, time * 3.8, energy, BlossomSky, PetalRim);
            double size = Math.Min(1, d / 35);
            double horizon = d * 0.78;
            var sun = new Point(25 + size * Math.Sin(time * 2), d * 0.46);
            dc.DrawEllipse(RoseGlow, null, sun, 29 * size, 35 * size);
            dc.DrawEllipse(PaperSun, null, sun, 10 * size, 10 * size);
            for (int i = 0; i < 3; i++)
            {
                double x = (i == 1 ? 37 : 6) + 5 * Math.Sin(time * 2.8 + i);
                dc.PushOpacity(0.35);
                dc.DrawEllipse(PetalLight, null, new Point(x, d * (0.36 + i * 0.079)), 13, 0.8 * size);
                dc.Pop();
            }
            dc.DrawGeometry(DistantHill, null, Swell(44, d, d * 0.64, d * 0.112, 1.7 + time * 0.34));
            dc.DrawGeometry(Ink, null, Swell(44, d, d * 0.775, d * 0.031, -1.4));
            dc.DrawRectangle(PlumLake, null, new Rect(0, horizon, 44, d - horizon));
            for (int i = 0; i < 7; i++)
            {
                double ripple = Math.Sin(i * 4 + time * 7);
                double cy = horizon + (i + 0.5) * (d - horizon) / 7;
                dc.PushOpacity(size * (0.9 - i * 0.12));
                dc.DrawEllipse(PaperSun, null, new Point(23 + 2 * ripple, cy), 9 + 3 * ripple - i, 0.84 * size);
                dc.Pop();
            }
            double gate = Math.Min(1, d / 73);
            dc.PushTransform(new TranslateTransform(22, horizon + size));
            dc.PushTransform(new ScaleTransform(Math.Sqrt(gate), gate));
            dc.DrawGeometry(Ink, null, Torii);
            dc.Pop();
            dc.Pop();

            // Blossoms on the foreground branch sway together. Loose petals spin
            // at different speeds and turn edge-on on the way down.
            double branch = Math.Min(1, d / 63);
            dc.PushTransform(new ScaleTransform(Math.Sqrt(branch), branch));
            dc.PushTransform(new RotateTransform(4 * Math.Sin(4 * time) * (0.55 + energy)));
            dc.DrawGeometry(Ink, null, Twig);
            for (int i = 0; i < 7; i++)
            {
                double x = 4 + i * 4.2;
                double cy = i == 0 ? 15 : (i % 2 == 0 ? 12 : 7) + 2 * Math.Cos(i);
                double scale = 0.52 + 0.17 * Math.Sin(i * 3.8);
                dc.PushTransform(new TranslateTransform(x, cy));
                dc.PushTransform(new ScaleTransform(scale, scale));
                dc.DrawGeometry(i % 2 == 0 ? PetalPink : PetalLight, null, Blossom);
                dc.DrawEllipse(BlossomSky, null, new Point(0, 0), 1.2, 1.2);
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
            for (int i = 0; i < 13; i++)
            {
                double age = (time * (0.44 + 0.07 * (i % 5)) + i * 0.618) % 1;
                double theta = time * (5 + i % 3) + i * 2.2;
                double x = 3 + (i * 9.5) % 34 + Math.Sin(theta) * (4 + 3 * energy);
                double scale = Math.Sqrt(size) * (0.72 + 0.21 * (i % 3));
                dc.PushOpacity(Math.Min(1, 4 * Math.Sin(Math.PI * age)));
                dc.PushTransform(new TranslateTransform(x, d * age));
                dc.PushTransform(new RotateTransform(theta * 40));
                dc.PushTransform(new ScaleTransform(scale, scale * (0.25 + 0.75 * Math.Abs(Math.Cos(theta)))));
                dc.DrawGeometry(i % 3 == 0 ? PetalPink : PetalLight, null, Petal);
                dc.Pop();
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            EndSky(dc);
        }

        private static readonly Brush Space = Gradient(0x101239, 0x180C42, 0x020319);
        private static readonly Pen CosmicEdge = new Pen(new SolidColorBrush(Rgb(0xB7A6FF)), 1.2);
        private static readonly Brush BlueMist = new RadialGradientBrush(
            Color.FromArgb(207, 57, 103, 255), Color.FromArgb(0, 32, 19, 190));
        private static readonly Brush MagentaMist = new RadialGradientBrush(
            Color.FromArgb(158, 227, 62, 255), Color.FromArgb(0, 156, 32, 192));
        private static readonly Brush Planet = Gradient(0xFFEBC6, 0xFF8A86, 0x7326A0);
        private static readonly Brush PlanetShade = new RadialGradientBrush(
            new GradientStopCollection {
                new GradientStop(Color.FromArgb(0, 57, 14, 95), 0.57),
                new GradientStop(Color.FromArgb(224, 29, 8, 79), 0.93),
                new GradientStop(Color.FromArgb(235, 18, 3, 65), 1) })
                { Center = new Point(0.19, 0.2), GradientOrigin = new Point(0.19, 0.2), RadiusX = 0.82, RadiusY = 0.82 };
        private static readonly Brush Satellite = new LinearGradientBrush(Rgb(0xFFFFFF), Rgb(0x6478DE), 55);
        private static readonly Brush RingIce = new LinearGradientBrush(
            new GradientStopCollection { new GradientStop(Rgb(0x67CFFF), 0),
                new GradientStop(Rgb(0xFFF6EC), 0.43), new GradientStop(Rgb(0xDCA0FF), 1) }, 0);
        private static readonly Pen InnerRing = new Pen(RingIce, 1.9);
        private static readonly Pen DustRing = new Pen(RingIce, 0.55);
        private static readonly Pen RingHalo = new Pen(new SolidColorBrush(Color.FromArgb(82, 141, 148, 255)), 5);
        private static readonly Pen Belt = new Pen(new SolidColorBrush(Color.FromArgb(110, 255, 233, 202)), 1.45);
        private static readonly Pen Meteor = new Pen(new LinearGradientBrush(
            Color.FromArgb(0, 135, 153, 255), Rgb(0xCAEDFF), 135), 0.98);
        private static readonly Geometry Disk = new EllipseGeometry(new Point(0, 0), 11, 11);
        private static readonly Geometry Bands = Geometry.Parse("M-12,-8 Q0,-3 12,-8 M-12,-4 Q0,1 12,-4 M-12,4 Q0,9 12,4");

        private static void Rings(DrawingContext dc, Point satellite, bool front)
        {
            Point center = new Point(0, 0);
            dc.PushClip(new RectangleGeometry(new Rect(-25, front ? 0 : -12, 50, 12)));
            dc.DrawEllipse(null, RingHalo, center, 18, 4.1);
            dc.DrawEllipse(null, InnerRing, center, 18, 4.1);
            dc.DrawEllipse(null, DustRing, center, 21, 5.1);
            dc.Pop();
            if ((satellite.Y >= 0) == front)
            {
                dc.DrawEllipse(BlueMist, null, satellite, 4.7, 4.7);
                dc.DrawEllipse(Satellite, null, satellite, 1.9, 1.9);
            }
        }

        public static void Cosmos(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double d = h - y;
            BeginSky(dc, w, h, y, time * 3.7, energy, Space, CosmicEdge);
            double size = Math.Min(1, d / 34);
            double drift = 3 * Math.Sin(2 * time);
            dc.DrawEllipse(MagentaMist, null, new Point(42, d * 0.24), 31 + drift, d * 0.39);
            dc.DrawEllipse(BlueMist, null, new Point(4, d * 0.73), 33 - drift, d * 0.42);
            Stars(dc, d, time);
            for (int i = 0; i < 2; i++)
            {
                double age = (0.97 * time + 0.5 * i + 0.24) % 1;
                var head = new Point(52 - 65 * age, (0.015 + i * 0.62) * d + 31 * age * size);
                dc.PushOpacity(size * Math.Sin(age * Math.PI));
                dc.DrawLine(Meteor, new Point(head.X + 14 * size, head.Y - 7 * size), head);
                dc.DrawEllipse(BlueMist, null, head, 3.6, 3.6);
                dc.DrawEllipse(Starlight, null, head, 1, 1);
                dc.Pop();
            }

            double phase = time * 5.4 + 0.35;
            var moon = new Point(16.3 * Math.Cos(phase), 8 * Math.Sin(phase));
            double cy = d * 0.46 + 2.2 * size * Math.Sin(2.8 * time);
            dc.PushTransform(new TranslateTransform(22, cy));
            dc.PushTransform(new ScaleTransform(size, size));
            dc.PushTransform(new RotateTransform(-26 + 5 * Math.Sin(time * 2.5)));
            dc.DrawEllipse(MagentaMist, null, new Point(0, 0), 25 + 3 * energy, 23);
            Rings(dc, moon, false);
            dc.DrawGeometry(Planet, null, Disk);
            dc.PushClip(Disk);
            dc.PushTransform(new TranslateTransform(0, 0.9 * Math.Sin(time * 3)));
            dc.DrawGeometry(null, Belt, Bands);
            dc.Pop();
            dc.Pop();
            dc.DrawGeometry(PlanetShade, null, Disk);
            Rings(dc, moon, true);
            dc.Pop();
            dc.Pop();
            dc.Pop();

            // A second planet below the horizon appears only at higher levels.
            double reveal = Math.Min(1, Math.Max(0, (d - 42) / 44));
            if (reveal > 0)
            {
                Point horizon = new Point(34 + drift, d + 40 - 16 * reveal);
                dc.PushOpacity(reveal);
                dc.DrawEllipse(BlueMist, null, new Point(25, d - 9), 32, 26);
                dc.DrawEllipse(Space, CosmicEdge, horizon, 55, 40);
                dc.Pop();
            }
            EndSky(dc);
        }
    }
}
