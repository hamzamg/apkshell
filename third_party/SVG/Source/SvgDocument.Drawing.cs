using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Xml;
using Svg.Exceptions;

namespace Svg
{
    public partial class SvgDocument : SvgFragment, ITypeDescriptorContext
    {
        /// <summary>
        /// Skip check whether the GDI+ can be loaded.
        /// </summary>
        /// <remarks>
        /// Set to true on systems that do not support GDI+ like UWP.
        /// </remarks>
        public static bool SkipGdiPlusCapabilityCheck { get; set; }

        /// <summary>
        /// Ensure that the running system is GDI capable, if not this will yield a
        /// SvgGdiPlusCannotBeLoadedException exception.
        /// </summary>
        public static void EnsureSystemIsGdiPlusCapable()
        {
            try
            {
                using (var matrix = new Matrix(0f, 0f, 0f, 0f, 0f, 0f)) { }
            }
            // GDI+ loading errors will result in TypeInitializationExceptions,
            // for readability we will catch and wrap the error
            catch (Exception e)
            {
                if (ExceptionCaughtIsGdiPlusRelated(e))
                {
                    // Throw only the customized exception if we are sure GDI+ is causing the problem
                    throw new SvgGdiPlusCannotBeLoadedException(e);
                }
                // If the Matrix creation is causing another type of exception we should just raise that one
                throw;
            }
        }

        /// <summary>
        /// Check if the current exception or one of its children is the targeted GDI+ exception.
        /// It can be hidden in one of the InnerExceptions, so we need to iterate over them.
        /// </summary>
        /// <param name="e">The exception to validate against the GDI+ check</param>
        private static bool ExceptionCaughtIsGdiPlusRelated(Exception e)
        {
            var currE = e;
            int cnt = 0; // Keep track of depth to prevent endless-loops
            while (currE != null && cnt < 10)
            {
                var typeException = currE as DllNotFoundException;
                if (typeException?.Message?.LastIndexOf("libgdiplus", StringComparison.OrdinalIgnoreCase) > -1)
                {
                    return true;
                }
                currE = currE.InnerException;
                cnt++;
            }
            return false;
        }

        private void Draw(ISvgRenderer renderer, ISvgBoundable boundable)
        {
            renderer.SetBoundable(boundable);
            Render(renderer);
        }

        /// <summary>
        /// Renders the <see cref="SvgDocument"/> in given size and returns the image as a <see cref="Bitmap"/>.
        /// If one of rasterWidth and rasterHeight is zero, the image is scaled preserving aspect ratio,
        /// otherwise the aspect ratio is ignored.
        /// </summary>
        /// <returns>A <see cref="Bitmap"/> containing the rendered document.</returns>
        public virtual Bitmap Draw(int rasterWidth, int rasterHeight)
        {
            var svgSize = GetDimensions();
            var imageSize = svgSize;
            this.RasterizeDimensions(ref imageSize, rasterWidth, rasterHeight);

            var bitmapSize = Size.Round(imageSize);
            if (bitmapSize.Width <= 0 || bitmapSize.Height <= 0)
                return null;

            Bitmap bitmap = null;
            try
            {
                try
                {
                    bitmap = new Bitmap(bitmapSize.Width, bitmapSize.Height);
                }
                catch (ArgumentException e)
                {
                    // When processing too many files at one the system can run out of memory
                    throw new SvgMemoryException("Cannot process SVG file, cannot allocate the required memory", e);
                }

                using (var renderer = SvgRenderer.FromImage(bitmap))
                {
                    renderer.ScaleTransform(imageSize.Width / svgSize.Width, imageSize.Height / svgSize.Height);
                    var boundable = new GenericBoundable(0, 0, svgSize.Width, svgSize.Height);
                    this.Draw(renderer, boundable);
                }
            }
            catch
            {
                bitmap?.Dispose();
                throw;
            }

            return bitmap;
        }
    }
}
