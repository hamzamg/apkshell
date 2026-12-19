using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using ApkShellext2;

// Prints every reader field and a hash of the 256 px icon, one block per file.
var output = new StringBuilder();
foreach (string path in args.Where(a => !a.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)))
{
    output.AppendLine("== " + Path.GetFileName(path));
    try
    {
        using IPackageReader reader = PackageReaderFactory.Create(path);
        output.AppendLine("type=" + reader.Type);
        output.AppendLine("name=" + reader.AppName);
        output.AppendLine("package=" + reader.PackageName);
        output.AppendLine("version=" + reader.Version + " rev=" + reader.Revision);
        output.AppendLine("publisher=" + reader.Publisher);
        output.AppendLine("sdk=" + reader.MinSdk + "/" + reader.TargetSdk + " debuggable=" + reader.Debuggable);
        output.AppendLine("iconPath=" + reader.IconEntryPath);
        output.AppendLine("verdict=" + reader.Verdict + " " + reader.VerdictEvidence);
        using Bitmap? icon = reader.getIcon(new Size(256, 256));
        output.AppendLine("icon=" + (icon == null ? "null" : icon.Width + "x" + icon.Height + " " + PixelHash(icon)));
    }
    catch (Exception ex)
    {
        output.AppendLine("error=" + ex.GetType().Name + ": " + ex.Message);
    }
}
output.AppendLine("== webp");
try
{
    byte[] webp = File.ReadAllBytes(args.First(a => a.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)));
    using Bitmap decoded = new WebPWrapper.WebP().Decode(webp);
    output.AppendLine("webp=" + decoded.Width + "x" + decoded.Height + " " + PixelHash(decoded));
}
catch (Exception ex) { output.AppendLine("error=" + ex.GetType().Name + ": " + ex.Message); }

output.AppendLine("== svg");
try
{
    const string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 108 108' width='108' height='108'>" +
        "<defs><linearGradient id='g' x1='0' y1='0' x2='108' y2='108' gradientUnits='userSpaceOnUse'>" +
        "<stop offset='0' stop-color='#3DDC84'/><stop offset='1' stop-color='#073042'/></linearGradient></defs>" +
        "<path fill='url(#g)' d='M0,0h108v108h-108z'/>" +
        "<g transform='translate(54,54) scale(0.6) rotate(15)'><path fill='#FFFFFF' fill-opacity='0.85' stroke='#000' stroke-width='2' " +
        "d='M-30,-20 C-30,-40 30,-40 30,-20 L30,20 A10,10 0 0 1 20,30 L-20,30 Q-30,30 -30,20 Z'/></g></svg>";
    Svg.SvgDocument.DisableDtdProcessing = true;
    Svg.SvgDocument doc = Svg.SvgDocument.FromSvg<Svg.SvgDocument>(svg);
    using Bitmap rendered = doc.Draw(256, 256);
    output.AppendLine("svg=" + rendered.Width + "x" + rendered.Height + " " + PixelHash(rendered));
}
catch (Exception ex) { output.AppendLine("error=" + ex.GetType().Name + ": " + ex.Message); }

Console.Write(output.ToString());
return 0;

static string PixelHash(Bitmap bitmap)
{
    using var copy = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppArgb);
    using (Graphics g = Graphics.FromImage(copy)) g.DrawImageUnscaled(bitmap, 0, 0);
    BitmapData data = copy.LockBits(new Rectangle(0, 0, copy.Width, copy.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
    try
    {
        byte[] bytes = new byte[data.Stride * data.Height];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
        return Convert.ToHexString(SHA256.HashData(bytes))[..16];
    }
    finally { copy.UnlockBits(data); }
}
