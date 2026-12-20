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
    enum gradientType : int
    {
        linear = 0,
        radial = 1,
        sweep = 2,
        unsupported
    }

    enum shapeType : int
    {
        rectangle = 0,
        oval = 1,
        line = 2,
        ring = 3,
        unsupported         
    }
}
