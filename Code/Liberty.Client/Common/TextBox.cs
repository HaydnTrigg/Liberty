using System;

namespace Liberty.Client.Common;

public class TextBox
{
    public float X;
    public float Y;
    public float Width;
    public float Height;
    public TextAlignment HorizontalAlign;
    public TextAlignment VerticalAlign;

    public void Draw(Font.String line, float left, float right)
    {
        TextSize size = line.GetSize();
        Span<float> position = stackalloc float[2];
        position[0] = HorizontalAlign switch
        {
            TextAlignment.Center => (Width - size.Width) * 0.5f + X,
            TextAlignment.Far => Width + X - size.Width,
            _ => X,
        };

        position[1] = VerticalAlign switch
        {
            TextAlignment.Center => (Height - size.Height) * 0.5f + Y,
            TextAlignment.Far => Height + Y - size.Height,
            _ => Y,
        };

        line.Draw(position, left, right);
    }

    public void Draw(TextBlock? text, float left, float right)
    {
        if (text == null)
        {
            return;
        }

        float startX = X;
        float startY = Y;
        text.SetMaxWidth((uint)FloatToInt(Width));
        if (text.FontGeneration != Font.s_generation)
        {
            text.Layout();
        }

        uint count = (uint)text.Lines.Count;
        for (uint lineIndex = 0; lineIndex < count; lineIndex++)
        {
            Font.String line = text.Lines[(int)lineIndex].String;
            TextSize size = line.GetSize();
            X = startX;
            Y = lineIndex * size.Height + startY;
            Draw(line, left, right);
        }
    }
}
