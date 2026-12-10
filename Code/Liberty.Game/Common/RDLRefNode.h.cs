
namespace Liberty.Game.Common;

public partial class RDLRefNode : RDLNode
{
    public RDLRefNode(RenderDisplayList display_list)
    {
        list = display_list;
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
    }

    public override bool SplitAtSize(TextRenderContext context, int size, uint flags, ref RDLNode? first, ref RDLNode? second)
    {
        second = null;
        first = null;
        return false;
    }

    public RenderDisplayList get_list()
    {
        return list;
    }

    public override RDLRefNode? ToRDLRefNode()
    {
        return this;
    }

    private RenderDisplayList list;
}
