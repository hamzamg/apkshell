using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using ApkQuickReader;
using PNGDecrush;
using WebPWrapper;

namespace ApkShellext2
{
    /// <summary>
    /// ① The AndroidManifest icon attribute: the shared AxmlParser/ArscParser rules
    /// resolve tag.attribute to an archive path, then the same chain decodes that path.
    ///
    /// The resolved path is exposed even when decoding fails: ApkReader needs it to keep
    /// its legacy xml-density fallback and its "cannot find image" contract.
    /// </summary>
    public sealed class ManifestIconReferenceSource : IIconSource
    {
        /// <summary>The path the parser resolved, or "" when the manifest carries none.</summary>
        public string ResolvedPath { get; private set; }

        /// <summary>The resource id the typed search saw (0 when the value was a string).</summary>
        public uint ReferenceId { get; private set; }

        /// <summary>The DATA_TYPE the typed search saw, as an int (0 when absent).</summary>
        public int DataType { get; private set; }

        /// <summary>True once the source was asked (the path is valid from then on).</summary>
        public bool Attempted { get; private set; }

        public bool TryGetIcon(IconRequest request, out Bitmap icon)
        {
            icon = null;
            if (request.Lookup != IconLookupKind.ReferenceAttribute)
            {
                return false;
            }

            Attempted = true;
            IManifestIconLookup lookup = request.ManifestLookup;
            if (lookup == null)
            {
                ResolvedPath = "";
                return false;
            }

            uint referenceId;
            int dataType;
            string path = lookup.ResolveIconPath(request.Tag, request.Attr, out referenceId, out dataType);
            ResolvedPath = path ?? "";
            ReferenceId = referenceId;
            DataType = dataType;
            DbgLog.W("GETIMG tag " + request.Tag + "." + request.Attr + " size=" + request.Size.Width +
                " type=" + dataType + " id=0x" + referenceId.ToString("X8") + " -> " + ResolvedPath);

            if (ResolvedPath == "" || request.Chain == null)
            {
                return false;
            }
            return request.Chain.TryDecode(request, ResolvedPath, out icon);
        }
    }
}
