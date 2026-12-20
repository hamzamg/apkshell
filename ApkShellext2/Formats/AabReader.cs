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
    /// <summary>
    /// A Android App Bundler Reader
    /// Not implemented yet
    /// </summary>
    public partial class AabReader : AppPackageReader, IVectorIconRenderer
    {
        private IArchive zip;
        private byte[] manifest;
        private ManifestFacts facts;
        // bundletool writes the manifest and resources as aapt2 protobuf, not binary xml
        private const string ResourcesPb = @"base/resources.pb";
        private const string ModulePrefix = @"base/";
        private Aapt2ResourceTable table;
        private XmlDocument protoManifest;
        private uint iconId;
        private uint roundIconId;

        private const string AndroidManifestXML = @"base/manifest/androidmanifest.xml";
        private const string TagApplication = @"manifest/application";
        private const string TagManifest = @"manifest";
        private const string AttrLabel = @"label";
        private const string AttrVersionName = @"versionName";
        private const string AttrVersionCode = @"versionCode";
        private const string AttrIcon = @"icon";
        private const string AttrPackage = @"package";

        private const string ConstTrue = "true";
        private const string ConstFalse = "false";

        public AabReader(string path) 
        {
            Log("create AabReader new");
            FileName = path;
            // FileShare.Delete so Explorer can delete/rename the package while handlers are alive (kkguo/apkshellext#103)
            openStream(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete));
        }

        private void openStream(Stream stream)
        {
            zip = SafeArchive.Open(stream);
            IArchiveEntry en = zip.GetEntry(AndroidManifestXML);
            Log("find manifest: " + (en == null).ToString());
            // bounded read: attacker-declared entry sizes must never drive
            // (int) casts or buffer allocation in explorer's process
            manifest = zip.ReadEntryBounded(en, SafeArchive.MAX_MANIFEST, "AndroidManifest.xml");
            if (Aapt2Xml.LooksLikeProto(manifest))
            {
                LoadProto();
            }
        }

        // A missing or broken resources.pb leaves references as bare ids, like the binary path.
        private void LoadProto()
        {
            IArchiveEntry res = zip.GetEntry(ResourcesPb);
            if (res != null)
            {
                try
                {
                    table = Aapt2ResourceTable.Parse(zip.ReadEntryBounded(res, SafeArchive.MAX_MANIFEST, "resources.pb"));
                    table.FilePrefix = ModulePrefix;
                }
                catch (Exception ex)
                {
                    Log("resources.pb unreadable: " + ex.Message);
                    table = null;
                }
            }
            protoManifest = Aapt2Xml.ToDocument(manifest, ResolveReference, (element, name, id) =>
            {
                if (element.LocalName != "application") return;
                if (name == AttrIcon) iconId = id;
                else if (name == "roundIcon") roundIconId = id;
            });
        }

        private string ResolveReference(uint id)
        {
            if (table == null) return null;
            return table.Resolve(id, Utility.requestedNameCulture() ?? CultureInfo.CurrentUICulture);
        }

        private ManifestFacts ProtoFacts()
        {
            ManifestFacts f = new ManifestFacts();
            XmlElement sdk = protoManifest.SelectSingleNode("/manifest/uses-sdk") as XmlElement;
            if (sdk != null)
            {
                f.MinSdk = sdk.GetAttribute("minSdkVersion");
                f.TargetSdk = sdk.GetAttribute("targetSdkVersion");
            }
            XmlElement app = protoManifest.SelectSingleNode("/" + TagApplication) as XmlElement;
            if (app != null && app.HasAttribute("debuggable"))
            {
                f.Debuggable = string.Equals(app.GetAttribute("debuggable"), ConstTrue, StringComparison.OrdinalIgnoreCase);
            }
            return f;
        }

        // Tries every density of the icon, adaptive first, then the round icon.
        private Bitmap ProtoIcon(Size size)
        {
            if (table == null) return null;
            foreach (uint id in new[] { iconId, roundIconId })
            {
                if (id == 0) continue;
                foreach (string path in table.FileCandidates(id))
                {
                    Bitmap icon = getImage(path, size);
                    if (icon != null) return icon;
                }
            }
            return null;
        }

        public override AppPackageReader.AppType Type
        {
            get
            {
                return AppType.AndroidAab;
            }
        }

        public override string AppName
        {
            get
            {
                return getAttribute(TagApplication, AttrLabel);
            }
        }
        public override string Version
        {
            get
            {
                return getAttribute(TagManifest, AttrVersionName);
            }
        }
        public override string Revision
        {
            get
            {
                return getAttribute(TagManifest, AttrVersionCode);
            }
        }

        public override Bitmap Icon => getImage(TagApplication, AttrIcon, new Size(64, 64));

        public override string PackageName => getAttribute(TagManifest, AttrPackage);

        public override string MinSdk => Facts().MinSdk;
        public override string TargetSdk => Facts().TargetSdk;
        public override bool? Debuggable => Facts().Debuggable;

        // a bundle carries no APK Signing Block: the zip signature lives in a v2/v3
        // apk built by bundletool, never in the .aab itself
        public override string Packer => "";

        /// <summary>
        /// The sdk levels and the debuggable flag, walked once from the base module
        /// manifest this reader already decoded. A manifest that does not walk leaves the
        /// facts empty instead of failing the identity attributes, which have their own paths.
        /// </summary>
        private ManifestFacts Facts()
        {
            if (facts == null)
            {
                try
                {
                    facts = protoManifest != null ? ProtoFacts() : NewAxmlParser().ReadManifestFacts(manifest);
                }
                catch (Exception ex)
                {
                    Log("manifest facts unreadable: " + ex.Message);
                    facts = new ManifestFacts();
                }
            }
            return facts;
        }

        #region IDispose
        private bool disposed = false;
        protected override void Dispose(bool disposing)
        {
            if (disposed) return;
            if (disposing)
            {
                manifest = null;
                facts = null;
                table = null;
                protoManifest = null;
                if (zip != null)
                    zip.Dispose();
            }
            disposed = true;
            base.Dispose(disposing);
        }

        public void Close()
        {
            Dispose(true);
        }

        ~AabReader()
        {
            Dispose(true);
        }
        #endregion
    }
}
