using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Svg
{
    /// <summary>Keeps clip outlines small: GDI+ stores a region as one row of rectangles per pixel line.</summary>
    internal static class ClipLimits
    {
        // In pixels of the drawing. Icons are at most 4096 pixels wide, so the crop cannot be seen.
        private const float Low = -1024f, High = 5120f;

        /// <summary>Intersects the clip of the renderer with the path.</summary>
        public static void Apply(ISvgRenderer renderer, GraphicsPath path)
        {
            using (var transform = renderer.Transform)
            {
                SvgWork.CheckClip(path, transform, Low, High);
                var bounds = path.PointCount == 0 ? RectangleF.Empty : path.GetBounds(transform);
                if (bounds.Left >= Low && bounds.Top >= Low && bounds.Right <= High && bounds.Bottom <= High)
                {
                    using (var region = new Region(path)) renderer.SetClip(region, CombineMode.Intersect);
                    return;
                }
                SvgWork.CheckRange(path, transform);

                using (var cropped = Crop(path, transform))
                using (var identity = new Matrix())
                using (var region = new Region(cropped))
                {
                    renderer.Transform = identity;
                    renderer.SetClip(region, CombineMode.Intersect);
                    renderer.Transform = transform;
                }
            }
        }

        private static GraphicsPath Crop(GraphicsPath path, Matrix transform)
        {
            var result = new GraphicsPath(path.FillMode);
            using (var flat = (GraphicsPath)path.Clone())
            {
                flat.Flatten(transform);
                var points = flat.PathPoints;
                var types = flat.PathTypes;
                for (int start = 0, i = 1; i <= points.Length; i++)
                {
                    if (i < points.Length && (types[i] & (byte)PathPointType.PathTypeMask) != (byte)PathPointType.Start) continue;
                    var figure = new List<PointF>(new ArraySegment<PointF>(points, start, i - start));
                    figure = Cut(figure, p => p.X - Low, p => new PointF(Low, p.Y));
                    figure = Cut(figure, p => High - p.X, p => new PointF(High, p.Y));
                    figure = Cut(figure, p => p.Y - Low, p => new PointF(p.X, Low));
                    figure = Cut(figure, p => High - p.Y, p => new PointF(p.X, High));
                    if (figure.Count > 2) result.AddPolygon(figure.ToArray());
                    start = i;
                }
            }
            return result;
        }

        // Sutherland-Hodgman: keeps the part of a closed figure on the inner side of one edge.
        private static List<PointF> Cut(List<PointF> figure, Func<PointF, float> inside, Func<PointF, PointF> onEdge)
        {
            var kept = new List<PointF>(figure.Count);
            for (int i = 0; i < figure.Count; i++)
            {
                PointF a = figure[i == 0 ? figure.Count - 1 : i - 1], b = figure[i];
                float da = inside(a), db = inside(b);
                if (da >= 0 != db >= 0)
                {
                    float t = da / (da - db);
                    kept.Add(onEdge(new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t)));
                }
                if (db >= 0) kept.Add(b);
            }
            return kept;
        }
    }
}
