using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Xml;

namespace ApkShell {
    /// <summary>Draws the XML drawables of .apk and .aab files; one instance per reader.</summary>
    internal sealed class XmlDrawableRenderer {
        private const int MaxDepth = 8;
        private static readonly string[] AdaptiveLayers = { "background", "foreground" };

        private readonly Func<string, XmlDocument> _load;
        private readonly Func<string, Size, Bitmap> _image;
        private readonly Action<string> _log;
        private readonly string _unknownPaint;
        private readonly DrawableLayerBudget _budget = new DrawableLayerBudget();
        private int _depth;

        /// <summary>unknownPaint fills paths whose color cannot be read; null leaves them out.</summary>
        public XmlDrawableRenderer(Func<string, XmlDocument> load, Func<string, Size, Bitmap> image, Action<string> log, string unknownPaint) {
            _load = load;
            _image = image;
            _log = log;
            _unknownPaint = unknownPaint;
        }

        /// <summary>Starts a new icon with a full layer budget.</summary>
        public void Begin() => _budget.Reset();

        /// <summary>Counts one more layer of the current icon.</summary>
        public void Take(string layer) => _budget.Take(layer);

        public Bitmap Render(string path, Size size) {
            // Drawables may name each other or themselves.
            if (_depth >= MaxDepth) throw new InvalidOperationException("drawable xml reference nesting too deep at " + path);
            _depth++;
            try {
                XmlElement root = _load(path).DocumentElement;
                DbgLog.W("GETIMG xml " + path + " kind=" + root.Name);
                return Draw(root, size);
            } finally {
                _depth--;
            }
        }

        private Bitmap Draw(XmlElement root, Size size) {
            switch (root.Name) {
                case "adaptive-icon": return AdaptiveIcon(root, size);
                case "vector": return Svg(VectorDrawableToSvg.Translate(root, _load, _unknownPaint), size);
                case "shape": return Svg(VectorDrawableToSvg.TranslateShape(root, size), size);
                case "layer-list": return LayerList(root, size);
                case "bitmap": return BitmapDrawable(root, size);
            }
            throw new NotSupportedException("unsupported drawable <" + root.Name + ">");
        }

        // One render at a time: PointsPerInch is shared by the whole process.
        private static readonly object SvgLock = new object();

        private Bitmap Svg(string svg, Size size) => DrawSvg(svg, size, _budget.Left);

        internal static Bitmap DrawSvg(string svg, Size size, long milliseconds) {
            lock (SvgLock) {
                // Svg.NET caches the system DPI, which differs per host process.
                int before = global::Svg.SvgDocument.PointsPerInch;
                global::Svg.SvgDocument.PointsPerInch = 96;
                global::Svg.SvgWork.Start(milliseconds);
                try {
                    var document = global::Svg.SvgDocument.FromSvg<global::Svg.SvgDocument>(svg);
                    using (Bitmap rendered = document.Draw(size.Width, size.Height)) return new Bitmap(rendered);
                } finally {
                    global::Svg.SvgWork.Stop();
                    global::Svg.SvgDocument.PointsPerInch = before;
                }
            }
        }

        private Bitmap LayerList(XmlElement list, Size size) => Compose(size, g => {
            foreach (XmlElement item in list.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "item"))
                using (Bitmap layer = Layer(item, size))
                using (Bitmap scaled = Utility.ResizeBitmap(layer, size))
                    if (scaled != null) g.DrawImage(scaled, 0, 0);
        });

        private Bitmap Layer(XmlElement item, Size size) {
            if (item.HasAttribute("drawable")) return _image(item.GetAttribute("drawable"), size);
            XmlElement child = item.ChildNodes.OfType<XmlElement>().FirstOrDefault();
            if (child == null) throw new InvalidOperationException("layer-list item without a drawable");
            _budget.Take(child.Name);
            return Draw(child, size);
        }

        private Bitmap BitmapDrawable(XmlElement element, Size size) {
            string source = element.GetAttribute("src");
            Bitmap bitmap = source == "" ? null : _image(source, size);
            if (bitmap == null) throw new InvalidOperationException("bitmap drawable without an image: " + source);
            return element.GetAttribute("round").Equals("true", StringComparison.OrdinalIgnoreCase)
                ? AdaptiveIconMask.Apply(bitmap, AdaptiveIconMask.Shape.Circle)
                : bitmap;
        }

        private Bitmap AdaptiveIcon(XmlElement icon, Size size) {
            // Launchers show the center 72 of 108 dp, so layers are drawn 1.5 times larger.
            var layerSize = new Size(size.Width + size.Width / 2, size.Height + size.Height / 2);
            IconDecodeLimits.ValidateRenderTarget(layerSize, "adaptive icon layer");
            return AdaptiveIconMask.Apply(Compose(size, g => {
                foreach (string name in AdaptiveLayers) {
                    string drawable = icon.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == name)?.GetAttribute("drawable");
                    // A layer that fails throws, so the caller falls back to the older bitmap icon.
                    if (!string.IsNullOrEmpty(drawable)) AdaptiveLayer(g, drawable, layerSize, size);
                }
            }));
        }

        // A layer is a drawable, or a plain color.
        private void AdaptiveLayer(Graphics g, string drawable, Size layerSize, Size size) {
            Bitmap layer = null;
            try {
                layer = _image(drawable, layerSize);
            } catch (Exception ex) when (ex is not OutOfMemoryException) {
                _log("adaptive layer drawable failed: " + ex.Message.Split('\n')[0]);
            }
            if (layer == null) {
                using (var brush = new SolidBrush(VectorDrawableToSvg.ParseColor(drawable))) g.FillRectangle(brush, 0, 0, size.Width, size.Height);
                return;
            }
            using (layer) {
                float scale = Math.Max(size.Width * 1.5f / layer.Width, size.Height * 1.5f / layer.Height);
                float width = layer.Width * scale, height = layer.Height * scale;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                // Pixel units, so the DPI stored in the layer cannot change its size.
                g.DrawImage(layer, new RectangleF((size.Width - width) / 2, (size.Height - height) / 2, width, height),
                    new RectangleF(0, 0, layer.Width, layer.Height), GraphicsUnit.Pixel);
            }
        }

        private static Bitmap Compose(Size size, Action<Graphics> draw) {
            var bitmap = new Bitmap(size.Width, size.Height);
            try {
                using (Graphics g = Graphics.FromImage(bitmap)) draw(g);
                return bitmap;
            } catch {
                bitmap.Dispose();
                throw;
            }
        }
    }
}
