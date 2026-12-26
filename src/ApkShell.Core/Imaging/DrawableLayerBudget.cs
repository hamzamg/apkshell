using System.Diagnostics;
using System.IO;

namespace ApkShell
{
    /// <summary>Limits the layers and the time that one icon may use while it is drawn.</summary>
    internal sealed class DrawableLayerBudget
    {
        internal const int MaxLayers = 64;
        internal const int MaxMilliseconds = 5000;

        private Stopwatch clock = Stopwatch.StartNew();
        private int used;

        public void Reset()
        {
            used = 0;
            clock = Stopwatch.StartNew();
        }

        /// <summary>Milliseconds that are left for this icon.</summary>
        public long Left => MaxMilliseconds - clock.ElapsedMilliseconds;

        public void Take(string layer)
        {
            if (++used > MaxLayers || clock.ElapsedMilliseconds > MaxMilliseconds)
                throw new InvalidDataException("the icon has too many layers, stopped at " + layer);
        }
    }
}
