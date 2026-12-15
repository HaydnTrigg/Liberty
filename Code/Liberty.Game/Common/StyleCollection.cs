using System.Collections.Generic;

namespace Liberty.Game.Common;

public struct StyleCollection
{
    public class Style : RenderDisplayList
    {
        public Style()
        {
        }

        public void Set(TextRenderAttributes attributes)
        {
            Nodes.Clear();
            TextAttributesNode node = new(attributes, 0xFFFFFFFF, 0);
            Nodes.Add(new RdlEntry(node));
        }
    }

    internal static Dictionary<TextStyle, StyleCollection.Style> s_styles = [];

    public static void SetStyle(TextStyle id, RenderDisplayList style)
    {
        GetOrAddStyle(id).CopyNodes(style.Nodes);
    }

    public static void SetStyle(TextStyle id, TextRenderAttributes attributes)
    {
        GetOrAddStyle(id).Set(attributes);
    }

    private static Style GetOrAddStyle(TextStyle id)
    {
        if (!s_styles.TryGetValue(id, out Style? style))
        {
            style = new Style();
            s_styles.Add(id, style);
        }
        return style;
    }

    private static RenderDisplayList s_emptyStyle = new();

    public static RenderDisplayList GetStyle(TextStyle id)
    {
        return s_styles.TryGetValue(id, out Style? style) ? style : s_emptyStyle;
    }
}
