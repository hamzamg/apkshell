using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace Svg
{
    /// <summary>
    /// Refuses drawings that would keep GDI+ busy for too long. A GDI+ call cannot be stopped,
    /// so the cost of each one is estimated first. Renders run one at a time, so the clock is static.
    /// </summary>
    internal static class SvgWork
    {
        /// <summary>Most milliseconds one drawing may take.</summary>
        public const int MaxMilliseconds = 2000;

        // GDI+ flattens every curve to lines, also outside the drawing.
        private const double MaxLines = 200000;
        // Pixel rows times the square of the outlines that cross a row: the time to sort them.
        private const double MaxSorting = 1.5e8;
        // Rows of rectangles in one clip region.
        private const double MaxClipRows = 300000;

        private const float Farthest = 1e6f;

        private static long _end = long.MaxValue;

        public static void Start(long milliseconds)
        {
            _end = Stopwatch.GetTimestamp() + Math.Min(milliseconds, MaxMilliseconds) * Stopwatch.Frequency / 1000;
        }

        public static void Stop() => _end = long.MaxValue;

        public static void CheckTime()
        {
            if (Stopwatch.GetTimestamp() > _end) throw new InvalidDataException("the drawing takes too long");
        }

        public static void CheckFill(GraphicsPath path, Matrix transform, float height)
        {
            CheckTime();
            Measure(path, transform, 0, height, out var lines, out var rows, out var corners);
            Limit(lines, rows * rows / Math.Max(height, 1));
        }

        public static void CheckStroke(GraphicsPath path, Matrix transform, float height, float width)
        {
            CheckTime();
            Measure(path, transform, 0, height, out var lines, out var rows, out var corners);
            // The outline of a stroke runs along both sides and around every corner.
            var e = transform.Elements;
            var wide = Math.Min(width * Math.Max(Math.Abs(e[0]) + Math.Abs(e[2]), Math.Abs(e[1]) + Math.Abs(e[3])), height);
            rows = 2 * (rows + corners * wide);
            Limit(4 * lines, rows * rows / Math.Max(height, 1));
        }

        public static void CheckClip(GraphicsPath path, Matrix transform, float low, float high)
        {
            CheckTime();
            Measure(path, transform, low, high, out var lines, out var rows, out var corners);
            Limit(lines, 0);
            if (!(rows <= MaxClipRows)) throw new InvalidDataException("the clip path is too complex");
        }

        /// <summary>Refuses a path that is far out of any drawing, in its own units or in pixels.</summary>
        public static void CheckRange(GraphicsPath path, Matrix transform)
        {
            if (path.PointCount == 0) return;
            if (!InRange(path.GetBounds()) || !InRange(path.GetBounds(transform))) throw new InvalidDataException("a path is out of range");
        }

        private static bool InRange(RectangleF bounds)
        {
            return bounds.Left >= -Farthest && bounds.Top >= -Farthest && bounds.Right <= Farthest && bounds.Bottom <= Farthest;
        }

        // Negated comparisons, so NaN is refused too.
        private static void Limit(double lines, double sorting)
        {
            if (!(lines <= MaxLines) || !(sorting <= MaxSorting)) throw new InvalidDataException("the drawing is too complex");
        }

        // Counts the lines after flattening, and the pixel rows between low and high that they cross.
        private static void Measure(GraphicsPath path, Matrix transform, float low, float high, out double lines, out double rows, out double corners)
        {
            lines = rows = corners = 0;
            if (path.PointCount == 0) return;
            var points = path.PathPoints;
            var types = path.PathTypes;
            transform.TransformPoints(points);
            var start = points[0];
            for (var i = 1; i < points.Length; i++)
            {
                var kind = types[i] & (byte)PathPointType.PathTypeMask;
                if (kind == (byte)PathPointType.Start) start = points[i];
                else
                {
                    corners++;
                    float dx = Math.Abs(points[i].X - points[i - 1].X), dy = Math.Abs(points[i].Y - points[i - 1].Y);
                    lines += kind == (byte)PathPointType.Bezier ? 1 + Math.Sqrt(dx + dy) : 1;
                    rows += Rows(points[i - 1].Y, points[i].Y, low, high);
                }
                // A fill closes every figure.
                if (i + 1 == points.Length || (types[i + 1] & (byte)PathPointType.PathTypeMask) == (byte)PathPointType.Start)
                    rows += Rows(points[i].Y, start.Y, low, high);
            }
        }

        private static double Rows(float a, float b, float low, float high)
        {
            return Math.Abs(Math.Min(Math.Max(a, low), high) - Math.Min(Math.Max(b, low), high));
        }
    }
}
