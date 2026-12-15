using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class ClipNode : RdlNode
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

    private global::Liberty.Platform.Interop.Rect _clip;

    public ClipNode()
    {
        _clip = default;
    }

    public ClipNode(global::Liberty.Platform.Interop.Rect clip)
    {
        _clip = clip;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        context.SetClipRectangle(_clip);
    }

    public override RdlNode? Clone()
    {
        return new ClipNode(_clip);
    }
}
