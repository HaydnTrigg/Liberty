using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class RichTextWindow : BaseRichTextWindow
{
    public RenderDisplayList List = new();

    public bool Wrap;

    public RichTextWindow()
    {
        DirtyLayout = DirtyImage = false;
        Wrap = true;
    }

    protected override void Destruct()
    {
        List.Delete();
        base.Destruct();
    }

    public override void LayoutLines()
    {
        Game.Common.RichTextLayout.Layout(TextContext, List, PixelWidth - TextMargin * 2, Lines, TextMargin, 0, false, out TextHeight, Wrap);
    }

    public void Clear()
    {
        if (List.Nodes.Count != 0)
        {
            List.Nodes.Clear();
            Invalidate(true, true);
        }
    }

    public void Append(RenderDisplayList other)
    {
        if (other.Nodes.Count != 0)
        {
            foreach (RdlEntry node in other.Nodes)
            {
                List.Nodes.Add(node.Clone());
            }
            Invalidate(true, true);
        }
    }

    public void Append(RdlNode node)
    {
        List.Nodes.Add(new RdlEntry(node));
        Invalidate(true, true);
    }

    public void SetWrap(bool value)
    {
        Wrap = value;
    }

    public override void Update()
    {
        List.Update((float)FrameTiming.GetDelta());
        base.Update();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        bool result = base.Setup(parent, argument);
        List.Nodes.Clear();
        return result;
    }

    internal const int TextMargin = 2;
}
