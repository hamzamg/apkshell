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
        /// <summary>
        /// Get a Image object from manifest and resources
        /// </summary>
        /// <param name="tag"></param>
        /// <param name="attr"></param>
        /// <returns></returns>
        public Bitmap getImage(string tag, string attr, Size size)
        {
            Log(tag+ "..." + attr + "..." + size.ToString());
            if (protoManifest != null)
            {
                Bitmap protoIcon = ProtoIcon(size);
                if (protoIcon != null) return protoIcon;
            }
            // An aab icon is the fixed resource name "ic_launcher.png": the container has
            // no resource table, so the manifest reference rules have nothing to resolve
            // against. The lookup goes through the one source chain like every other reader.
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

        /// <summary>
        /// return the bitmap of a image file path located in apk zip
        /// accepting .png, adaptive-icon or vectordrawable
        /// </summary>
        /// <param name="path">png or xml file within apk zip</param>
        /// <returns>Bitmap or </returns>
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

        /// <summary>
        /// Decode half of the icon chain: package entries (png/jpeg/webp) and the XML
        /// drawables this reader can render. An aab carries no resources.arsc, so its
        /// renderer walks the drawable xml directly.
        /// </summary>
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
