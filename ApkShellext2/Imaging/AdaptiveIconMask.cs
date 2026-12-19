using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ApkShellext2 {
    // Launcher-style mask for composed adaptive icons; the AdaptiveIconMask setting picks it.
    public static class AdaptiveIconMask {
        public const string SettingName = "AdaptiveIconMask";

        public enum Shape { None, Circle, RoundedSquare, Squircle }

        public static Shape Current {
            get {
                Shape shape;
                string value = Utility.GetSetting(SettingName, "None");
                return Enum.TryParse(value, true, out shape) ? shape : Shape.None;
            }
        }

        public static Bitmap Apply(Bitmap bmp) {
            return Apply(bmp, Current);
        }

        // Multiplies alpha by an anti-aliased mask; the bitmap is changed in place.
        public static Bitmap Apply(Bitmap bmp, Shape shape) {
            if (bmp == null || shape == Shape.None) return bmp;
            int w = bmp.Width, h = bmp.Height;
            using (Bitmap mask = new Bitmap(w, h, PixelFormat.Format32bppArgb)) {
                using (Graphics g = Graphics.FromImage(mask))
                using (GraphicsPath path = Outline(shape, w, h)) {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.FillPath(Brushes.White, path);
                }
                Rectangle all = new Rectangle(0, 0, w, h);
                BitmapData target = bmp.LockBits(all, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                BitmapData alpha = mask.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try {
                    byte[] row = new byte[w * 4];
                    byte[] maskRow = new byte[w * 4];
                    for (int y = 0; y < h; y++) {
                        Marshal.Copy(target.Scan0 + y * target.Stride, row, 0, row.Length);
                        Marshal.Copy(alpha.Scan0 + y * alpha.Stride, maskRow, 0, maskRow.Length);
                        for (int x = 3; x < row.Length; x += 4) row[x] = (byte)(row[x] * maskRow[x] / 255);
                        Marshal.Copy(row, 0, target.Scan0 + y * target.Stride, row.Length);
                    }
                } finally {
                    mask.UnlockBits(alpha);
                    bmp.UnlockBits(target);
                }
            }
            return bmp;
        }

        // Corner radius and exponent approximate common launchers; they are not AOSP constants.
        internal static GraphicsPath Outline(Shape shape, int w, int h) {
            GraphicsPath path = new GraphicsPath();
            if (shape == Shape.Circle) {
                path.AddEllipse(0, 0, w, h);
            } else if (shape == Shape.RoundedSquare) {
                float d = Math.Min(w, h) * 0.36f;
                path.AddArc(0, 0, d, d, 180, 90);
                path.AddArc(w - d, 0, d, d, 270, 90);
                path.AddArc(w - d, h - d, d, d, 0, 90);
                path.AddArc(0, h - d, d, d, 90, 90);
                path.CloseFigure();
            } else {
                const int steps = 256;
                PointF[] points = new PointF[steps];
                for (int i = 0; i < steps; i++) {
                    double t = 2 * Math.PI * i / steps;
                    double c = Math.Cos(t), s = Math.Sin(t);
                    double x = Math.Sign(c) * Math.Pow(Math.Abs(c), 0.5);
                    double y = Math.Sign(s) * Math.Pow(Math.Abs(s), 0.5);
                    points[i] = new PointF((float)((x + 1) * w / 2), (float)((y + 1) * h / 2));
                }
                path.AddPolygon(points);
            }
            return path;
        }
    }
}
