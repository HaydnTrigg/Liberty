using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class TextNode : RdlNode
{
    public string Text = "";

    public TextNode()
    {
    }

    public TextNode(string newText, int length)
    {
        SetText(newText, length);
    }

    protected override void Destruct()
    {
    }

    public void SetText(string newText, int length)
    {
        int count = newText.Length;
        if (length >= 0 && length < count)
        {
            count = length;
        }
        Text = newText.Substring(0, count);
    }

    public void AppendText(string moreText, int length)
    {
        int count = moreText.Length;
        if ((uint)length < (uint)count)
        {
            count = length;
        }
        Text += moreText.Substring(0, count);
    }

    public override TextNode? ToTextNode()
    {
        return this;
    }

    public override void Update(float delta)
    {
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        context.ExecuteText(Text, render, Text.Length);
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        context.GetTextVisualSize(Text, size, Text.Length);
    }

    public override void GetElementSize(ref int size)
    {
        size = Text.Length;
    }

    public override void GetElementPosition(int element, TextRenderContext context, ref int position)
    {
        int size = 0;
        GetElementSize(ref size);
        if (element >= 0 && element < size)
        {
            VisualSize visual = new();
            context.GetTextVisualSize(Text, visual, element);
            position = visual.Width;
        }
        else
        {
            position = 0;
        }
    }

    public override bool SplitAtSize(TextRenderContext context, int size, bool splitAnywhere, [NotNullWhen(true)] ref RdlNode? first, [NotNullWhen(true)] ref RdlNode? second)
    {
        return SplitText(Text, Text.Length, context, size, splitAnywhere, ref first, ref second);
    }

    public override RdlNode? Clone()
    {
        return new TextNode(Text, Text.Length);
    }
}
