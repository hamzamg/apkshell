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
    /// ④ An iOS icon: an Info.plist key chain (or a bare icon name) resolves to a file
    /// in the .app root. The bytes are PNG-crushed Apple variants, so the decrushing
    /// decoder runs first and the plain PNG decoder is the fallback - each decoded once.
    /// </summary>
    public sealed class IpaPlistIconSource : IIconSource
    {
        public bool TryGetIcon(IconRequest request, out Bitmap icon)
        {
            icon = null;
            if (request.Reader != IconReaderKind.Ipa)
            {
                return false;
            }

            string name;
            if (request.Lookup == IconLookupKind.PListKeys)
            {
                IPlistIconLookup lookup = request.PlistLookup;
                if (lookup == null || request.Keys == null)
                {
                    return false;
                }
                name = lookup.FindIconName(request.Keys);
            }
            else if (request.Lookup == IconLookupKind.ArchivePath)
            {
                name = request.Path;
            }
            else
            {
                return false;
            }

            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            IArchive archive = request.Archive;
            if (archive == null)
            {
                return false;
            }

            string root = request.RootPrefix ?? "";
            string fullname = name;
            IArchiveEntry image;
            if (!name.EndsWith(".png"))
            {
                fullname = name + "@3x" + ".png";
                image = archive.GetEntry(root + fullname);
                if (image == null)
                {
                    fullname = name + "@2x" + ".png";
                    image = archive.GetEntry(root + fullname);
                }
                if (image == null)
                {
                    fullname = name + ".png";
                    image = archive.GetEntry(root + fullname);
                }
            }
            else
            {
                image = archive.GetEntry(root + name);
            }

            if (image == null)
            {
                return false;
            }
            byte[] imageBytes = archive.ReadEntryBounded(image, SafeArchive.MAX_ICON, "icon " + name);
            IconDecodeLimits.ValidatePng(imageBytes, "icon " + name);
            try
            {
                MemoryStream imageOut = new MemoryStream();
                PNGDecrusher.Decrush(new MemoryStream(imageBytes), imageOut);
                icon = new Bitmap(imageOut);
                return icon != null;
            }
            catch (InvalidDataException)
            {
                // image is not crushed
                icon = new Bitmap(new MemoryStream(imageBytes));
                return icon != null;
            }
        }
    }
}
