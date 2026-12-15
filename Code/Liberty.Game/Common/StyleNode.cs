using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class StyleNode : RdlNode
{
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

    public override StyleNode? ToStyleNode()
    {
        return this;
    }

    private TextStyle _styleId;

    public StyleNode()
    {
        _styleId = TextStyle.None;
    }

    public StyleNode(TextStyle newStyleId)
    {
        _styleId = newStyleId;
    }

    public TextStyle GetStyleId()
    {
        return _styleId;
    }

    public void SetStyleId(TextStyle newStyleId)
    {
        _styleId = newStyleId;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        StyleCollection.GetStyle(_styleId).Execute(context, render);
    }

    public override RdlNode? Clone()
    {
        return new StyleNode(_styleId);
    }
}
