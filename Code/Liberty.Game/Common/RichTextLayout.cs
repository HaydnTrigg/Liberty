using System.Collections.Generic;

namespace Liberty.Game.Common;

public static class RichTextLayout
{
    public static void Initialize(int height)
    {
        if (s_initialized)
        {
            Shutdown();
        }
        s_textScale = height / TextScreenHeight;
        s_imageScale = height / ImageScreenHeight;

        int shadow = FloatToInt(s_textScale + s_textScale);
        GdiTextContext.SetDropShadowOffset(shadow, shadow);
        s_initialized = true;
    }

    public static void ReinitializeFonts()
    {
        for (int fontIndex = 0; fontIndex < StandardFontCount; fontIndex++)
        {
            GdiTextContext.ReleaseFont(fontIndex);
            GdiTextContext.SetFont(fontIndex, s_standardFonts[fontIndex].Description, s_textScale);
        }
    }

    public static void SetStandardFont(int index, TextRenderContext.FontDescription description)
    {
        StandardFont font = s_standardFonts[index];
        font.Name = description.Name;
        font.Description.Name = font.Name;
        font.Description.Bold = description.Bold;
        font.Description.Italic = description.Italic;
        font.Description.Underline = description.Underline;
        font.Description.Height = description.Height;
    }

    public static void Shutdown()
    {
        for (int fontIndex = 0; fontIndex < StandardFontCount; fontIndex++)
        {
            GdiTextContext.ReleaseFont(fontIndex);
        }
        s_initialized = false;
    }

    public static void Layout(TextRenderContext context, RenderDisplayList source, int width, RenderDisplayList destination, int x, int y, bool singleLine, out int height, bool wrap)
    {
        List<RdlNode> splitHalves = [];
        context.PushState();

        int maxWidth = width;
        TextNode ellipsis = new("...", -1);
        TextRenderAttributes ellipsisFont = new();
        ellipsisFont.Value = 0;
        ellipsisFont.Flags = EllipsisFont;
        TextAttributesNode ellipsisAttributes = new(ellipsisFont, 0xFF, 0);

        context.PushState();
        ellipsisAttributes.Execute(context, false);
        VisualSize ellipsisSize = new();
        ellipsis.GetVisualSize(context, ellipsisSize);
        context.PopState();

        if (singleLine && ellipsisSize.Width < width)
        {
            width -= ellipsisSize.Width;
        }

        RdlNode? node = null;
        TextJustify justify = TextJustify.Left;
        List<LineItem> line = [];
        int remaining = width;
        int lineY = y;
        Stack<NodeRange> ranges = [];
        ranges.Push(new NodeRange(source));

        while (ranges.Count != 0 || node != null || line.Count != 0)
        {
            bool lineFull = false;

            if (node == null && ranges.Count != 0)
            {
                NodeRange range = ranges.Peek();
                if (range.NextIndex == range.Nodes.Count)
                {
                    ranges.Pop();
                    continue;
                }
                node = range.Nodes[range.NextIndex++].RequiredNode;

                RdlReferenceNode? reference = node.ToRdlReferenceNode();
                if (reference != null)
                {
                    ranges.Push(new NodeRange(reference.GetList()));
                    node = null;
                    continue;
                }
                StyleNode? style = node.ToStyleNode();
                if (style != null)
                {
                    ranges.Push(new NodeRange(StyleCollection.GetStyle(style.GetStyleId())));
                    node = null;
                    continue;
                }
            }

            if (node != null)
            {
                ParagraphNode? paragraph = node.ToParagraphNode();
                JustifyNode? justifyNode = node.ToJustifyNode();
                if (paragraph != null)
                {
                    node.Execute(context, false);
                    VisualSize size = new();
                    node.GetVisualSize(context, size);
                    line.Add(new LineItem { Size = size, Node = node, Paragraph = true });
                    node = null;
                }
                else if (justifyNode != null)
                {
                    justify = justifyNode.GetJustify();
                    node.Execute(context, false);
                    node = null;
                    continue;
                }
                else
                {
                    VisualSize size = new();
                    node.GetVisualSize(context, size);
                    if (size.Width <= remaining)
                    {
                        node.Execute(context, false);
                        line.Add(new LineItem { Size = size, Node = node, Paragraph = false });
                        remaining -= size.Width;
                        node = null;
                        continue;
                    }

                    RdlNode? first = null;
                    RdlNode? second = null;
                    if (!singleLine && wrap && node.SplitAtSize(context, remaining, splitAnywhere: false, ref first, ref second))
                    {
                        splitHalves.Add(first);
                        splitHalves.Add(second);
                        first.GetVisualSize(context, size);
                        line.Add(new LineItem { Size = size, Node = first, Paragraph = false });
                        node = second;
                    }
                    else if (!singleLine && remaining != width && wrap)
                    {
                    }
                    else if (node.SplitAtSize(context, remaining, splitAnywhere: true, ref first, ref second))
                    {
                        splitHalves.Add(first);
                        splitHalves.Add(second);
                        first.GetVisualSize(context, size);
                        line.Add(new LineItem { Size = size, Node = first, Paragraph = false });
                        node = second;
                    }
                    else
                    {
                        if (!singleLine)
                        {
                            line.Add(new LineItem { Size = size, Node = node, Paragraph = false });
                        }
                        node = null;
                    }
                    lineFull = true;
                }
            }

            if (singleLine && lineFull)
            {
                if (ellipsisSize.Width >= maxWidth)
                {
                    line.Clear();
                }
                line.Add(new LineItem { Size = new VisualSize(), Node = ellipsisAttributes, Paragraph = false });
                line.Add(new LineItem { Size = ellipsisSize, Node = ellipsis, Paragraph = false });
            }

            int above = 0;
            int below = 0;
            int lineWidth = 0;
            foreach (LineItem item in line)
            {
                if (item.Size.Height - item.Size.Ascent > below)
                {
                    below = item.Size.Height - item.Size.Ascent;
                }
                if (item.Size.Ascent > above)
                {
                    above = item.Size.Ascent;
                }
                lineWidth += item.Size.Width;
            }

            int itemX = x;
            switch (justify)
            {
                case TextJustify.Left:
                    itemX = x;
                    break;
                case TextJustify.Center:
                    itemX = x + (maxWidth - lineWidth) / 2;
                    break;
                case TextJustify.Right:
                    itemX = x + maxWidth - lineWidth;
                    break;
            }

            foreach (LineItem item in line)
            {
                if (!item.Paragraph)
                {
                    if (item.Size.Width > 0)
                    {
                        PositionNode position = new();
                        position.SetPositionY((float)(lineY + above - item.Size.Ascent));
                        position.SetRelativeY(false);
                        position.SetPositionX((float)itemX);
                        position.SetRelativeX(false);
                        destination.Nodes.Add(new RdlEntry(position));
                    }
                    destination.Nodes.Add(new RdlEntry(item.Node));
                }
                itemX += item.Size.Width;
            }

            lineY += above + below;
            line.Clear();
            remaining = width;
            if (singleLine)
            {
                break;
            }
        }

        foreach (RdlNode half in splitHalves)
        {
            half.Delete();
        }
        context.PopState();

        height = lineY - y;
    }

    public static int CompareText(RenderDisplayList first, RenderDisplayList second, bool caseSensitive)
    {
        int firstIndex = 0;
        int secondIndex = 0;
        string? textFirst = null;
        int atFirst = 0;
        int lengthFirst = 0;
        string? textSecond = null;
        int atSecond = 0;
        int lengthSecond = 0;

        for (;;)
        {
            for (; textFirst == null && firstIndex < first.Nodes.Count; ++firstIndex)
            {
                RdlNode node = first.Nodes[firstIndex].RequiredNode;
                TextNode? textNode = node.ToTextNode();
                TextSpanNode? textSpanNode = node.ToTextSpanNode();
                if (textNode != null)
                {
                    lengthFirst = textNode.Text.Length;
                    if (lengthFirst != 0)
                    {
                        textFirst = textNode.Text;
                        atFirst = 0;
                    }
                }
                else if (textSpanNode != null)
                {
                    textFirst = textSpanNode.GetText();
                    atFirst = 0;
                    lengthFirst = textSpanNode.GetTextLength();
                }
            }
            while (textSecond == null && secondIndex < second.Nodes.Count)
            {
                RdlNode node = second.Nodes[secondIndex].RequiredNode;
                TextNode? textNode = node.ToTextNode();
                TextSpanNode? textSpanNode = node.ToTextSpanNode();
                if (textNode != null)
                {
                    lengthSecond = textNode.Text.Length;
                    if (lengthSecond != 0)
                    {
                        textSecond = textNode.Text;
                        atSecond = 0;
                        break;
                    }
                }
                else if (textSpanNode != null)
                {
                    textSecond = textSpanNode.GetText();
                    atSecond = 0;
                    lengthSecond = textSpanNode.GetTextLength();
                    break;
                }
                ++secondIndex;
            }

            if (textSecond == null)
            {
                return textFirst != null ? 1 : 0;
            }
            if (textFirst == null)
            {
                return -1;
            }
            while (lengthFirst > 0 && lengthSecond > 0)
            {
                int difference = caseSensitive ? textFirst[atFirst] - textSecond[atSecond]
                    : AsciiLower(textFirst[atFirst]) - AsciiLower(textSecond[atSecond]);
                if (difference != 0)
                {
                    return difference;
                }
                atFirst++;
                atSecond++;
                lengthFirst--;
                lengthSecond--;
            }
            if (lengthFirst <= 0)
            {
                textFirst = null;
                lengthFirst = 0;
            }
            if (lengthSecond <= 0)
            {
                textSecond = null;
                lengthSecond = 0;
            }
        }
    }

    internal static StandardFont[] s_standardFonts =
    [
        new(UnicodeFace, 22), new(UnicodeFace, 26), new(DisplayFace, 16), new(DisplayFace, 18),
        new(UnicodeFace, 22), new(UnicodeFace, 26), new(DisplayFace, 16), new(DisplayFace, 18),
        new(UnicodeFace, 22), new(UnicodeFace, 26), new(DisplayFace, 16), new(DisplayFace, 18),
        new(UnicodeFace, 22), new(UnicodeFace, 26), new(DisplayFace, 16), new(DisplayFace, 18),
        new(UnicodeFace, 22), new(UnicodeFace, 26), new(DisplayFace, 16), new(DisplayFace, 18),
        new(UnicodeFace, 22), new(UnicodeFace, 26), new(DisplayFace, 16), new(DisplayFace, 18),
        new(UnicodeFace, 22), new(UnicodeFace, 26), new(DisplayFace, 16), new(DisplayFace, 18),
        new(UnicodeFace, 22), new(UnicodeFace, 26), new(DisplayFace, 16), new(DisplayFace, 18),
    ];

    internal class StandardFont
    {
        public StandardFont(string face, int height)
        {
            Name = face;
            Description.Name = Name;
            Description.Height = height;
            Description.Bold = false;
            Description.Italic = false;
            Description.Underline = false;
        }

        public TextRenderContext.FontDescription Description = new();
        public string? Name = "";
    }

    internal const string UnicodeFace = "Arial Unicode MS";

    internal const string DisplayFace = "Vibrocentric";

    internal const int StandardFontCount = 32;

    internal static int AsciiLower(char character) => char.IsAsciiLetterUpper(character) ? character + 32 : character;

    internal static bool s_initialized = false;

    internal static float s_textScale = 1.0f;

    internal static float s_imageScale = 1.0f;

    internal const float TextScreenHeight = 768.0f;

    internal const float ImageScreenHeight = 600.0f;

    internal const byte EllipsisFont = 0x10;

    internal class LineItem
    {
        public VisualSize Size = new();
        public required RdlNode Node;
        public bool Paragraph;
    }

    internal class NodeRange
    {
        public NodeRange(RenderDisplayList list)
        {
            Nodes = list.Nodes;
        }

        public List<RdlEntry> Nodes;
        public int NextIndex;
    }
}
