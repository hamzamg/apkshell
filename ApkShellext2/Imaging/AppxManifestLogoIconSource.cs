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
    /// ⑤ An Appx / Appxbundle logo: the manifest declares a base logo path and the
    /// package ships scale-qualified variants (logo.scale-100.png, ...). An exact match
    /// wins, otherwise the biggest declared scale does.
    /// </summary>
    public sealed class AppxManifestLogoIconSource : IIconSource
    {
        public bool TryGetIcon(IconRequest request, out Bitmap icon)
        {
            icon = null;
            if (request.Lookup != IconLookupKind.ManifestLogo || string.IsNullOrEmpty(request.LogoPath))
            {
                return false;
            }
            IArchive archive = request.Archive;
            if (archive == null)
            {
                return false;
            }

            string iconPath = request.LogoPath;
            // MRT variants (scale, targetsize, folder qualifiers) of every logo the manifest names
            IList<AppxLogoRef> logos = request.LogoCandidates ?? new[] { new AppxLogoRef(iconPath, 50) };
            IArchiveEntry logo = AppxLogoResolver.Pick(archive, logos);
            if (logo == null)
            {
                return false;
            }
            iconPath = logo.FullName;
            string extension = iconPath.Substring(iconPath.LastIndexOf('.') + 1);

            // buffer fully: a Bitmap over the live zip stream decodes lazily and turns
            // blank once the reader/stream is disposed (the shell draws later)
            byte[] imageBytes = archive.ReadEntryBounded(logo, SafeArchive.MAX_ICON, "logo " + iconPath);
            if (string.Equals(extension, "png", StringComparison.OrdinalIgnoreCase))
            {
                IconDecodeLimits.ValidatePng(imageBytes, "logo " + iconPath);
            }
            icon = new Bitmap(new MemoryStream(imageBytes, 0, imageBytes.Length, false, false));
            return icon != null;
        }
    }
}
