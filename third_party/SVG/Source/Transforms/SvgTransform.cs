using System;

namespace Svg.Transforms
{
    public abstract partial class SvgTransform
    {
        public abstract string WriteToString();

        public override string ToString()
        {
            return WriteToString();
        }
    }
}
