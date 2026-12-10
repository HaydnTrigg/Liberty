
namespace Liberty.Game.Common;

public partial class PositionNode : RDLNode
{
    public override void GetElementPos(int element, TextRenderContext context, ref int pos)
    {
        pos = 0;
    }

    public override void GetElementSize(ref int size)
    {
        size = 0;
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

    public float get_pos_h()
    {
        return h;
    }

    public float get_pos_v()
    {
        return v;
    }

    public void set_pos_h(float new_h)
    {
        h = new_h;
    }

    public void set_pos_v(float new_v)
    {
        v = new_v;
    }

    public override PositionNode? ToPositionNode()
    {
        return this;
    }

    private bool rel_h;
    private bool rel_v;
    private float v;
    private float h;
}
