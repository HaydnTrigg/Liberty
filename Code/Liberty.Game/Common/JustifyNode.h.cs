global using static Liberty.Game.Common.TextJustify;

namespace Liberty.Game.Common;

public enum TextJustify
{
    JUSTIFY_LEFT = 0,
    JUSTIFY_CENTER = 1,
    JUSTIFY_RIGHT = 2,
}

public partial class JustifyNode : RDLNode
{
    public override void Execute(TextRenderContext context, bool render)
    {
    }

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

    public override JustifyNode? ToJustifyNode()
    {
        return this;
    }

    private TextJustify justify;
}
