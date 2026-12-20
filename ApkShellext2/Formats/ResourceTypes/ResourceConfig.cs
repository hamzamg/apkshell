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
    public enum ResourceConfig : int
    {
        MCC = 0,
        MNC = 1,
        Locale = 2,
        TouchScreen = 3,
        Keyboard = 4,
        Density = 10
    }
}
