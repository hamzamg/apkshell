using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Svg;

namespace ApkShellext2
{
    /// <summary>Converts VectorDrawable pathData into a GDI+ GraphicsPath via Svg.NET.</summary>
    public class VectorDrawableRender
    {
        public static GraphicsPath Convert2Path(string pathdata) {
            GraphicsPath path = new GraphicsPath(FillMode.Alternate);
            try {
                // Svg 3.5 AddToPath(GraphicsPath) breaks relative commands: thread the point ourselves.
                Svg.Pathing.SvgPathSegmentList l = SvgPathBuilder.Parse(pathdata);
                PointF cur = PointF.Empty;
                bool figureOpen = false;
                foreach (Svg.Pathing.SvgPathSegment s in l) {
                    if (s is Svg.Pathing.SvgMoveToSegment) {
                        if (figureOpen)
                            path.CloseFigure();
                        path.StartFigure();
                        figureOpen = true;
                        cur = s.End;
                        continue;
                    }
                    if (!figureOpen) {
                        path.StartFigure();
                        figureOpen = true;
#pragma warning disable CS0618 // SvgPathSegment.Start is flagged "will be removed" in the
                        // pinned Svg 3.5.0 but has no successor API yet; keep reading it as-is
                        if (s.Start.IsEmpty)
                            cur = PointF.Empty;
#pragma warning restore CS0618
                    }
                    if (s is Svg.Pathing.SvgClosePathSegment) {
                        path.CloseFigure();
                        figureOpen = false;
                        cur = (l.Count > 0) ? l[0].End : PointF.Empty;
                        continue;
                    }
                    cur = s.AddToPath(path, cur, l);
                }
            } catch (Exception e){
                Utility.Log(null, "VectorDrawable, d=" + pathdata, e.Message);
            }
            return path;
        }
    }
}
