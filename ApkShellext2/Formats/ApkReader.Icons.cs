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
        // get an icon with size
        public override Bitmap getIcon(Size size) {
            return getImage(TagApplication, AttrIcon, size);
        }

        private bool iconEntryPathRead;
        private string iconEntryPath = "";
        // the manifest named the icon by resource id rather than by file path: the
        // verdict needs that distinction to tell "no table" apart from "no icon path"
        private bool iconIsReference;

        /// <summary>
        /// The path the manifest icon attribute resolves to through the same
        /// AxmlParser/ArscParser rules the icon chain uses. Resolved once and kept: a
        /// bundle reader needs the path to look for the file in the configuration
        /// splits, and parsing the manifest again for every candidate would be waste.
        /// A missing, unreadable or unresolvable reference answers with the empty
        /// string instead of throwing - this is a lookup hint, not a decoding step.
        /// </summary>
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
        /// <summary>
        /// Get a Image object from manifest and resources
        /// </summary>
        /// <param name="tag"></param>
        /// <param name="attr"></param>
        /// <returns></returns>
        public Bitmap getImage(string tag, string attr, Size size) {
            if (getFlag("Density") == null) {
                setFlag("Density", 1);
            }
            // QuickSearchManifestXml already resolves a TYPE_REFERENCE by its exact id
            // (that is what convertData does), so the value the manifest source gets here
            // is the exact-id answer when there is one. The source takes the raw typed
            // value from the same walk and lets the shared parser handle the name fallback
            // when the id resolves to nothing, the "android:" refusal, the "res/" path
            // shortcut and the smallest-id choice for duplicated names. A value it cannot
            // improve comes back unchanged, so the failure path below is untouched.
            //
            // Every icon lookup runs through one source chain (manifest reference, package
            // entry, xml drawable). Sources never throw, so a decode failure is a null
            // unless the manifest itself names no icon at all.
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
            ApkShellext2.DbgLog.W("GETIMG tag " + attr + " FAIL");
            // adaptive/anydpi drawables may use constructs we cannot render (widget
            // layouts as drawable, unsupported gradients...). Android itself falls back
            // to the legacy bitmap density for such apps - do the same instead of
            // giving up with a null icon: re-resolve the attribute ignoring xml entries.
            if (path.EndsWith(".xml")) {
                try {
                    _ignoreXmlDensity = true;
                    string legacy = QuickSearchManifestXml(tag, attr);
                    if (legacy != "" && legacy != path) {
                        Bitmap fallbackImg = getImage(legacy, size);
                        if (fallbackImg != null) {
                            Log("xml drawable failed, fell back to " + legacy);
                            return fallbackImg;
                        }
                    }
                } catch (Exception ex2) {
                    Log("legacy icon fallback failed, " + ex2.Message.Split('\n')[0]);
                    ApkShellext2.DbgLog.W("GETIMG legacy fallback FAIL " + ex2.Message.Split('\n')[0]);
                } finally {
                    _ignoreXmlDensity = false;
                }
            }
            return null;
        }

        /// <summary>
        /// The manifest half of the icon chain: the shared AxmlParser rules that turn the
        /// icon attribute into an archive path (see <see cref="IManifestIconLookup"/>).
        /// </summary>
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

        /// <summary>
        /// return the bitmap of a image file path located in apk zip
        /// accepting .png, adaptive-icon or vectordrawable
        /// </summary>
        /// <param name="path">png or xml file within apk zip</param>
        /// <returns>Bitmap or </returns>
        public Bitmap getImage(string path, Size size) {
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

        /// <summary>
        /// Decode half of the icon chain: package entries (png/jpeg/gif/webp) and Android
        /// XML drawables. Nested drawable references (adaptive layer, layer-list item,
        /// bitmap src) call getImage(path, size) again and re-enter this same chain.
        /// </summary>
        private IconSourceChain ImageDecodeChain() {
            if (imageDecodeChain == null) {
                imageDecodeChain = new IconSourceChain(Log)
                    .Add(new ArchiveImageIconSource())
                    .Add(new VectorDrawableIconSource());
            }
            return imageDecodeChain;
        }

        Bitmap IVectorIconRenderer.RenderXmlDrawable(IconRequest request, string path) {
            return renderXmlDrawable(path, request.Size);
        }
    }
}
