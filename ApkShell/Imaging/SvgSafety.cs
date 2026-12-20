namespace ApkQuickReader
{
    // Svg.NET global state shared by every reader that renders package drawables.
    internal static class SvgSafety
    {
        // Serializes renders: PointsPerInch is a process-wide static that ApkReader pins to 96.
        internal static readonly object RenderLock = new object();

        static SvgSafety()
        {
            // Package drawables are hostile input: no DTDs, no external images or elements.
            Svg.SvgDocument.DisableDtdProcessing = true;
            Svg.SvgDocument.ResolveExternalImages = Svg.ExternalType.None;
            Svg.SvgDocument.ResolveExternalElements = Svg.ExternalType.None;
        }

        // Runs the static constructor; call before any Svg.NET parse.
        internal static void Ensure() { }
    }
}
