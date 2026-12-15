using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class RdlReferenceNode : RdlNode
{
    public RdlReferenceNode(RenderDisplayList displayList)
    {
        _list = displayList;
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
    }

    public override bool SplitAtSize(TextRenderContext context, int size, bool splitAnywhere, [NotNullWhen(true)] ref RdlNode? first, [NotNullWhen(true)] ref RdlNode? second)
    {
        second = null;
        first = null;
        return false;
    }

    public RenderDisplayList GetList()
    {
        return _list;
    }

    public override RdlReferenceNode? ToRdlReferenceNode()
    {
        return this;
    }

    private RenderDisplayList _list;

    public override void Execute(TextRenderContext context, bool render)
    {
        _list.Execute(context, render);
    }

    public override void Update(float delta)
    {
        _list.Update(delta);
    }

    public override void GetElementSize(ref int size)
    {
        size = _list.GetElementCount();
    }

    public override void GetElementPosition(int element, TextRenderContext context, ref int position)
    {
        float x = 0;
        float y = 0;
        float height = 0;
        if (_list.GetElementPosition(context, element, ref x, ref y, ref height))
        {
            position = FloatToInt(x);
        }
        else
        {
            position = 0;
        }
    }

    public override RdlNode? Clone()
    {
        return new RdlReferenceNode(_list);
    }
}
