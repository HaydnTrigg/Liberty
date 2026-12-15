using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class TextSpanNode : RdlNode
{
    public override void Update(float delta)
    {
    }

    public string? GetText()
    {
        return _text;
    }

    public int GetTextLength()
    {
        return _length;
    }

    public override TextSpanNode? ToTextSpanNode()
    {
        return this;
    }

    private string _text;
    private int _length;

    public TextSpanNode(string newText, int newLength)
    {
        SetText(newText, newLength);
    }

    [MemberNotNull(nameof(_text))]
    public void SetText(string newText, int newLength)
    {
        if (newLength < 0)
        {
            newLength = newText.Length;
        }
        _text = newText;
        _length = newLength;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        context.ExecuteText(_text, render, _length);
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        context.GetTextVisualSize(_text, size, _length);
    }

    public override void GetElementSize(ref int size)
    {
        size = _length;
    }

    public override void GetElementPosition(int element, TextRenderContext context, ref int position)
    {
        int size = 0;
        GetElementSize(ref size);
        if (element >= 0 && element < size)
        {
            VisualSize visual = new();
            context.GetTextVisualSize(_text, visual, element);
            position = visual.Width;
        }
        else
        {
            position = 0;
        }
    }

    public override bool SplitAtSize(TextRenderContext context, int size, bool splitAnywhere, [NotNullWhen(true)] ref RdlNode? first, [NotNullWhen(true)] ref RdlNode? second)
    {
        return SplitText(_text, _length, context, size, splitAnywhere, ref first, ref second);
    }

    public override RdlNode? Clone()
    {
        return new TextSpanNode(_text, _length);
    }
}
