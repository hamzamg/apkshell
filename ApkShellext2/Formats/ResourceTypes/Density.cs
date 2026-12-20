using ApkShellext2;
using System.IO.Compression;
using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using WebPWrapper;

namespace ApkQuickReader
{
    enum Density : uint
    {
        Density120 = 36,
        Density160 = 48,
        Density240 = 72,
        Density320 = 96,
        Density480 = 144,
        Density640 = 192
    }
}
