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
    /// <summary>Recognises Android XML drawables and defers to the reader's own renderer.</summary>
    public sealed class VectorDrawableIconSource : IIconSource
    {
        public bool TryGetIcon(IconRequest request, out Bitmap icon)
        {
            icon = null;
            if (request.Lookup != IconLookupKind.ArchivePath || string.IsNullOrEmpty(request.Path))
            {
                return false;
            }
            if (request.Renderer == null)
            {
                return false;
            }
            if (!string.Equals(Path.GetExtension(request.Path), ".xml", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            IArchive archive = request.Archive;
            if (archive == null || !archive.Contains(request.Path))
            {
                return false;
            }
            // the SVG rasteriser allocates the target surface: bound it before it does
            IconDecodeLimits.ValidateRenderTarget(request.Size, "drawable " + request.Path);
            icon = request.Renderer.RenderXmlDrawable(request, request.Path);
            return icon != null;
        }
    }
}
