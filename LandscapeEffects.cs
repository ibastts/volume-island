using System;
using System.Windows;
using System.Windows.Media;

namespace VolumeIsland
{
    internal static partial class ElementEffects
    {
        private static readonly Brush Sahara = Gradient(0xA03E53, 0xFF992A, 0xFFEA76);
        private static readonly Brush SunGold = Gradient(0xFFFFDD, 0xFFF379, 0xFFC023);
        private static readonly Pen SandRim = new Pen(new SolidColorBrush(Rgb(0xFFDE62)), 1.1);
        private static readonly Brush Ochre = Gradient(0xFFB529, 0xCD5B0C, 0x9D370C);
        private static readonly Brush SandShade = Gradient(0xA43925, 0x702133, 0x421530);
        private static readonly Brush LastDune = Gradient(0x662232, 0x3D142D, 0x220E26);
        private static readonly Brush PyramidLight = Gradient(0xFFEA89, 0xFFB837, 0xCB590D);
        private static readonly Brush PyramidDark = Gradient(0xA74725, 0x7E2828, 0x541627);
        private static readonly Geometry PyramidFace = Geometry.Parse("M-17,0 L0,-23 6,0 Z");
        private static readonly Geometry PyramidSide = Geometry.Parse("M0,-23 L18,0 5,0 Z");
        private static readonly Pen Kites = new Pen(LastDune, 0.92) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        private static void Pyramid(DrawingContext dc, double x, double y, double size)
        {
            dc.PushTransform(new TranslateTransform(x, y));
            dc.PushTransform(new ScaleTransform(size, size));
            dc.DrawGeometry(PyramidLight, null, PyramidFace);
            dc.DrawGeometry(PyramidDark, null, PyramidSide);
            dc.Pop();
            dc.Pop();
        }

        public static void Dunes(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double d = h - y;
            BeginSky(dc, w, h, y, time * 3.4, energy, Sahara, SandRim);
            double size = Math.Min(1, d / 48);
            var sun = new Point(28 + size * Math.Sin(time * 2), d * 0.345);
            dc.DrawEllipse(WarmGlow, null, sun, 25 * size, 28 * size);
            dc.DrawEllipse(SunGold, null, sun, 10.5 * size, 10.5 * size);
            for (int i = 0; i < 3; i++)
            {
                double x = (i == 1 ? 35 : 7) + 7 * Math.Sin(time * 2 + i);
                dc.PushOpacity(0.48);
                dc.DrawEllipse(SunGold, null, new Point(x, d * (0.27 + 0.07 * i)), 12, size * 0.64);
                dc.Pop();
            }

            // The flock glides across the sun with staggered wingbeats.
            for (int i = 0; i < 3; i++)
            {
                double age = (time * 0.31 + 0.25 + 0.092 * i) % 1;
                double x = age * 56 - 6;
                double cy = d * (0.165 + i * 0.044) + size * 2 * Math.Sin(age * 7 + i);
                double span = size * (2 + 0.47 * i);
                double wing = span * (0.45 + 0.36 * Math.Sin(time * 12 + 1.7 * i));
                dc.PushOpacity(size);
                dc.DrawLine(Kites, new Point(x, cy), new Point(x - span, cy - wing));
                dc.DrawLine(Kites, new Point(x, cy), new Point(x + span, cy - wing));
                dc.Pop();
            }

            double ridge = Math.Min(1, d / 78);
            dc.DrawGeometry(Ochre, null, Swell(44, d, d * 0.59, 7 * ridge, time * 1.3));
            Pyramid(dc, 35, d * 0.697, 0.77 * ridge);
            Pyramid(dc, 16, d * 0.73, 1.17 * ridge);
            for (int i = 0; i < 3; i++)
            {
                double level = d * (0.68 + 0.104 * i);
                double lift = ridge * (6.5 + 1.4 * Math.Sin(time * 3 + i));
                var crest = Swell(44, d, level, lift, time * (1.8 + i) + i * 2.4);
                dc.DrawGeometry(i == 0 ? Ochre : i == 1 ? SandShade : LastDune, i == 2 ? null : SandRim, crest);
            }
            for (int i = 0; i < 14; i++)
            {
                double age = (time * (0.78 + (i % 4) * 0.14) + i * 0.618) % 1;
                double cy = d * (0.72 + 0.07 * (i % 4)) - size * 7 * Math.Sin(age * Math.PI + i);
                dc.PushOpacity(Math.Sin(age * Math.PI) * size * (0.65 + 0.35 * energy));
                dc.DrawEllipse(SunGold, null, new Point(age * 48 - 2, cy), 0.77 + i % 3 * 0.5, 0.38);
                dc.Pop();
            }
            EndSky(dc);
        }

        private static readonly Brush EmeraldWood = Gradient(0x052B30, 0x3EAE50, 0x062B2A);
        private static readonly Pen GroveRim = new Pen(new SolidColorBrush(Rgb(0xBFFF7E)), 1.1);
        private static readonly Brush FernShadow = Gradient(0x177C46, 0x074436, 0x082529);
        private static readonly Brush Bark = Gradient(0x092B2B, 0x031D22, 0x011019);
        private static readonly Brush MossBank = Gradient(0x2CAF56, 0x0D5643, 0x031622);
        private static readonly Brush GlowCap = Gradient(0xF4FFA2, 0x82FC67, 0x20C868);
        private static readonly Brush FireflyGlow = new RadialGradientBrush(
            Color.FromArgb(245, 220, 255, 77), Color.FromArgb(0, 167, 255, 45));
        private static readonly Brush Clearing = new RadialGradientBrush(
            Color.FromArgb(244, 250, 255, 138), Color.FromArgb(0, 132, 239, 74));
        private static readonly Brush Shafts = new LinearGradientBrush(
            Color.FromArgb(170, 249, 255, 180), Color.FromArgb(0, 186, 255, 92), 90);
        private static readonly Geometry Trunk = Geometry.Parse(
            "M-3,-3 H7 Q4,18 6,29 L16,17 23,15 16,20 7,35 Q5,60 9,78 L16,89 9,87 4,85 0,91 -4,87 Z");
        private static readonly Geometry CanopyEdge = Geometry.Parse(
            "M-4,-2 H48 V21 Q43,27 39,20 Q32,24 32,15 Q27,15 25,7 Q21,14 16,11 Q14,21 7,18 Q2,27 -4,23 Z");
        private static readonly Geometry ForestRay = Geometry.Parse("M0,0 L2,0 -11,69 -23,69 Z");
        private static readonly Geometry ForestFloor = Geometry.Parse(
            "M0,0 V-6 Q6,-4 10,-8 L14,-5 12,-9 17,-6 18,-8 20,-5 23,-6 26,-5 " +
            "31,-10 30,-6 37,-9 36,-6 44,-7 V0 Z");
        private static readonly Geometry MushroomStem = Geometry.Parse("M-2,0 Q1,-4 -1,-10 H1 Q3,-6 1,0 Z");
        private static readonly Geometry MushroomCap = Geometry.Parse(
            "M-6,-9 Q-5,-15 0,-15 Q5,-15 6,-9 Q0,-7 -6,-9 Z");

        private static void Mushroom(DrawingContext dc, double x, double cy, double size, double tilt)
        {
            dc.PushTransform(new TranslateTransform(x, cy));
            dc.PushTransform(new RotateTransform(tilt));
            dc.PushTransform(new ScaleTransform(size, size));
            dc.DrawEllipse(FireflyGlow, null, new Point(0, -10), 11, 10);
            dc.DrawGeometry(GlowCap, null, MushroomStem);
            dc.DrawGeometry(GlowCap, null, MushroomCap);
            dc.DrawEllipse(Glint, null, new Point(0, -9), 5.5, 0.95);
            dc.DrawEllipse(Glint, null, new Point(-2, -12), 1.02, 0.92);
            dc.DrawEllipse(Glint, null, new Point(2, -11.5), 0.7, 0.7);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        public static void Grove(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double d = h - y;
            BeginSky(dc, w, h, y, time * 4, energy, EmeraldWood, GroveRim);
            double size = Math.Min(1, d / 58);
            double sway = Math.Sin(time * 3);
            dc.DrawEllipse(Clearing, null, new Point(23 + sway * 3, d * 0.46), 23, d * 0.45);
            dc.PushTransform(new ScaleTransform(1, d / 100));
            for (int i = 0; i < 4; i++)
            {
                bool left = i % 2 == 0;
                double x = i < 2 ? 11 : 0;
                dc.PushTransform(new TranslateTransform(left ? x : 44 - x, 0));
                dc.PushTransform(new ScaleTransform((left ? 1 : -1) * (i < 2 ? 0.61 : 1), 1));
                dc.PushOpacity(i < 2 ? 0.55 : 1);
                dc.DrawGeometry(i < 2 ? FernShadow : Bark, null, Trunk);
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            for (int i = 0; i < 3; i++)
            {
                dc.PushTransform(new TranslateTransform(20 + i * 5.6 + sway, 6));
                dc.PushTransform(new RotateTransform(4 * Math.Sin(time * 2.2 + i)));
                dc.DrawGeometry(Shafts, null, ForestRay);
                dc.Pop();
                dc.Pop();
            }
            dc.PushTransform(new TranslateTransform(1.45 * sway, 3));
            dc.DrawGeometry(FernShadow, null, CanopyEdge);
            dc.Pop();
            dc.PushTransform(new TranslateTransform(-sway, -2));
            dc.DrawGeometry(Bark, null, CanopyEdge);
            dc.Pop();
            dc.Pop();
            dc.DrawGeometry(MossBank, null, Swell(44, d, d * 0.74, 6 * size, 1.5));
            dc.DrawGeometry(Bark, null, Swell(44, d, d * 0.82, 4 * size, -1.2));
            Mushroom(dc, 21, d * 0.865, size * (1.2 + 0.04 * sway), -9 + 3 * sway);
            Mushroom(dc, 26, d * 0.875, 0.78 * size, 16 - sway * 4);
            Mushroom(dc, 15, d * 0.86, 0.54 * size, -20);
            dc.PushTransform(new TranslateTransform(0, d));
            dc.PushTransform(new ScaleTransform(1, d / 60));
            dc.DrawGeometry(Bark, null, ForestFloor);
            dc.Pop();
            dc.Pop();
            for (int i = 0; i < 14; i++)
            {
                double age = (i * 0.618 + time * (0.27 + 0.065 * (i % 5))) % 1;
                double blink = 0.55 + 0.45 * Math.Sin(time * 7.8 + i * 1.7);
                double x = 5 + (i * 11.3) % 33 + 4 * Math.Sin(5 * time + i * 2.3);
                var p = new Point(x, d * (1 - age));
                double r = (0.44 + 0.85 * blink) * Math.Min(1, d / 16);
                dc.PushOpacity(Math.Sin(Math.PI * age) * (0.8 + 0.2 * energy));
                dc.DrawEllipse(FireflyGlow, null, p, r * (2 + 2.5 * size), r * (2 + 2.5 * size));
                dc.DrawEllipse(Glint, null, p, r, r);
                dc.Pop();
            }
            EndSky(dc);
        }

        private static readonly Brush CoastSky = Gradient(0x0A1735, 0x42658B, 0xC5D4DE);
        private static readonly Pen CoastRim = new Pen(new SolidColorBrush(Rgb(0xC5EEFF)), 1.05);
        private static readonly Brush SurfBlue = Gradient(0x5794B0, 0x215581, 0x0D2345);
        private static readonly Brush ShelfRock = Gradient(0x233652, 0x0D1936, 0x040D21);
        private static readonly Brush BeaconWhite = new LinearGradientBrush(Rgb(0xFFFAEC), Rgb(0x91ABC8), 0);
        private static readonly Brush BeaconRed = new LinearGradientBrush(Rgb(0xFF6858), Rgb(0x9F2041), 0);
        private static readonly Brush SearchLight = new LinearGradientBrush(
            Color.FromArgb(255, 255, 252, 204), Color.FromArgb(0, 255, 211, 127), 0);
        private static readonly Brush LampHalo = new RadialGradientBrush(
            Color.FromArgb(255, 255, 241, 141), Color.FromArgb(0, 255, 195, 67));
        private static readonly Geometry BeaconBeam = Geometry.Parse("M0,-1 L45,-11 45,11 0,1 Z");
        private static readonly Geometry TowerWall = Geometry.Parse("M-3,3 H3 L6,31 H-6 Z");
        private static readonly Geometry TowerPaint = Geometry.Parse(
            "M-3.4,7 H3.4 L4.1,13 H-4.1 Z M-4.8,19 H4.8 L5.5,25 H-5.5 Z M-5,-3 L0,-7 5,-3 Z");
        private static readonly Geometry Headland = Geometry.Parse(
            "M0,0 V-13 L6,-15 10,-21 17,-19 19,-22 26,-16 30,-15 32,-9 39,-6 44,-8 V0 Z");
        private static readonly Geometry RocksFace = Geometry.Parse(
            "M4,-10 L10,-21 17,-19 10,-18 Z M14,-8 L19,-22 26,-16 20,-17 Z M25,-5 L30,-15 32,-9 30,-12 Z");

        public static void Lighthouse(DrawingContext dc, double w, double h, double y, double time, double energy)
        {
            double d = h - y;
            BeginSky(dc, w, h, y, time * 4.7, energy, CoastSky, CoastRim);
            double size = Math.Min(1, d / 76);
            double moon = Math.Min(1, d / 48);
            Stars(dc, d * 0.48, time);
            var lunar = new Point(30, d * 0.185);
            dc.DrawEllipse(BlueMist, null, lunar, 14 * moon, 14 * moon);
            dc.DrawEllipse(Starlight, null, lunar, 5.4 * moon, 5.4 * moon);
            for (int i = 0; i < 4; i++)
            {
                double x = (i % 2 == 0 ? 9 : 32) + Math.Sin(2 * time + i) * 8;
                dc.PushOpacity(0.3);
                dc.DrawEllipse(BeaconWhite, null, new Point(x, d * (0.19 + 0.07 * i)), 15, 1.3 * moon);
                dc.Pop();
            }
            dc.DrawRectangle(SurfBlue, null, new Rect(0, d * 0.65, 44, d * 0.35));
            for (int i = 0; i < 8; i++)
            {
                double drift = Math.Sin(time * 8 + i * 1.9);
                dc.PushOpacity(0.72 - 0.08 * i);
                dc.DrawEllipse(Starlight, null, new Point(30 + 2 * drift, d * (0.665 + i * 0.024)),
                    6 + 2.4 * drift, moon * 0.52);
                dc.Pop();
            }
            for (int i = 0; i < 2; i++)
            {
                var wave = Swell(44, d, d * (0.78 + i * 0.075), 3.6 * moon, time * 6 + i * 2);
                dc.DrawGeometry(SurfBlue, CoastRim, wave);
            }

            double cx = 22 - 6 * size;
            double lamp = d * 0.8 - 29 * size;
            dc.PushTransform(new TranslateTransform(cx, lamp));
            dc.PushTransform(new ScaleTransform(Math.Sqrt(size), size));
            dc.DrawGeometry(BeaconWhite, null, TowerWall);
            dc.DrawGeometry(BeaconRed, null, TowerPaint);
            dc.DrawRectangle(ShelfRock, null, new Rect(-5.5, 2, 11, 1.9));
            dc.DrawRectangle(ShelfRock, null, new Rect(-3.7, -3, 7.4, 5));
            dc.DrawRectangle(ShelfRock, null, new Rect(-0.92, 14.5, 1.84, 3));
            dc.DrawRectangle(Glint, null, new Rect(-2.35, -2.6, 4.7, 4.2));
            dc.Pop();

            // Opposing beams shorten as they turn toward the viewer.
            double phase = time * 4.7;
            double sweep = Math.Cos(phase);
            double reach = Math.Max(0.01, Math.Abs(sweep));
            for (int side = -1; side <= 1; side += 2)
            {
                dc.PushOpacity(0.66 + 0.32 * side * Math.Sin(phase));
                dc.PushTransform(new ScaleTransform(reach * side * Math.Sqrt(moon), moon * (0.5 + 0.5 * reach)));
                dc.DrawGeometry(SearchLight, null, BeaconBeam);
                dc.Pop();
                dc.Pop();
            }
            double glow = moon * (6 + 5 * (1 - reach) + 2 * energy);
            dc.DrawEllipse(LampHalo, null, new Point(0, 0), glow, glow);
            dc.DrawEllipse(Glint, null, new Point(0, 0), 2.3 * moon, 2.3 * moon);
            dc.Pop();

            dc.PushTransform(new TranslateTransform(0, d));
            dc.PushTransform(new ScaleTransform(1, d / 100));
            dc.DrawGeometry(ShelfRock, null, Headland);
            dc.DrawGeometry(SurfBlue, null, RocksFace);
            dc.Pop();
            dc.Pop();
            EndSky(dc);
        }
    }
}
