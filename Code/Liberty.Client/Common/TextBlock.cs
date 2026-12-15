using System;
using System.Collections.Generic;
using System.Text;
using Liberty.Client.Interface;

namespace Liberty.Client.Common;

public class TextBlock
{
    public class Line
    {
        public Line(Font.String line, bool number = false)
        {
            this.String = line;
            this.Number = number;
            line.AddRef();
        }

        protected virtual void Destruct()
        {
            String.Release();
        }

        public void Delete() => Destruct();

        public Font.String String;

        public bool Number;
    }

    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    public void SetMaxWidth(uint width)
    {
        if (width != MaxWidth)
        {
            MaxWidth = width;
            FontGeneration = 0;
        }
    }

    public void SetWrap(bool value)
    {
        if (Wrap != value)
        {
            Wrap = value;
            FontGeneration = 0;
        }
    }

    public void SetFont(IFont? font)
    {
        if (Font != font)
        {
            Font = font;
            foreach (TextBlock.Line line in Lines)
                line.String.SetFont(Font);
            FontGeneration = 0;
        }
    }

    public WString Text = new();

    public uint MaxLines;

    public List<TextBlock.Line> Lines = [];
    public IFont? Font;

    public TextSize Size = new();

    public int FontGeneration;

    public uint MaxWidth;

    public bool Wrap;

    internal const uint MaxLayoutLines = 1024;

    internal static void WrapText(IFont font, string text, float width, global::System.Span<string> lines, ref int count, int maxLines)
    {
        StringBuilder line = new();
        int position = 0;
        int left = text.Length;
        int lineCount = 0;
        while (left > 0)
        {
            bool full = false;
            bool first = true;
            float room = width;
            line.Clear();
            do
            {
                int wordLength = 0;
                float wordWidth = 0.0f;
                bool end = false;
                WordEnd wordEnd = WordEnd.None;
                do
                {
                    if (position + wordLength == text.Length)
                    {
                        wordEnd = WordEnd.TextEnd;
                        break;
                    }

                    char character = text[position + wordLength];
                    float charWidth = font.GetCharWidth(character);

                    if (character == '\r' || character == '\n')
                    {
                        wordEnd = WordEnd.LineFeed;
                        end = true;
                    }
                    else if (character == ' ' || character == '\t')
                    {
                        wordEnd = WordEnd.Space;
                        end = true;
                    }
                    else if (!(wordWidth + charWidth <= room) && !(first && wordLength == 0))
                    {
                        wordEnd = WordEnd.TooWide;
                        break;
                    }

                    wordWidth += charWidth;
                    wordLength++;
                }
                while (!end);

                if (first || wordEnd != WordEnd.TooWide)
                {
                    for (int charIndex = 0; charIndex < wordLength; charIndex++, position++)
                    {
                        if (text[position] != '\r' && text[position] != '\n')
                        {
                            line.Append(text[position]);
                        }
                    }

                    room -= wordWidth;
                    left -= wordLength;
                }

                if (wordEnd != WordEnd.Space)
                {
                    full = true;
                }

                first = false;
            }
            while (!full);

            if (lineCount < maxLines)
            {
                lines[lineCount] = line.ToString();
                lineCount++;
            }
        }

        count = lineCount;
    }

    public TextBlock()
    {
        MaxLines = 0x7FFF;
        Font = null;
        FontGeneration = 0;
        MaxWidth = 0x7FFF;
        Wrap = false;
    }

    public void Clear()
    {
        Text.Destroy();
        foreach (TextBlock.Line line in Lines)
        {
            line.Delete();
        }

        Lines.Clear();
        FontGeneration = 0;
    }

    public TextSize GetSize()
    {
        if (FontGeneration != global::Liberty.Client.Common.Font.s_generation)
        {
            Layout();
        }

        return Size;
    }

    public int GetLineCount()
    {
        if (FontGeneration != global::Liberty.Client.Common.Font.s_generation)
        {
            Layout();
        }

        return Lines.Count;
    }

    public void SetSize(float size, float distance)
    {
        float depth = global::System.MathF.Abs(distance);
        if (depth < 0.001f)
        {
            depth = 1.0f;
        }

        float width = WindowManager.Camera.PixelsPerUnitX / WindowManager.Camera.NearClip * (WindowManager.Camera.NearClip / depth) * size;
        SetMaxWidth((uint)DoubleToInt(global::System.Math.Floor(width + 0.5)));
    }

    public Font.String GetLine(uint index, bool number)
    {
        Font.String? line = null;
        if (index < (uint)Lines.Count)
        {
            if (Lines[(int)index].Number == number)
            {
                line = Lines[(int)index].String;
            }
            else
            {
                Lines[(int)index].String.Release();
            }
        }

        if (line == null)
        {
            if (number)
            {
                line = new Font.GlyphNumberString();
            }
            else
            {
                line = new Font.RenderedString();
            }

            line.SetFont(Font);
        }

        if (index < (uint)Lines.Count)
        {
            Lines[(int)index].String = line;
            Lines[(int)index].Number = number;
        }
        else
        {
            Lines.Add(new TextBlock.Line(line, number));
            line.Release();
        }

        return line;
    }

    public void Measure()
    {
        Size.Width = 0;
        Size.Height = 0;
        foreach (TextBlock.Line line in Lines)
        {
            TextSize lineSize = line.String.GetSize();
            if (lineSize.Width > Size.Width)
            {
                Size.Width = lineSize.Width;
            }

            Size.Height += lineSize.Height;
        }
    }

    public void Layout()
    {
        FontGeneration = global::Liberty.Client.Common.Font.s_generation;
        if (Text.Value == null || Text.Value.Length == 0 || Font == null)
        {
            return;
        }

        int count = 0;
        if (Wrap)
        {
            string[] split = new string[MaxLayoutLines];
            int max = MaxLines < MaxLayoutLines ? (int)MaxLines : (int)MaxLayoutLines;
            WrapText(Font, Text.Value, (float)MaxWidth, split, ref count, max);
            for (int lineIndex = 0; lineIndex < count; lineIndex++)
            {
                Font.String line = GetLine((uint)lineIndex, false);
                string text = split[lineIndex];
                for (int length = text.Length; length > 1;)
                {
                    if (text[--length] != ' ')
                    {
                        break;
                    }

                    text = text.Substring(0, length);
                }

                line.SetText(text);
            }
        }
        else
        {
            if (Font.CountFit(MaxWidth, Text.Value, -1) > 0)
            {
                count = 1;
                GetLine(0, false).SetText(Text.Value);
            }
        }

        for (int lineIndex = count; lineIndex < Lines.Count; lineIndex++)
        {
            Lines[lineIndex].Delete();
        }

        Lines.RemoveRange(count, Lines.Count - count);
        Measure();
    }

    public void SetText(string? text)
    {
        if (Text.NotEqual(text))
        {
            if (!Text.Empty())
            {
                Clear();
            }

            Text.Assign(text);
            FontGeneration = 0;
        }
    }

    public void SetNumber(string text)
    {
        if (!Text.Empty())
        {
            Clear();
        }

        ((Font.NumberString)GetLine(0, true)).Print(text);
        Measure();
    }
}
