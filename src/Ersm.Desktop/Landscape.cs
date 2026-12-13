using System.Windows;
using System.Windows.Media;

namespace Ersm.Desktop;

/// <summary>A decorative skyline drawn in device-independent units.</summary>
public sealed class Landscape : FrameworkElement
{
    protected override void OnRender(DrawingContext dc)
    {
        var random = new Random(23);
        var sky = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
            GradientStops =
            {
                new(Color.FromRgb(21, 27, 28), 0),
                new(Color.FromRgb(31, 40, 40), 0.37),
                new(Color.FromRgb(124, 103, 72), 0.76),
                new(Color.FromRgb(50, 52, 45), 1)
            }
        };
        dc.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        dc.DrawRectangle(sky, null, new Rect(RenderSize));
        var gold = new SolidColorBrush(Color.FromRgb(211, 177, 118));
        var line = new Pen(new SolidColorBrush(Color.FromArgb(75, 221, 191, 136)), 0.7);
        var sun = new Point(158, 161);
        for (int i = 0; i < 85; i++)
        {
            double radius = random.NextDouble() * .85;
            dc.DrawEllipse(gold, null, new Point(random.Next(268), random.Next(40, 190)), radius, radius);
        }
        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(130, 249, 191, 92), Colors.Transparent),
            null, sun, 117, 117);
        dc.DrawEllipse(null, line, sun, 64, 64);
        dc.DrawEllipse(null, line, sun, 59, 59);
        dc.DrawEllipse(null, line, sun, 42, 42);
        dc.DrawEllipse(gold, null, sun, 33, 33);
        dc.DrawLine(line, new Point(158, 43), new Point(158, 216));
        dc.DrawGeometry(gold, null, Geometry.Parse("M158,38 Q158,56 165,56 Q158,56 158,74 Q158,56 151,56 Q158,56 158,38"));

        Ridge(Color.FromRgb(83, 80, 62), 184, 160, 185, 202, 189, 166, 179, 141, 165);
        Ridge(Color.FromRgb(55, 62, 55), 162, 185, 210, 220, 208, 194, 212, 180, 174);
        var stone = new SolidColorBrush(Color.FromRgb(35, 44, 42));
        dc.DrawGeometry(stone, null, Geometry.Parse(
            "M43,228 V177 H40 L47,153 53,177 H51 V187 H58 V158 H55 L61,122 67,158 H64 V170 H68 V136 H66 L73,87 " +
            "80,136 H78 V157 H82 V148 H80 L85,128 90,148 H88 V179 L96,166 103,179 V185 H109 V169 H107 " +
            "L114,141 121,169 H119 V212 L121,223 Z"));
        foreach (int x in new[] { 71, 74, 83, 86, 113 })
            for (int y = x > 90 ? 173 : 161; y <= 182; y += 6)
                if (random.Next(3) > 0)
                    dc.DrawRectangle(gold, null, new Rect(x, y, .9, 2.4));
        Ridge(stone.Color, 212, 200, 183, 197, 223, 238, 222, 236, 212);
        Ridge(Color.FromRgb(24, 33, 33), 237, 217, 240, 261, 263, 246, 218, 203, 191);
        Ridge(Color.FromRgb(16, 23, 24), 216, 244, 258, 269, 279, 285, 271, 237, 222);
        dc.Pop();

        void Ridge(Color color, params int[] heights)
        {
            var shape = new StreamGeometry();
            using (var path = shape.Open())
            {
                path.BeginFigure(new Point(0, ActualHeight), true, true);
                for (int x = 0; x <= 272; x++)
                {
                    int i = Math.Min(x / 34, heights.Length - 2);
                    double y = heights[i] + (heights[i + 1] - heights[i]) * (x - 34 * i) / 34.0;
                    path.LineTo(new Point(x, y + 2 * Math.Sin(x / 4.5) + random.Next(-3, 4)), true, false);
                }
                path.LineTo(new Point(272, ActualHeight), true, false);
            }
            dc.DrawGeometry(new SolidColorBrush(color), null, shape);
        }
    }
}
