namespace Liberty.Client.Common;

public class TextBox
{
    public const int AlignNear = 0;
    public const int AlignCenter = 1;

    public const int AlignFar = 2;

    public float X;
    public float Y;
    public float Width;
    public float Height;
    public int HorizontalAlign;
    public int VerticalAlign;

    public void Draw(Font.String? line, float left, float right)
    {
        TextSize size = line!.GetSize();
        global::System.Span<float> position = stackalloc float[2];
        switch (HorizontalAlign)
        {
            case AlignCenter:
                position[0] = (Width - size.Width) * 0.5f + X;
                break;

            case AlignFar:
                position[0] = Width + X - size.Width;
                break;

            default:
                position[0] = X;
                break;
        }

        switch (VerticalAlign)
        {
            case AlignCenter:
                position[1] = (Height - size.Height) * 0.5f + Y;
                break;

            case AlignFar:
                position[1] = Height + Y - size.Height;
                break;

            default:
                position[1] = Y;
                break;
        }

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
            Font.String? line = text.Lines[(int)lineIndex].String;
            if (line != null)
            {
                TextSize size = line.GetSize();
                X = startX;
                Y = lineIndex * size.Height + startY;
                Draw(line, left, right);
            }
        }
    }
}
