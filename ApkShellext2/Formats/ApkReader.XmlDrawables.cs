using ApkShellext2;
using System.IO.Compression;
using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using WebPWrapper;

namespace ApkQuickReader
{
    public partial class ApkReader
    {
        /// <summary>
        /// Renders one Android XML drawable entry. The depth guard lives here (not in the
        /// source) because only a renderer recurses: an adaptive icon layer may reference
        /// another xml drawable, and a self/mutually-referencing drawable would otherwise
        /// recurse until StackOverflow - uncatchable, and it kills Explorer.
        /// </summary>
        private Bitmap renderXmlDrawable(string path, Size size) {
            if (++_xmlDepth > 8) {
                _xmlDepth--;
                throw new Exception("drawable xml reference nesting too deep at " + path);
            }
            try {
                XmlDocument doc = ExtractCompressedXml(path);
                ApkShellext2.DbgLog.W("GETIMG xml " + path + " kind=" + doc.FirstChild.Name);
                if (doc.FirstChild.Name == "adaptive-icon") {
                    return parseAdaptiveIcon(doc, size);
                } else if (doc.FirstChild.Name == "vector") { // this is a vectordrawable
                    return parseVectorDrawable(doc, size);
                } else if (doc.FirstChild.Name == "shape") {
                    return parseShape(doc, size);
                } else if (doc.FirstChild.Name == "layer-list") {
                    return parseLayerDrawable(doc, size);
                } else if (doc.FirstChild.Name == "bitmap") {
                    return parseBitmapDrawable(doc, size);
                } else {
                    throw new Exception("unsupported image file " + path + " with tag " + doc.FirstChild.Name);
                }
            } finally {
                _xmlDepth--;
            }
        }

        // recursion guard for xml drawable references (adaptive/layer -> getImage -> xml…)
        private int _xmlDepth = 0;

        private Bitmap parseLayerDrawable(XmlNode node, Size size) {
            try {
                XmlNodeList nl = node.SelectNodes("/layer-list/item");
                List<Bitmap> bitmapList = new List<Bitmap>(nl.Count);
                foreach (XmlElement e in nl) {
                    if (e.HasAttribute("drawable")) {
                        Bitmap b = getImage(e.GetAttribute("drawable"), size);
                        bitmapList.Add(b);
                    } else {
                        XmlElement shape = (XmlElement)e.SelectSingleNode("shape");
                        if (shape != null) {
                            bitmapList.Add(parseShape(shape, size));
                        } else {
                            throw new Exception("unrecorgnized element in layer-list.");
                        }
                    }
                }
                Bitmap bmp = new Bitmap(size.Width, size.Height);
                using (Graphics g = Graphics.FromImage(bmp)) {
                    foreach (Bitmap b in bitmapList) {
                        if (b == null) continue;
                        using (Bitmap scaled = Utility.ResizeBitmap(b, new Size(bmp.Width, bmp.Height)))
                            g.DrawImage(scaled, 0, 0);
                    }
                }
                foreach (Bitmap b in bitmapList) if (b != null) b.Dispose();
                return bmp;
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happens during parsing layer-list: " + node.InnerXml);
            }
        }

        /// <summary>
        /// &lt;bitmap android:src="..." [android:round="true"]&gt; — a BitmapDrawable declared in
        /// XML (Storage Isolation's launcher icon is &lt;bitmap&gt; pointing at a png). Resolve the
        /// referenced drawable exactly like a layer-list item; round="true" maps to a circular
        /// mask (round-icon variant). gravity/tileMode are display options irrelevant for
        /// icon-sized rendering.
        /// </summary>
        private Bitmap parseBitmapDrawable(XmlNode node, Size size) {
            XmlElement bmp = node as XmlElement;
            if (bmp == null) bmp = node.SelectSingleNode("/bitmap") as XmlElement;
            if (bmp == null || !bmp.HasAttribute("src"))
                throw new Exception("bitmap drawable without src: " + node.InnerXml);
            Bitmap b = getImage(bmp.GetAttribute("src"), size);
            if (b == null)
                throw new Exception("bitmap src not found: " + bmp.GetAttribute("src"));
            if (string.Equals(bmp.GetAttribute("round"), "true", StringComparison.OrdinalIgnoreCase)) {
                Bitmap round = new Bitmap(b.Width, b.Height);
                using (Graphics g = Graphics.FromImage(round)) {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath gp = new GraphicsPath()) {
                        gp.AddEllipse(0, 0, b.Width - 1, b.Height - 1);
                        using (Region r = new Region(gp)) g.SetClip(r, CombineMode.Replace);
                        g.DrawImage(b, 0, 0);
                    }
                }
                b.Dispose();
                return round;
            }
            return b;
        }

        private Bitmap parseVectorDrawable(XmlNode node, Size size) {
            // Preferred path: translate the VectorDrawable to SVG and let the vendored
            // Svg.NET renderer do the drawing (transforms, gradients, clips are mature
            // there). The GDI+ walker below draws anything the translator refuses.
            try {
                XmlElement vec = node as XmlElement;
                if (vec == null) vec = node.SelectSingleNode("/vector") as XmlElement;
                if (vec != null) {
                    SvgSafety.Ensure();
                    lock (SvgSafety.RenderLock) {
                    int ppiBefore = Svg.SvgDocument.PointsPerInch;
                    // Icon rasterization must be host-DPI independent: Svg.NET converts
                    // pt->px with PointsPerInch (=GetSystemDpi() cached static), which is
                    // 144 in a PM-aware explorer/dllhost at 150% scale but 96 elsewhere -
                    // pin it so the same APK yields the same pixels in every process.
                    Svg.SvgDocument.PointsPerInch = 96;
                    string svg = VectorDrawableToSvg.Translate(vec, new Func<string, XmlDocument>(ExtractCompressedXml));
                    ApkShellext2.DbgLog.W("VEC step=translate len=" + (svg == null ? -1 : svg.Length));
                    ApkShellext2.DbgLog.DumpText(svg, "vec_" + size.Width + "of" + size.Height + ".svg");
                    Svg.SvgDocument svgDoc = Svg.SvgDocument.FromSvg<Svg.SvgDocument>(svg);
                    ApkShellext2.DbgLog.W("VEC step=fromxml " + (svgDoc == null ? "NULL" : svgDoc.Width + "x" + svgDoc.Height + " kids=" + (svgDoc.Children == null ? -1 : svgDoc.Children.Count)));
                    if (svgDoc != null) {
                        ApkShellext2.DbgLog.W("VEC step=draw");
                        using (Bitmap rendered = svgDoc.Draw(size.Width, size.Height)) {
                            Svg.SvgDocument.PointsPerInch = ppiBefore;
                            if (ApkShellext2.DbgLog.Enabled) {
                                ApkShellext2.DbgLog.Dump(rendered, "layer_" + size.Width);
                                int cw = Math.Min(rendered.Width - 1, size.Width * 2 / 3), ch = Math.Min(rendered.Height - 1, size.Height * 2 / 3);
                                ApkShellext2.DbgLog.W("VECSIZE req=" + size.Width + " got=" + rendered.Width + "x" + rendered.Height
                                    + " ppi=" + ppiBefore + " c=" + ColorTranslator.ToHtml(rendered.GetPixel(size.Width / 2, size.Height / 2))
                                    + " p23=" + ColorTranslator.ToHtml(rendered.GetPixel(cw, ch)));
                            }
                            if (rendered != null) return new Bitmap(rendered);
                        }
                    }
                    Svg.SvgDocument.PointsPerInch = ppiBefore;
                    }
                }
            } catch (Exception exSvg) {
                Log("svg vector render fallback for " + size.Width + "px: " + exSvg.Message);
                ApkShellext2.DbgLog.W("VECTOR svg-fallback " + size.Width + "px: " + exSvg.Message.Split('\n')[0]);
            }
            try {
                return parseVectorDrawableLegacy(node, size);
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happens during parsing vectordrawable: " + node.InnerXml);
            }
        }

        private Bitmap parseVectorDrawableLegacy(XmlNode node, Size size) {
            try {
                XmlElement vector = (XmlElement)node.SelectSingleNode("/vector");
                float viewportWidth = 0, viewportHeight = 0;
                // hostile XML may carry "NaN"/garbage where a float is expected -
                // parse leniently and let ClampCanvas decide, never crash the icon thread
                viewportWidth = GetXmlFloat(vector, "viewportWidth", 0f);
                viewportHeight = GetXmlFloat(vector, "viewportHeight", 0f);
                if (viewportWidth == 0) viewportWidth = viewportHeight;
                if (viewportHeight == 0) viewportHeight = viewportWidth;
                // android:width/android:height and their units are advisory only here: the
                // canvas is sized from the clamped viewport below and resized to the
                // caller's icon size afterwards. Those attributes are not read at all,
                // because a hostile width value must not reach the parse.
                // viewport comes from attacker XML: a huge/NaN value would OOM explorer's
                // process via the intermediate canvas. Real adaptive vectors are ≤ 108dp.
                Bitmap b = new Bitmap(ClampCanvas(viewportWidth), ClampCanvas(viewportHeight));
                using (Graphics g = Graphics.FromImage(b)) {
                    DrawVectorGroup(g, vector, new System.Drawing.Drawing2D.Matrix());
                }
                Bitmap legacyResized = Utility.ResizeBitmap(b, size);
                b.Dispose(); // native-size canvas is dead once resized
                return legacyResized;
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happens during parsing vectordrawable: " + node.InnerXml);
            }
        }

        private static int ClampCanvas(float v) {
            if (float.IsNaN(v) || float.IsInfinity(v) || v <= 1f) return 1;
            // icons are rasterised at <=256px by every caller; 1024 keeps even
            // 8x supersampling honest while a hostile viewport can no longer
            // demand a 4096x4096 (64 MB) bitmap
            return (int)Math.Min(v, 1024f);
        }

        /// <summary>
        /// Fills paths of a &lt;vector&gt; or nested &lt;group&gt;, honouring the group
        /// transforms (scale/rotation about pivot, then translation) defined by Android
        /// VectorDrawable. Ignoring them misplaces artwork: the adaptive foreground of
        /// 'Light Start', for example, lands upper-left instead of centered.
        /// </summary>
        private void DrawVectorGroup(Graphics g, XmlElement parent, System.Drawing.Drawing2D.Matrix world) {
            foreach (XmlNode child in parent.ChildNodes) {
                XmlElement elem = child as XmlElement;
                if (elem == null) continue;
                if (elem.Name == "path") {
                    try {
                        string pathdata = elem.GetAttribute("pathData");
                        if (pathdata == "") continue;
                        GraphicsPath gpath = VectorDrawableRender.Convert2Path(pathdata);
                        gpath.Transform(world);
                        Brush fill = null;
                        if (elem.HasAttribute("fillColor")) {
                            string fillcolor = elem.GetAttribute("fillColor");
                            if (fillcolor.EndsWith(".xml")) {//gradient or indirect color resource
                                try {
                                    fill = parseGradient(fillcolor);
                                } catch (Exception exGrad) {
                                    fill = TryParseColorRef(fillcolor, 0);
                                    if (fill == null) throw exGrad;
                                }
                            } else {
                                fill = new SolidBrush(stringToColor(fillcolor));
                            }
                        } else {
                            fill = new SolidBrush(System.Drawing.Color.Black);
                        }
                        g.FillPath(fill, gpath);
                    } catch (Exception exPath) {
                        // one unparseable path (clipped/animated art) must not kill the icon
                        Log("vector path skipped: " + exPath.Message.Split('\n')[0]);
                    }
                } else if (elem.Name == "group") {
                    System.Drawing.Drawing2D.Matrix m = (System.Drawing.Drawing2D.Matrix)world.Clone();
                    float pivotX = GetXmlFloat(elem, "pivotX", 0f);
                    float pivotY = GetXmlFloat(elem, "pivotY", 0f);
                    float sx = GetXmlFloat(elem, "scaleX", 1f);
                    float sy = GetXmlFloat(elem, "scaleY", 1f);
                    float rot = GetXmlFloat(elem, "rotation", 0f);
                    // Android applies scale then rotation about the pivot, then translation;
                    // appending mirrors that order for point transformation.
                    if (sx != 1f || sy != 1f) m.Scale(sx, sy, System.Drawing.Drawing2D.MatrixOrder.Append);
                    if (pivotX != 0f || pivotY != 0f) m.Translate(-pivotX, -pivotY, System.Drawing.Drawing2D.MatrixOrder.Append);
                    if (rot != 0f) m.Rotate(rot, System.Drawing.Drawing2D.MatrixOrder.Append);
                    if (pivotX != 0f || pivotY != 0f) m.Translate(pivotX, pivotY, System.Drawing.Drawing2D.MatrixOrder.Append);
                    m.Translate(GetXmlFloat(elem, "translateX", 0f), GetXmlFloat(elem, "translateY", 0f), System.Drawing.Drawing2D.MatrixOrder.Append);
                    DrawVectorGroup(g, elem, m);
                    m.Dispose();
                }
            }
            world.Dispose();
        }

        private static float GetXmlFloat(XmlElement elem, string name, float def) {
            if (!elem.HasAttribute(name)) return def;
            float v;
            return float.TryParse(elem.GetAttribute(name), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out v) ? v : def;
        }
        
        private Bitmap parseAdaptiveIcon(XmlNode node, Size size) {
            /// Get adaptive - icon
            /// 
            /*
            <?xml version="1.0" encoding="utf-8"?>
            <adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
            <background android:drawable="@drawable/ic_launcher_background" />
            <foreground android:drawable="@drawable/ic_launcher_foreground" />
            </adaptive-icon>
            */
            try {
                Bitmap bmp = new Bitmap(size.Width, size.Height);
                bool anyFailed = false;
                // Android masks the CENTER 72dp of the 108dp layer canvas, so artwork is
                // designed 1.5x larger than the final silhouette. Rendering each layer
                // edge-to-edge at the icon size shrinks everything to 2/3 of its on-device
                // scale; request layers 1.5x oversized and let drawAdaptiveLayer center
                // them so the masked area fills the icon like on the phone.
                Size layerSize = new Size(size.Width + size.Width / 2, size.Height + size.Height / 2);
                // the layer canvases allocate 1.5x the icon surface: gate them too, not
                // just the target the chain already checked
                IconDecodeLimits.ValidateRenderTarget(layerSize, "adaptive icon layer");
                using (Graphics g = Graphics.FromImage(bmp)) {
                    XmlElement elem = (XmlElement)node.SelectSingleNode("/adaptive-icon/background");
                    if (elem != null && elem.HasAttribute("drawable")) {
                        anyFailed |= !drawAdaptiveLayer(g, elem.GetAttribute("drawable"), layerSize, size);
                    }
                    elem = (XmlElement)node.SelectSingleNode("/adaptive-icon/foreground");
                    if (elem != null && elem.HasAttribute("drawable")) {
                        anyFailed |= !drawAdaptiveLayer(g, elem.GetAttribute("drawable"), layerSize, size);
                    }
                }
                if (anyFailed) {
                    // a missing/broken layer shows as a solid blob or cut artwork; apps that
                    // abuse layouts as adaptive layers (e.g. widget XML) are unrenderable by
                    // design - propagate so the caller falls back to the legacy bitmap entry,
                    // which is exactly what Android devices use for such apps
                    throw new Exception("adaptive layer could not be rendered");
                }
                return AdaptiveIconMask.Apply(bmp);
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happening during parse AdaptiveIcon.");
            }
        }

        /// <summary>
        /// Draws one adaptive-icon layer: bitmap drawable, or solid color when the layer
        /// references a color resource. A failing layer is skipped instead of killing the
        /// whole icon (Android would still show the other layers). The layer bitmap holds
        /// the full 108dp canvas while target is the 72dp-visible frame: draw it centered
        /// and oversized by target/layer*1.5 so the masked area fills the icon (Android
        /// clips the layer instead of shrinking it; edge-to-edge drew it at 2/3 scale).
        /// </summary>
        private bool drawAdaptiveLayer(Graphics g, string drawableRef, Size layerSize, Size target) {
            try {
                Bitmap layer = getImage(drawableRef, layerSize);
                if (layer != null) {
                    string layerDim = layer.Width + "x" + layer.Height;
                    using (layer) {
                        float w = target.Width, h = target.Height;
                        float s = Math.Max(w * 1.5f / layer.Width, h * 1.5f / layer.Height);
                        float dw = layer.Width * s, dh = layer.Height * s;
                        var oldInterp = g.InterpolationMode;
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        // pixel srcRect so the layer bitmap's DPI metadata (Android PNGs carry
                        // density dpi, e.g. 72/300) can never alter the fitted geometry
                        g.DrawImage(layer,
                            new RectangleF((w - dw) / 2f, (h - dh) / 2f, dw, dh),
                            new RectangleF(0, 0, layer.Width, layer.Height),
                            GraphicsUnit.Pixel);
                        g.InterpolationMode = oldInterp;
                    }
                    ApkShellext2.DbgLog.W("ADPLAYER " + drawableRef + " ok layer=" + layerDim + " target=" + target.Width);
                    return true;
                }
            } catch (Exception ex) {
                Log("adaptive layer drawable failed: " + ex.Message.Split('\n')[0]);
                ApkShellext2.DbgLog.W("ADPLAYER drawable FAIL " + drawableRef + " : " + ex.Message.Split('\n')[0]);
            }
            try {
                Color c = stringToColor(drawableRef);
                g.FillRectangle(new SolidBrush(c), 0, 0, target.Width, target.Height);
                return true;
            } catch (Exception exColor) {
                Log("adaptive layer color failed: " + exColor.Message.Split('\n')[0]);
                ApkShellext2.DbgLog.W("ADPLAYER color FAIL " + drawableRef + " : " + exColor.Message.Split('\n')[0]);
            }
            return false;
        }

        private Brush parseGradient(XmlNode node) {
            // Android <gradient> drawables come in two flavours: the legacy
            // startColor/centerColor/endColor attributes and the item-list form
            // <item color offset/> which modern (Material You / adaptive icon) apps use.
            // 'type' is optional and defaults to linear; many files carry only 'angle'.
            try {
                XmlElement gradient = (XmlElement)node.FirstChild;
                gradientType type = gradientType.linear;
                if (gradient.HasAttribute("type") && gradient.GetAttribute("type") != "")
                    type = (gradientType)int.Parse(gradient.GetAttribute("type"));

                // collect color stops
                List<Color> colors = new List<Color>();
                List<float> offsets = new List<float>();
                XmlNodeList points = node.SelectNodes("/gradient/item");
                if (points != null) {
                    foreach (XmlElement p in points) {
                        if (!p.HasAttribute("color")) continue;
                        float off = 1f;
                        float.TryParse(p.GetAttribute("offset"), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out off);
                        colors.Add(stringToColor(p.GetAttribute("color")));
                        offsets.Add(Math.Max(0f, Math.Min(1f, off)));
                    }
                }
                if (colors.Count == 0) {
                    // legacy attribute form
                    Color startC = stringToColor(gradient.GetAttribute("startColor"));
                    Color endC = stringToColor(gradient.GetAttribute("endColor"));
                    colors.Add(startC); offsets.Add(0f);
                    if (gradient.HasAttribute("centerColor") && gradient.GetAttribute("centerColor") != "") {
                        colors.Add(stringToColor(gradient.GetAttribute("centerColor"))); offsets.Add(0.5f);
                    }
                    colors.Add(endC); offsets.Add(1f);
                }
                // stable order by offset; ColorBlend requires ascending positions
                for (int i = 1; i < offsets.Count; i++) {
                    for (int j = i; j > 0 && offsets[j] < offsets[j - 1]; j--) {
                        float tf = offsets[j]; offsets[j] = offsets[j - 1]; offsets[j - 1] = tf;
                        Color tc = colors[j]; colors[j] = colors[j - 1]; colors[j - 1] = tc;
                    }
                }
                if (colors.Count == 1) return new SolidBrush(colors[0]);

                // GDI+ ColorBlend rejects position sets not starting at 0 / ending at 1 /
                // strictly ascending (Steam's adaptive background gradient uses stops
                // 0.01..0.57 -> the whole path was silently skipped, icon stayed white).
                // Android holds the edge colors constant outside the stop range, which is
                // mirrored by duplicating the edge colors onto the bounds.
                if (offsets[0] > 0f) { colors.Insert(0, colors[0]); offsets.Insert(0, 0f); }
                if (offsets[offsets.Count - 1] < 1f) { colors.Add(colors[colors.Count - 1]); offsets.Add(1f); }
                for (int i = 1; i < offsets.Count; i++)
                    if (offsets[i] <= offsets[i - 1]) offsets[i] = Math.Min(1f, offsets[i - 1] + 1e-4f);

                if (type == gradientType.linear) {
                    float startX = 0f, startY = 0f, endX = 0f, endY = 0f;
                    bool haveLine =
                        float.TryParse(gradient.GetAttribute("startX"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out startX) &&
                        float.TryParse(gradient.GetAttribute("startY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out startY) &&
                        float.TryParse(gradient.GetAttribute("endX"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out endX) &&
                        float.TryParse(gradient.GetAttribute("endY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out endY);
                    if (!haveLine) {
                        // 'angle' only (degrees, 0 = left→right, counter-clockwise); without a
                        // shape bounds the best approximation is a horizontal gradient of unit length
                        float angle = 0f;
                        float.TryParse(gradient.GetAttribute("angle"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out angle);
                        double rad = angle * Math.PI / 180.0;
                        // Android's angle is clockwise from +x in screen coords (y down)
                        endX = (float)Math.Cos(rad); endY = (float)Math.Sin(rad);
                    }
                    if (startX == endX && startY == endY) return new SolidBrush(colors[colors.Count - 1]);
                    LinearGradientBrush lb = new LinearGradientBrush(new PointF(startX, startY), new PointF(endX, endY), colors[0], colors[colors.Count - 1]);
                    try { lb.WrapMode = System.Drawing.Drawing2D.WrapMode.Clamp; } catch { }
                    if (colors.Count > 2) {
                        System.Drawing.Drawing2D.ColorBlend blend = new System.Drawing.Drawing2D.ColorBlend();
                        blend.Colors = colors.ToArray();
                        blend.Positions = offsets.ToArray();
                        lb.InterpolationColors = blend;
                    }
                    return lb;
                } else if (type == gradientType.radial) {
                    float cx, cy, radius;
                    if (float.TryParse(gradient.GetAttribute("centerX"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cx) &&
                        float.TryParse(gradient.GetAttribute("centerY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cy) &&
                        float.TryParse(gradient.GetAttribute("gradientRadius"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out radius) &&
                        radius > 0f) {
                        // circle outline as the focus point set -> radial falloff with full
                        // multi-stop support through InterpolationColors
                        RectangleF circle = new RectangleF(cx - radius, cy - radius, radius * 2, radius * 2);
                        GraphicsPath ring = new GraphicsPath();
                        ring.AddEllipse(circle);
                        PathGradientBrush pg = new PathGradientBrush(ring);
                        ring.Dispose();
                        pg.CenterColor = colors[0];
                        pg.SurroundColors = new[] { colors[colors.Count - 1] };
                        if (colors.Count > 2) {
                            System.Drawing.Drawing2D.ColorBlend blend = new System.Drawing.Drawing2D.ColorBlend();
                            blend.Colors = colors.ToArray();
                            blend.Positions = offsets.ToArray();
                            pg.InterpolationColors = blend;
                        }
                        try { pg.WrapMode = System.Drawing.Drawing2D.WrapMode.Clamp; } catch { }
                        return pg;
                    }
                    return new SolidBrush(colors[colors.Count - 1]);
                } else { // sweep: GDI+ has no angular brush; nearest reasonable approximation
                    return new SolidBrush(colors[0]);
                }
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happened during parse Gradient " + node.InnerXml);
            }
        }

        /// <summary>
        /// Resolves a non-gradient xml color indirection used as a paint:
        /// &lt;selector&gt;&lt;item color&gt;, &lt;vector&gt; first path fillColor,
        /// &lt;shape&gt;&lt;solid color&gt; or &lt;color&gt;. Follows nested .xml
        /// references up to 3 levels; null when nothing resolvable.
        /// </summary>
        private Brush TryParseColorRef(string path, int depth) {
            if (depth > 3 || string.IsNullOrEmpty(path) || !path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) return null;
            XmlDocument doc;
            try { doc = ExtractCompressedXml(path); } catch { return null; }
            if (doc == null || doc.DocumentElement == null) return null;
            XmlElement root = doc.DocumentElement;
            string colorAttr = null;
            if (root.Name == "selector") {
                XmlElement item = root.SelectSingleNode("item") as XmlElement;
                colorAttr = item != null ? item.GetAttribute("color") : root.GetAttribute("color");
            } else if (root.Name == "vector") {
                foreach (XmlNode n in root.SelectNodes(".//path")) {
                    XmlElement p = n as XmlElement;
                    string c = p != null ? p.GetAttribute("fillColor") : null;
                    if (!string.IsNullOrEmpty(c)) { colorAttr = c; break; }
                }
            } else if (root.Name == "shape") {
                XmlElement solid = root.SelectSingleNode("solid") as XmlElement;
                if (solid != null) colorAttr = solid.GetAttribute("color");
            } else if (root.Name == "color") {
                colorAttr = root.HasAttribute("color") ? root.GetAttribute("color") : root.InnerText.Trim();
            }
            if (string.IsNullOrEmpty(colorAttr)) return null;
            if (colorAttr.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) return TryParseColorRef(colorAttr, depth + 1);
            try { return new SolidBrush(stringToColor(colorAttr)); } catch { return null; }
        }

        private Brush parseGradient(string xml) {
            try {
                XmlDocument doc = ExtractCompressedXml(xml);
                if (doc.FirstChild.Name == "gradient") {
                    return parseGradient(doc);
                } else {
                    throw new Exception("Doesn't find a gradient XML");
                }
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happens during parsing gradient xml " + xml);
            }
        }

        private Bitmap parseShape(XmlNode shapeNode, Size size) {
            try {
                Bitmap b;
                XmlElement eShape;
                if (shapeNode.NodeType == XmlNodeType.Document)
                    eShape = ((XmlDocument)shapeNode).DocumentElement;
                else
                    eShape = (XmlElement)shapeNode;
                shapeType type = (shapeType)int.Parse(eShape.GetAttribute("shape"));
                XmlElement eSize = (XmlElement)shapeNode.SelectSingleNode("size");
                if (eSize != null)
                    b = new Bitmap(ClampCanvas(int.Parse(eSize.GetAttribute("width"))), ClampCanvas(int.Parse(eSize.GetAttribute("height"))));
                else {
                    b = new Bitmap(size.Width, size.Height);
                }
                GraphicsPath p = new GraphicsPath();
                Brush brush;
                XmlElement ebrush = (XmlElement)eShape.SelectSingleNode("solid");
                if (ebrush != null) {
                    brush = new SolidBrush(stringToColor(ebrush.GetAttribute("color")));
                } else {
                    if ((ebrush = (XmlElement)eShape.SelectSingleNode("gradient")) != null) {
                        brush = parseGradient(ebrush);
                    } else
                        brush = new SolidBrush(Color.Black);
                }
                if (type == shapeType.rectangle) {
                    XmlElement corners = (XmlElement)eShape.SelectSingleNode("corners");
                    if (corners != null) {
                        // <corners> is ignored: the rectangle is drawn with square corners
                    }
                    p.AddRectangle(new RectangleF(0, 0, b.Width, b.Height));
                } else if (type == shapeType.oval) {
                    p.AddEllipse(0, 0, b.Width, b.Height);
                } else if (type == shapeType.line) {
                    // a <line> has no fill area, so no path is added and nothing is drawn

                } else if (type == shapeType.ring) {
                    // a <ring> has no fill area here, so no path is added and nothing is drawn
                } else {
                    throw new Exception("Unsupported shape type: " + (int)type);
                }
                using (Graphics g = Graphics.FromImage(b))
                using (brush)
                using (p) {
                    g.FillPath(brush, p);
                }
                Bitmap shapeResized = Utility.ResizeBitmap(b, size);
                b.Dispose(); // native-size shape canvas is dead once resized
                return shapeResized;
            } catch (Exception ex) {
                throw new Exception(ex.Message + "\nError happening during parsing shape:" + shapeNode.InnerXml);
            }
        }

        private Color stringToColor(string color) {
            color = color.Trim();
            Color fw;
            // adaptive layers may reference a framework color by id (fallback text
            // "(0x0106000b)" for @android:color/white); same table as the SVG path
            if (VectorDrawableToSvg.FrameworkColors.TryResolve(color, out fw)) return fw;
            if (color.StartsWith("#")) {
                return Color.FromArgb((int)uint.Parse(color.Substring(1), NumberStyles.HexNumber));
            } else {
                return Color.FromArgb((int)uint.Parse(color));
            }
        }
    }
}
