using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using ApkQuickReader;
using PNGDecrush;

namespace ApkShell
{
    /// <summary>Ordered icon sources, first bitmap wins; never throws, failures are logged.</summary>
    public sealed class IconSourceChain
    {
        private readonly List<IIconSource> sources = new List<IIconSource>();
        private readonly Action<string> log;

        public IconSourceChain()
        {
        }

        public IconSourceChain(Action<string> log)
        {
            this.log = log;
        }

        /// <summary>Decodes an image or an XML drawable that is already an archive path.</summary>
        internal static IconSourceChain ForImages(Action<string> log) =>
            new IconSourceChain(log).Add(new ArchiveImageIconSource()).Add(new VectorDrawableIconSource());

        /// <summary>Sources currently registered, in the order they are tried.</summary>
        public int Count
        {
            get { return sources.Count; }
        }

        /// <summary>Appends one source; later sources only run when earlier ones fail.</summary>
        public IconSourceChain Add(IIconSource source)
        {
            if (source == null)
            {
                throw new ArgumentNullException("source");
            }
            sources.Add(source);
            return this;
        }

        /// <summary>Runs the chain; false when every source declined. No exception escapes.</summary>
        public bool TryGetIcon(IconRequest request, out Bitmap icon)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }
            // Lets reference-resolving sources continue the walk with the path they found.
            request.Chain = this;

            foreach (IIconSource source in sources)
            {
                Bitmap candidate = null;
                try
                {
                    if (source.TryGetIcon(request, out candidate) && candidate != null)
                    {
                        icon = candidate;
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    ReportFailure(request, source, ex);
                }

                // A declining source must not leak the bitmap it allocated on the way.
                if (candidate != null)
                {
                    candidate.Dispose();
                }
            }

            icon = null;
            return false;
        }

        /// <summary>Runs the decode half of this chain on an already resolved archive path.</summary>
        public bool TryDecode(IconRequest request, string path, out Bitmap icon)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }
            return TryGetIcon(request.ForPath(path), out icon);
        }

        private void ReportFailure(IconRequest request, IIconSource source, Exception ex)
        {
            string message = "icon source " + source.GetType().Name + " failed: " +
                (ex.Message == null ? ex.GetType().Name : ex.Message.Split('\n')[0]);
            // Debug channel first: this is the one that survives in ship builds.
            DbgLog.W(message);
            Action<string> sink = request.Log;
            if (sink != null)
            {
                try
                {
                    sink(message);
                }
                catch
                {
                    // logging must never break the chain
                }
            }
            Action<string> fallback = log;
            if (fallback != null && !ReferenceEquals(sink, fallback))
            {
                try
                {
                    fallback(message);
                }
                catch
                {
                    // logging must never break the chain
                }
            }
        }
    }
}
