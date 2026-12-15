using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public abstract class RdlNode
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void Execute(TextRenderContext context, bool render);

    public abstract void Update(float delta);

    public abstract void GetVisualSize(TextRenderContext context, VisualSize size);

    public abstract void GetElementSize(ref int size);

    public abstract void GetElementPosition(int element, TextRenderContext context, ref int position);

    public abstract bool SplitAtSize(TextRenderContext context, int size, bool splitAnywhere, [NotNullWhen(true)] ref RdlNode? first, [NotNullWhen(true)] ref RdlNode? second);

    public abstract RdlNode? Clone();

    public virtual TextNode? ToTextNode()
    {
        return null;
    }

    public virtual TextAttributesNode? ToTextAttributesNode()
    {
        return null;
    }

    public virtual PositionNode? ToPositionNode()
    {
        return null;
    }

    public virtual ParagraphNode? ToParagraphNode()
    {
        return null;
    }

    public virtual JustifyNode? ToJustifyNode()
    {
        return null;
    }

    public virtual StyleNode? ToStyleNode()
    {
        return null;
    }

    public virtual RdlReferenceNode? ToRdlReferenceNode()
    {
        return null;
    }

    public virtual TextSpanNode? ToTextSpanNode()
    {
        return null;
    }

    internal static bool SplitText(string text, int length, TextRenderContext context, int width, bool splitAnywhere, [NotNullWhen(true)] ref RdlNode? first, [NotNullWhen(true)] ref RdlNode? second)
    {
        int fit = 0;
        context.GetTextFit(text, width, ref fit, length);
        if (fit < length)
        {
            if (!splitAnywhere)
            {
                while (fit > 0 && !char.IsWhiteSpace(text[fit - 1]))
                {
                    fit--;
                }
            }
            if (fit != 0)
            {
                first = new TextNode(text, fit);
                second = new TextNode(text.Substring(fit), length - fit);
                return true;
            }
        }
        second = null;
        first = null;
        return false;
    }
}
