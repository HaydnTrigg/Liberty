
namespace Liberty.Game.Common;

public partial struct StyleCollection
{
    public partial class Style : RenderDisplayList
    {
        public Style()
        {
        }
    }

    internal static StdMap<ushort, StyleCollection.Style> mStyles = new(() => new StyleCollection.Style());
}
