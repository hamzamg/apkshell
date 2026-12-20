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
    /// Ordered list of <see cref="IIconSource"/>s: the first source that produces a
    /// bitmap wins, the rest are not asked. This is the single funnel every reader's
    /// getIcon/getImage goes through, so the lookup order and the failure handling
    /// live in one place instead of once per reader.
    ///
    /// Failure policy: a source may throw (attacker-controlled bytes reach every
    /// decoder), the chain catches it, logs it and moves on. The chain itself never
    /// throws, so an unrenderable icon is a null - never a COM exception escaping into
    /// Explorer.
    /// </summary>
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

        /// <summary>
        /// Runs the chain. Returns true with the first bitmap produced; false when every
        /// source declined or failed. No source exception escapes this method.
        /// </summary>
        public bool TryGetIcon(IconRequest request, out Bitmap icon)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }
            // Let sources that resolve a reference (the manifest lookup) continue the
            // walk with the path they found: ForPath keeps this chain.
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

                // A source that said "not mine" must not leak the bitmap it allocated
                // on the way (a failed layer-list, a rejected decode...).
                if (candidate != null)
                {
                    candidate.Dispose();
                }
            }

            icon = null;
            return false;
        }

        /// <summary>
        /// Convenience for sources that resolved a concrete archive path and want the
        /// decode half of the same chain to run it (the manifest reference source).
        /// </summary>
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
