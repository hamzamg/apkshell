using ApkShell;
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

namespace ApkQuickReader
{
    public partial class ApkReader
    {
        private XmlDrawableRenderer _drawables;
        private XmlDrawableRenderer Drawables => _drawables ??= new XmlDrawableRenderer(ExtractCompressedXml, getImage, Log, null);

        // get an icon with size
        public override Bitmap getIcon(Size size) {
            return getImage(TagApplication, AttrIcon, size);
        }

        private bool iconEntryPathRead;
        private string iconEntryPath = "";
        // Icon named by resource id, not path: tells "no table" apart from "no icon path".
        private bool iconIsReference;

        /// <summary>Resolved manifest icon path, cached; empty string when it cannot resolve.</summary>
        public override string IconEntryPath {
            get {
                if (iconEntryPathRead) return iconEntryPath;
                iconEntryPathRead = true;
                try {
                    uint referenceId;
                    int dataType;
                    string path = ((IManifestIconLookup)this)
                        .ResolveIconPath(TagApplication, AttrIcon, out referenceId, out dataType);
                    iconIsReference = dataType == (int)DATA_TYPE.TYPE_REFERENCE;
                    iconEntryPath = path ?? "";
                } catch (Exception ex) {
                    iconEntryPathRead = true;
                    iconEntryPath = "";
                    Log("manifest icon path unreadable: " + ex.Message);
                }
                return iconEntryPath;
            }
        }
        /// <summary>Gets the manifest icon image through the shared icon source chain.</summary>
        public Bitmap getImage(string tag, string attr, Size size) {
            Drawables.Begin();
            if (getFlag("Density") == null) {
                setFlag("Density", 1);
            }
            // One source chain (reference, entry, xml drawable); sources never throw, failures are null.
            ManifestIconReferenceSource reference = new ManifestIconReferenceSource();
            IconSourceChain chain = new IconSourceChain(Log)
                .Add(reference)
                .Add(new ArchiveImageIconSource())
                .Add(new VectorDrawableIconSource());
            IconRequest request = new IconRequest(size, zip) {
                Reader = IconReaderKind.Apk,
                Lookup = IconLookupKind.ReferenceAttribute,
                Tag = tag,
                Attr = attr,
                ManifestLookup = this,
                Renderer = this,
                Log = Log
            };
            Bitmap extracted;
            if (chain.TryGetIcon(request, out extracted)) {
                return extracted;
            }

            if (reference.Attempted && reference.ResolvedPath == "") {
                Log("Cannot find image for <" + tag + ">.<" + attr + ">");
                throw new Exception("Cannot find image for <" + tag + ">.<" + attr + ">");
            }

            string path = reference.ResolvedPath;
            Log("Image path : " + path);
            Log("Error happens during extracting image");
            ApkShell.DbgLog.W("GETIMG tag " + attr + " FAIL");
            // Unrenderable adaptive xml: fall back to the legacy bitmap like Android does.
            if (path.EndsWith(".xml")) {
                try {
                    _ignoreXmlDensity = true;
                    string legacy = QuickSearchManifestXml(tag, attr);
                    if (legacy != "" && legacy != path) {
                        Drawables.Begin();
                        Bitmap fallbackImg = getImage(legacy, size);
                        if (fallbackImg != null) {
                            Log("xml drawable failed, fell back to " + legacy);
                            return fallbackImg;
                        }
                    }
                } catch (Exception ex2) {
                    Log("legacy icon fallback failed, " + ex2.Message.Split('\n')[0]);
                    ApkShell.DbgLog.W("GETIMG legacy fallback FAIL " + ex2.Message.Split('\n')[0]);
                } finally {
                    _ignoreXmlDensity = false;
                }
            }
            return null;
        }

        /// <summary>Manifest half of the icon chain: icon attribute to archive path.</summary>
        string IManifestIconLookup.ResolveIconPath(string tag, string attr, out uint referenceId, out int dataType) {
            AxmlParser iconParser = NewAxmlParser();
            DATA_TYPE iconType;
            uint iconData;
            string path = iconParser.QuickSearchCompressedXmlTyped(manifest, tag, attr, false, out iconType, out iconData);
            referenceId = (iconType == DATA_TYPE.TYPE_REFERENCE) ? iconData : 0;
            dataType = (int)iconType;
            return iconParser.ResolveIconValue(path, referenceId);
        }

        string IManifestIconLookup.ResolveLegacyIconPath(string tag, string attr) {
            return QuickSearchManifestXml(tag, attr);
        }

        private bool _ignoreXmlDensity = false;
        private IconSourceChain imageDecodeChain;

        /// <summary>Bitmap of a png, adaptive-icon or vector drawable path inside the apk.</summary>
        public Bitmap getImage(string path, Size size) {
            Drawables.Take(path);
            IconSourceChain chain = ImageDecodeChain();
            IconRequest request = new IconRequest(size, zip) {
                Reader = IconReaderKind.Apk,
                Lookup = IconLookupKind.ArchivePath,
                Path = path,
                Renderer = this,
                Log = Log
            };
            Bitmap icon;
            return chain.TryGetIcon(request, out icon) ? icon : null;
        }

        /// <summary>Decode half of the icon chain; nested drawable refs re-enter it.</summary>
        private IconSourceChain ImageDecodeChain() {
            if (imageDecodeChain == null) {
                imageDecodeChain = new IconSourceChain(Log)
                    .Add(new ArchiveImageIconSource())
                    .Add(new VectorDrawableIconSource());
            }
            return imageDecodeChain;
        }

        Bitmap IVectorIconRenderer.RenderXmlDrawable(IconRequest request, string path) {
            return Drawables.Render(path, request.Size);
        }
    }
}
