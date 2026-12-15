using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class TextAttributesNode : RdlNode
{
    public TextRenderAttributes Attributes = new();

    public uint Mask;

    public uint DefaultMask;

    public TextAttributesNode()
    {
        Attributes = TextRenderAttributes.s_initial.Clone();
        Mask = 0;
        DefaultMask = 0;
    }

    public TextAttributesNode(TextRenderAttributes newAttributes, uint newMask, uint newDefaultMask)
    {
        SetAttributes(newAttributes, newMask);
        DefaultMask = newDefaultMask;
    }

    protected override void Destruct()
    {
    }

    public void SetAttributes(TextRenderAttributes newAttributes, uint newMask)
    {
        Mask = newMask;
        Attributes.Value = newAttributes.Value & newMask;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        TextRenderAttributes current = context.GetCurrentAttributes().Clone();
        TextRenderAttributes defaults = context.GetDefaultAttributes();
        TextRenderAttributes result = new();
        result.Value = (((Attributes.Value & ~DefaultMask) | (defaults.Value & DefaultMask)) & Mask) | (current.Value & ~Mask);
        context.SetCurrentAttributes(result);
    }

    public override void GetElementSize(ref int size)
    {
        size = 0;
    }

    public override void GetElementPosition(int element, TextRenderContext context, ref int position)
    {
        position = 0;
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

    public override RdlNode? Clone()
    {
        return new TextAttributesNode(Attributes, Mask, DefaultMask);
    }

    public override TextAttributesNode? ToTextAttributesNode()
    {
        return this;
    }

    public override void Update(float delta)
    {
    }

    public void SetDefaultMask(uint newDefaultMask)
    {
        DefaultMask = newDefaultMask;
    }
}
