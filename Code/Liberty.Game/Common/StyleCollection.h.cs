
namespace Liberty.Game.Common;

public partial struct StyleCollection
{
    public partial class Style : RenderDisplayList
    {
        public Style()
        {
        }

        public new Style Clone()
        {
            StyleCollection.Style copy = new();
            copy.nodes = nodes.CloneDeep();
            return copy;
        }

        public void CopyFrom(Style other)
        {
            base.CopyFrom(other);
        }
    }

    internal static StdMap<ushort, StyleCollection.Style> mStyles = new(() => new StyleCollection.Style());
}
