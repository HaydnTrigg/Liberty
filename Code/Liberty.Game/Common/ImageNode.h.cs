
namespace Liberty.Game.Common;

public partial class ImageNode : RDLNode
{
    public override void GetElementPos(int element, TextRenderContext context, ref int pos)
    {
        pos = 0;
    }

    public override bool SplitAtSize(TextRenderContext context, int size, uint flags, ref RDLNode? first, ref RDLNode? second)
    {
        second = null;
        first = null;
        return false;
    }

    public override void Update(float delta)
    {
    }

    public override ImageNode? ToImageNode()
    {
        return this;
    }

    private TextRenderContext.Image? image;
}
