using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.IO.Compression;
using ApkQuickReader;
using System.Globalization;
using System.Xml;
using System.Resources;
using System.Drawing;
using System.Drawing.Drawing2D;
using WebPWrapper;
using ApkShellext2.Aapt2;

namespace ApkShellext2
{
    public partial class AabReader
    {
        // get an icon with size
        public override Bitmap getIcon(Size size)
        {
            Bitmap icon = Utility.AppTypeIcon(AppPackageReader.AppType.AndroidApp);
            return icon;
        }
        /// <summary>Gets an icon bitmap referenced by a manifest tag attribute.</summary>
        public Bitmap getImage(string tag, string attr, Size size)
        {
            Log(tag+ "..." + attr + "..." + size.ToString());
            if (protoManifest != null)
            {
                Bitmap protoIcon = ProtoIcon(size);
                if (protoIcon != null) return protoIcon;
            }
            // An aab icon is the fixed name "ic_launcher.png": no resource table exists to resolve against.
            IconSourceChain chain = ImageDecodeChain();
            IconRequest request = new IconRequest(size, zip)
            {
                Reader = IconReaderKind.Aab,
                Lookup = IconLookupKind.ArchivePath,
                Path = "ic_launcher.png",
                Renderer = this,
                Log = Log
            };
            Bitmap icon;
            if (chain.TryGetIcon(request, out icon))
            {
                return icon;
            }
            Log("Image path : ic_launcher.png");
            Log("Error happens during extracting image");
            return null;
        }

        /// <summary>Returns the bitmap of a png, adaptive-icon or vector drawable inside the zip.</summary>
        public Bitmap getImage(string path, Size size)
        {
            IconSourceChain chain = ImageDecodeChain();
            IconRequest request = new IconRequest(size, zip)
            {
                Reader = IconReaderKind.Aab,
                Lookup = IconLookupKind.ArchivePath,
                Path = path,
                Renderer = this,
                Log = Log
            };
            Bitmap icon;
            return chain.TryGetIcon(request, out icon) ? icon : null;
        }

        private IconSourceChain imageDecodeChain;

        /// <summary>Decode half of the icon chain; no resources.arsc, so xml is walked.</summary>
        private IconSourceChain ImageDecodeChain()
        {
            if (imageDecodeChain == null)
            {
                imageDecodeChain = new IconSourceChain(Log)
                    .Add(new ArchiveImageIconSource())
                    .Add(new VectorDrawableIconSource());
            }
            return imageDecodeChain;
        }
    }
}
