using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class ParagraphNode : RdlNode
{
    public override void Execute(TextRenderContext context, bool render)
    {
    }

    public override void GetElementPosition(int element, TextRenderContext context, ref int position)
    {
        position = 0;
    }

    public override void GetElementSize(ref int size)
    {
        size = 0;
    }

    public override bool SplitAtSize(TextRenderContext context, int size, bool splitAnywhere, [NotNullWhen(true)] ref RdlNode? first, [NotNullWhen(true)] ref RdlNode? second)
    {
        second = null;
        first = null;
        return false;
    }

    public override void Update(float delta)
    {
    }

    public override ParagraphNode? ToParagraphNode()
    {
        return this;
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        size.Width = 0;
        size.Height = context.GetCellHeight();
        context.GetFontMetrics(ref size.Ascent, ref size.Descent);
    }

    public override RdlNode? Clone()
    {
        return new ParagraphNode();
    }
}
