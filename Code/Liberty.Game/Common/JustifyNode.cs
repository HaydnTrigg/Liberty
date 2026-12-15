using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class JustifyNode : RdlNode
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

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        size.Width = 0;
        size.Height = 0;
        size.Ascent = 0;
        size.Descent = 0;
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

    public override JustifyNode? ToJustifyNode()
    {
        return this;
    }

    private TextJustify _justify;

    public JustifyNode(TextJustify newJustify = TextJustify.Left)
    {
        _justify = newJustify;
    }

    public override RdlNode? Clone()
    {
        return new JustifyNode(_justify);
    }

    public TextJustify GetJustify()
    {
        return _justify;
    }

    public void SetJustify(TextJustify newJustify)
    {
        _justify = newJustify;
    }
}
