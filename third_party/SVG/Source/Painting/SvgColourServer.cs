using System;
using System.Drawing;

namespace Svg
{
    public partial class SvgColourServer : SvgPaintServer
    {
        public SvgColourServer()
            : this(System.Drawing.Color.Black)
        {
        }

        public SvgColourServer(Color colour)
        {
            this._colour = colour;
        }

        private Color _colour;

        public Color Colour
        {
            get { return this._colour; }
            set { this._colour = value; }
        }

        public override string ToString()
        {
            if (this == None)
                return "none";
            else if (this == NotSet)
                return string.Empty;
            else if (this == Inherit)
                return "inherit";

            Color c = this.Colour;
            // Return the name if it exists
            if (c.IsKnownColor)
                return c.Name;
            // Return the hex value
            return String.Format("#{0}{1}{2}{3}",
                c.R.ToString("x2"),
                c.G.ToString("x2"),
                c.B.ToString("x2"),
                c.A == byte.MaxValue ? String.Empty : c.A.ToString("x2")
            );

        }

        public override bool Equals(object obj)
        {
            var objColor = obj as SvgColourServer;
            if (objColor == null)
                return false;

            if ((this == None && obj != None) || (this != None && obj == None) ||
                (this == NotSet && obj != NotSet) || (this != NotSet && obj == NotSet) ||
                (this == Inherit && obj != Inherit) || (this != Inherit && obj == Inherit))
                return false;

            return this.GetHashCode() == objColor.GetHashCode();
        }

        public override int GetHashCode()
        {
            return _colour.GetHashCode();
        }
    }
}
