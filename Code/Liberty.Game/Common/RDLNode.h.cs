
namespace Liberty.Game.Common;

public abstract partial class RDLNode
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void Execute(TextRenderContext context, bool render);

    public abstract void Update(float delta);

    public abstract void GetVisualSize(TextRenderContext context, VisualSize size);

    public abstract void GetElementSize(ref int size);

    public abstract void GetElementPos(int element, TextRenderContext context, ref int pos);

    public abstract bool SplitAtSize(TextRenderContext context, int size, uint flags, ref RDLNode? first, ref RDLNode? second);

    public abstract RDLNode? Clone();

    public virtual TextNode? ToTextNode()
    {
        return null;
    }

    public virtual TRANode? ToTRANode()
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

    public virtual ClipNode? ToClipNode()
    {
        return null;
    }

    public virtual StyleNode? ToStyleNode()
    {
        return null;
    }

    public virtual NullNode? ToNullNode()
    {
        return null;
    }

    public virtual RDLRefNode? ToRDLRefNode()
    {
        return null;
    }

    public virtual TextPtrNode? ToTextPtrNode()
    {
        return null;
    }

    public virtual ImageNode? ToImageNode()
    {
        return null;
    }

    public virtual AttribStackNode? ToAttribStackNode()
    {
        return null;
    }
}
