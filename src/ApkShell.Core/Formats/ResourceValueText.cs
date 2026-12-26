using System;
using System.Globalization;

namespace ApkQuickReader {
    /// <summary>Text of typed resource values, the same for binary XML and for bundles.</summary>
    internal static class ResourceValueText {
        private static readonly string[] Units = ["px", "dp", "sp", "pt", "in", "mm"];
        // Bits 4 and 5 say how many of the 24 value bits are the fraction.
        private static readonly int[] FractionBits = [0, 7, 15, 23];

        public static string Dimension(uint data) => Complex(data) + ((data & 0xF) < Units.Length ? Units[data & 0xF] : "");

        public static string Complex(uint data) =>
            (((int)data >> 8) / (double)(1 << FractionBits[(data >> 4) & 3])).ToString("0.####", CultureInfo.InvariantCulture);

        public static string Float(uint data) => BitConverter.UInt32BitsToSingle(data).ToString(CultureInfo.InvariantCulture);

        public static string Color(uint data) => "#" + data.ToString("X8", CultureInfo.InvariantCulture);
    }
}
