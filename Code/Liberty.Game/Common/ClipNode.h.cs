
namespace Liberty.Game.Common;

public partial class ClipNode : RDLNode
{
    public override void GetElementPos(int element, TextRenderContext context, ref int pos)
    {
        pos = 0;
    }

    public override void GetElementSize(ref int size)
    {
        size = 0;
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        size.width = 0;
        size.height = 0;
        size.ascent = 0;
        size.descent = 0;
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

    public global::Liberty.Platform.Interop.Rect get_rect()
    {
        return rect;
    }

    public override ClipNode? ToClipNode()
    {
        return this;
    }

    private global::Liberty.Platform.Interop.Rect rect;
}
