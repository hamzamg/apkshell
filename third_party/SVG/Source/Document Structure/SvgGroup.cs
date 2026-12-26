namespace Svg
{
    /// <summary>
    /// An element used to group SVG shapes.
    /// </summary>
    [SvgElement("g")]
    public partial class SvgGroup : SvgPathBasedElement
    {
        protected override bool Renderable { get { return false; } }

    }
}
