using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class AttributeStackNode : RdlNode
{
    public enum Operation
    {
        Push,
        Pop,
        Clear,
        None,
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

    private AttributeStackNode.Operation _operation;

    internal const AttributeStackNode.Operation PushDefaults = AttributeStackNode.Operation.Push;

    internal const AttributeStackNode.Operation PopDefaults = AttributeStackNode.Operation.Pop;

    public AttributeStackNode()
    {
        _operation = AttributeStackNode.Operation.None;
    }

    public AttributeStackNode(AttributeStackNode.Operation operation)
    {
        _operation = operation;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        switch (_operation)
        {
            case AttributeStackNode.Operation.Push:
                context.PushDefaultAttributes();
                break;
            case AttributeStackNode.Operation.Pop:
                context.PopDefaultAttributes();
                break;
            case AttributeStackNode.Operation.Clear:
                context.ClearDefaultAttributes();
                break;
        }
    }

    public override RdlNode? Clone()
    {
        return new AttributeStackNode(_operation);
    }
}
