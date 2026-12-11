using System.Collections.Generic;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.RichDisplayList_cpp;

public partial class TextRenderContext
{
    public TextRenderContext()
    {
        defaultAttributes.CopyFrom(INITIAL_ATTRIBUTES);
        currentAttributes.CopyFrom(defaultAttributes);
        posH = 0;
        posV = 0;
        originH = 0;
        originV = 0;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    private void get_state(TextRenderContext.State state)
    {
        state.attributes.CopyFrom(currentAttributes);
        state.posH = posH;
        state.posV = posV;
        get_clip_rect(ref state.clip);
    }

    private void set_state(TextRenderContext.State state)
    {
        currentAttributes.CopyFrom(state.attributes);
        set_pos(state.posH, state.posV);
        set_clip_rect(state.clip);
    }

    public TextRenderAttributes get_current_attributes()
    {
        return currentAttributes;
    }

    public TextRenderAttributes get_default_attributes()
    {
        return defaultStack.Count == 0 ? defaultAttributes : defaultStack.Peek();
    }

    public void set_current_attributes(TextRenderAttributes attributes)
    {
        currentAttributes.CopyFrom(attributes);
    }

    public void push_default_attributes()
    {
        defaultStack.Push(currentAttributes.Clone());
    }

    public void pop_default_attributes()
    {
        defaultStack.TryPop(out _);
    }

    public void clear_default_attributes()
    {
        defaultStack.Clear();
    }

    public int get_pos_v()
    {
        return posV;
    }

    public void set_pos_v(int v)
    {
        posV = v;
    }

    public int get_pos_h()
    {
        return posH;
    }

    public void set_pos_h(int h)
    {
        posH = h;
    }

    public void set_origin_v(int v)
    {
        originV = v;
    }

    public void set_origin_h(int h)
    {
        originH = h;
    }

    public void reset_to_default()
    {
        if (defaultStack.Count != 0)
        {
            global::System.Diagnostics.Debug.Write($"size {defaultStack.Count}\n");
        }
        clear_default_attributes();
        currentAttributes.CopyFrom(get_default_attributes());
    }

    public void push_state()
    {
        TextRenderContext.State state = new();
        get_state(state);
        states.Push(state);
    }

    public void pop_state()
    {
        set_state(states.Pop());
    }
}

public partial class DeviceTRC
{
    public partial class WinFont
    {
        public WinFont()
        {
            font = 0;
            logfont = default;
        }

        public void set(TextRenderContext.FontDesc desc)
        {
            height = desc.height;
            logfont = default;
            logfont.lfHeight = height;
            logfont.lfWeight = desc.bold ? 700 : 400;
            logfont.lfCharSet = 1;
            logfont.lfOutPrecision = 4;
            logfont.lfClipPrecision = 0;
            logfont.lfQuality = 4;
            logfont.lfPitchAndFamily = 0 | 0;
            logfont.lfFaceName = desc.name!;
            logfont.lfItalic = (byte)(desc.italic ? 1 : 0);
            logfont.lfUnderline = (byte)(desc.underline ? 1 : 0);
            logfont.lfStrikeOut = 0;
        }
    }
}

public partial class DeviceTRC
{
    public partial class BMPImage
    {
        public BMPImage(string? name)
        {
            width = 0.0f;
            height = 0.0f;
            if (name == null)
            {
                return;
            }

            string path;
            string file = name;
            if (!name.StartsWith("\\\\", global::System.StringComparison.Ordinal) && !(name.Length > 1 && name[1] == ':'))
            {
                path = mImageRoot + name;
                file = path;
            }

            bitmap = global::Liberty.Platform.Gdi.LoadImage(0, file, 0, 0, 0, 0x0010 | 0x2000);
            if (bitmap == 0)
            {
                GameLog.Notice($"Common/RichDisplayList.cpp(702) : NOTICE:General:Failed to load image from \"{file}\"\n");
                return;
            }

            nint screen = global::Liberty.Platform.Gdi.GetDC(0);
            dc = global::Liberty.Platform.Gdi.CreateCompatibleDC(screen);
            if (dc != 0)
            {
                global::Liberty.Platform.Gdi.DIBSECTION info;
                global::Liberty.Platform.Gdi.GetObject(bitmap, out info);
                width = (float)info.dsBm.bmWidth;
                height = (float)info.dsBm.bmHeight;
                old = global::Liberty.Platform.Gdi.SelectObject(dc, bitmap);
            }
            global::Liberty.Platform.Gdi.ReleaseDC(0, screen);
        }

        protected override void Destruct()
        {
            if (dc != 0)
            {
                global::Liberty.Platform.Gdi.SelectObject(dc, old);
                global::Liberty.Platform.Gdi.DeleteDC(dc);
                dc = 0;
                old = 0;
            }
            if (bitmap != 0)
            {
                global::Liberty.Platform.Gdi.DeleteObject(bitmap);
                bitmap = 0;
            }
            base.Destruct();
        }
    }
}

public partial class DeviceTRC
{
    public DeviceTRC()
    {
        dc = 0;
        clip = default;
    }

    protected override void Destruct()
    {
    }

    public void bind_to_dc(nint new_dc)
    {
        dc = new_dc;
    }

    public static void static_set_font(int index, TextRenderContext.FontDesc desc, float scale)
    {
        for (int i = 0; i < 8; i++)
        {
            WinFont font = mFont[index * 8 + i];
            FontDesc style = FONT_STYLES[i].Clone();
            style.name = desc.name;
            style.height = desc.height;
            font.set(style);
            if (font.font != 0)
            {
                global::Liberty.Platform.Gdi.DeleteObject(font.font);
                font.font = 0;
            }
            font.logfont.lfHeight = FloatToInt(font.height * scale);
            font.font = global::Liberty.Platform.Gdi.CreateFontIndirect(in font.logfont);
            if (font.font != 0)
            {
                nint measure = global::Liberty.Platform.Gdi.CreateCompatibleDC(0);
                nint old = global::Liberty.Platform.Gdi.SelectObject(measure, font.font);
                global::Liberty.Platform.Gdi.GetTextMetrics(measure, out font.metrics);
                global::Liberty.Platform.Gdi.SelectObject(measure, old);
                global::Liberty.Platform.Gdi.DeleteDC(measure);
            }
            else
            {
                GameLog.Notice("Common/RichDisplayList.cpp(787) : NOTICE:General:Failed to create font.\n");
            }
        }
    }

    public static void release_font(int index)
    {
        for (int i = 0; i < 8; i++)
        {
            WinFont font = mFont[index * 8 + i];
            if (font.font != 0)
            {
                global::Liberty.Platform.Gdi.DeleteObject(font.font);
                font.font = 0;
            }
        }
    }

    public static void set_image_root(string? path)
    {
        BMPImage.mImageRoot = path!;
        if (BMPImage.mImageRoot.Length == 0 || BMPImage.mImageRoot[BMPImage.mImageRoot.Length - 1] != '\\')
        {
            BMPImage.mImageRoot += '\\';
        }
    }

    public static void set_drop_shadow_offset(int x, int y)
    {
        mDropShadowX = x;
        mDropShadowY = y;
    }

    public override int get_cell_height()
    {
        return mFont[currentAttributes.flags].metrics.tmHeight;
    }

    public override void get_font_metrics(ref int ascent, ref int descent)
    {
        ascent = mFont[currentAttributes.flags].metrics.tmAscent;
        descent = mFont[currentAttributes.flags].metrics.tmDescent;
    }

    public override void get_text_visual_size(string? text, VisualSize size, int length)
    {
        if (text == null)
        {
            size.ascent = 0;
            size.descent = 0;
            return;
        }
        if (length == -1)
        {
            length = text.Length;
        }

        WinFont font = mFont[currentAttributes.flags];
        SelectedFont selected = new SelectedFont(dc, font.font);
        try
        {
            global::Liberty.Platform.Gdi.SIZE extent;
            if (global::Liberty.Platform.Gdi.GetTextExtentPoint32(dc, text, length, out extent))
            {
                size.height = extent.cy;
                size.width = extent.cx;
            }
            else
            {
                size.width = 0;
                size.height = 0;
            }
            size.ascent = font.metrics.tmAscent;
            size.descent = font.metrics.tmDescent;
        }
        finally
        {
            selected.Delete();
        }
    }

    public override void get_text_fit(string? text, int width, ref int fit, int length)
    {
        if (text == null || length == 0)
        {
            fit = 0;
            return;
        }

        SelectedFont selected = new SelectedFont(dc, mFont[currentAttributes.flags].font);
        try
        {
            if (length == -1)
            {
                length = text.Length;
            }
            if (!global::Liberty.Platform.Gdi.GetTextExtentExPoint(dc, text, length, width, out fit))
            {
                fit = 0;
            }
        }
        finally
        {
            selected.Delete();
        }
    }

    public override void execute_text(string? text, bool render, int length)
    {
        if (text == null)
        {
            return;
        }

        SelectedFont selected = new SelectedFont(dc, mFont[currentAttributes.flags].font);
        try
        {
            if (length == -1)
            {
                length = text.Length;
            }
            if (render)
            {
                global::Liberty.Platform.Gdi.SetTextAlign(dc, 0 | 0);
                global::Liberty.Platform.Gdi.SetBkColor(dc, 0);
                global::Liberty.Platform.Gdi.SetBkMode(dc, 1);
                global::Liberty.Platform.Gdi.SetTextColor(dc, 0x0A0A0A);
                global::Liberty.Platform.Gdi.ExtTextOut(dc, posH + originH + mDropShadowX, posV + originV + mDropShadowY, 2, text, length);
                global::Liberty.Platform.Gdi.SetTextColor(dc, currentAttributes.color);
                global::Liberty.Platform.Gdi.ExtTextOut(dc, posH + originH, posV + originV, 2, text, length);
            }

            global::Liberty.Platform.Gdi.SIZE extent;
            global::Liberty.Platform.Gdi.GetTextExtentPoint32(dc, text, length, out extent);
            posH += extent.cx;
        }
        finally
        {
            selected.Delete();
        }
    }

    public override void execute_image(TextRenderContext.Image? image, bool render)
    {
        if (render)
        {
            global::Liberty.Platform.Gdi.StretchBlt(dc, originH + posH, originV + posV, FloatToInt(image_scale * image!.width),
                FloatToInt(image_scale * image.height), ((BMPImage)image).dc, 0, 0,
                FloatToInt(image.width), FloatToInt(image.height), 0x00CC0020);
        }
        posH = FloatToInt(posH + image_scale * image!.width);
    }

    public override void set_clip_rect(in global::Liberty.Platform.Interop.Rect rect)
    {
        if (dc != 0)
        {
            if (rect.Bottom != rect.Top && rect.Left != rect.Right)
            {
                global::Liberty.Platform.Interop.Rect box = rect;
                box.Left += originH;
                box.Right += originH;
                box.Top += originV;
                box.Bottom += originV;
                nint region = global::Liberty.Platform.Gdi.CreateRectRgnIndirect(in box);
                if (region != 0)
                {
                    if (global::Liberty.Platform.Gdi.SelectClipRgn(dc, region) == 0)
                    {
                        GameLog.Notice("Common/RichDisplayList.cpp(950) : NOTICE:General:Failed to select clipping region into DC\n");
                    }
                    global::Liberty.Platform.Gdi.DeleteObject(region);
                }
            }
            else
            {
                global::Liberty.Platform.Gdi.SelectClipRgn(dc, 0);
            }
        }
        clip = rect;
    }

    public override void get_clip_rect(ref global::Liberty.Platform.Interop.Rect rect)
    {
        if (dc != 0)
        {
            nint region = global::Liberty.Platform.Gdi.CreateRectRgn(0, 0, 10, 10);
            int result = global::Liberty.Platform.Gdi.GetClipRgn(dc, region);
            if (result == 0)
            {
                clip = default;
            }
            else if (result != -1)
            {
                global::Liberty.Platform.Interop.Rect box;
                global::Liberty.Platform.Gdi.GetRgnBox(region, out box);
                box.Left += -originH;
                box.Right += -originH;
                box.Top += -originV;
                box.Bottom += -originV;
                clip = box;
            }
            global::Liberty.Platform.Gdi.DeleteObject(region);
        }
        rect = clip;
    }

    public override TextRenderContext.Image? create_image(string? file_name)
    {
        return new BMPImage(file_name);
    }

    public override void destroy_image(TextRenderContext.Image? image)
    {
        image?.Delete();
    }
}

public partial class TRANode
{
    public TRANode()
    {
        attributes = INITIAL_ATTRIBUTES.Clone();
        mask = 0;
        defaultMask = 0;
    }

    public TRANode(TextRenderAttributes new_attributes, uint new_mask, uint new_default_mask)
    {
        set_attributes(new_attributes, new_mask);
        defaultMask = new_default_mask;
    }

    protected override void Destruct()
    {
    }

    public void set_attributes(TextRenderAttributes new_attributes, uint new_mask)
    {
        mask = new_mask;
        attributes.value = new_attributes.value & new_mask;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        TextRenderAttributes current = context.get_current_attributes().Clone();
        TextRenderAttributes defaults = context.get_default_attributes();
        TextRenderAttributes result = new();
        result.value = (((attributes.value & ~defaultMask) | (defaults.value & defaultMask)) & mask) | (current.value & ~mask);
        context.set_current_attributes(result);
    }

    public override void GetElementSize(ref int size)
    {
        size = 0;
    }

    public override void GetElementPos(int element, TextRenderContext context, ref int pos)
    {
        pos = 0;
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        size.width = 0;
        size.height = 0;
        size.ascent = 0;
        size.descent = 0;
    }

    public override bool SplitAtSize(TextRenderContext context, int size, uint flags, ref RDLNode? first, ref RDLNode? second)
    {
        second = null;
        first = null;
        return false;
    }

    public override RDLNode? Clone()
    {
        return new TRANode(attributes, mask, defaultMask);
    }

    public override TRANode? ToTRANode()
    {
        return this;
    }

    public override void Update(float delta)
    {
    }

    public void set_default_mask(uint new_default_mask)
    {
        defaultMask = new_default_mask;
    }
}

public partial class TextNode
{
    public TextNode()
    {
    }

    public TextNode(string new_text, int length)
    {
        set_text(new_text, length);
    }

    protected override void Destruct()
    {
    }

    public void set_text(string new_text, int length)
    {
        int count = new_text.Length;
        if (length >= 0 && length < count)
        {
            count = length;
        }
        text = new_text.Substring(0, count);
    }

    public void append_text(string? more_text, int length)
    {
        int count = more_text!.Length;
        if ((uint)length < (uint)count)
        {
            count = length;
        }
        text += more_text.Substring(0, count);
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
        context.execute_text(text, render, text.Length);
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        context.get_text_visual_size(text, size, text.Length);
    }

    public override void GetElementSize(ref int size)
    {
        size = text.Length;
    }

    public override void GetElementPos(int element, TextRenderContext context, ref int pos)
    {
        int size = 0;
        GetElementSize(ref size);
        if (element >= 0 && element < size)
        {
            VisualSize visual = new();
            context.get_text_visual_size(text, visual, element);
            pos = visual.width;
        }
        else
        {
            pos = 0;
        }
    }

    public override bool SplitAtSize(TextRenderContext context, int size, uint flags, ref RDLNode? first, ref RDLNode? second)
    {
        return split_text(text, text.Length, context, size, flags, ref first, ref second);
    }

    public override RDLNode? Clone()
    {
        return new TextNode(text, text.Length);
    }
}

public partial class TextPtrNode
{
    public TextPtrNode()
    {
        text = null;
        length = 0;
    }

    public TextPtrNode(string? new_text, int new_length)
    {
        set_text(new_text, new_length);
    }

    public void set_text(string? new_text, int new_length)
    {
        if (new_length < 0)
        {
            new_length = new_text!.Length;
        }
        text = new_text;
        length = new_length;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        context.execute_text(text, render, length);
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        context.get_text_visual_size(text, size, length);
    }

    public override void GetElementSize(ref int size)
    {
        size = length;
    }

    public override void GetElementPos(int element, TextRenderContext context, ref int pos)
    {
        int size = 0;
        GetElementSize(ref size);
        if (element >= 0 && element < size)
        {
            VisualSize visual = new();
            context.get_text_visual_size(text, visual, element);
            pos = visual.width;
        }
        else
        {
            pos = 0;
        }
    }

    public override bool SplitAtSize(TextRenderContext context, int size, uint flags, ref RDLNode? first, ref RDLNode? second)
    {
        return split_text(text, length, context, size, flags, ref first, ref second);
    }

    public override RDLNode? Clone()
    {
        return new TextPtrNode(text, length);
    }
}

public partial class AttribStackNode
{
    public AttribStackNode()
    {
        op = (AttribStackNode.Op)3;
    }

    public AttribStackNode(AttribStackNode.Op new_op)
    {
        op = new_op;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        switch ((int)op)
        {
            case 0:
                context.push_default_attributes();
                break;
            case 1:
                context.pop_default_attributes();
                break;
            case 2:
                context.clear_default_attributes();
                break;
        }
    }

    public override RDLNode? Clone()
    {
        return new AttribStackNode(op);
    }
}

public partial class ImageNode
{
    public ImageNode()
    {
        image = null;
    }

    public ImageNode(TextRenderContext.Image? new_image)
    {
        image = new_image;
    }

    protected override void Destruct()
    {
        image = null;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        context.execute_image(image, render);
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        if (image != null)
        {
            size.width = FloatToInt(image_scale * image.width);
            size.height = FloatToInt(image_scale * image.height);
            size.ascent = size.height;
            size.descent = 0;
        }
        else
        {
            size.width = 0;
            size.height = 0;
            size.ascent = 0;
            size.descent = 0;
        }
    }

    public override void GetElementSize(ref int size)
    {
        size = image != null ? 1 : 0;
    }

    public override RDLNode? Clone()
    {
        return new ImageNode(image);
    }
}

public partial class PositionNode
{
    public PositionNode()
    {
        rel_h = false;
        rel_v = false;
        v = 0.0f;
        h = 0.0f;
    }

    public void set_pos(float new_h, float new_v)
    {
        h = new_h;
        v = new_v;
    }

    public bool is_rel_h()
    {
        return rel_h;
    }

    public bool is_rel_v()
    {
        return rel_v;
    }

    public void set_rel_h(bool relative)
    {
        rel_h = relative;
    }

    public void set_rel_v(bool relative)
    {
        rel_v = relative;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        float x = h;
        if (rel_h)
        {
            x += context.get_pos_h();
        }
        float y = v;
        if (rel_v)
        {
            y += context.get_pos_v();
        }
        context.set_pos(FloatToInt(x), FloatToInt(y));
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        size.width = rel_h ? FloatToInt(h) : 0;
        size.height = rel_v ? FloatToInt(v) : 0;
        size.ascent = 0;
        size.descent = 0;
    }

    public override RDLNode? Clone()
    {
        PositionNode node = new();
        node.set_rel_h(rel_h);
        node.set_rel_v(rel_v);
        node.set_pos(h, v);
        return node;
    }
}

public partial class ParagraphNode
{
    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        size.width = 0;
        size.height = context.get_cell_height();
        context.get_font_metrics(ref size.ascent, ref size.descent);
    }

    public override RDLNode? Clone()
    {
        return new ParagraphNode();
    }
}

public partial class JustifyNode
{
    public JustifyNode(TextJustify new_justify = TextJustify.JUSTIFY_LEFT)
    {
        justify = new_justify;
    }

    public override RDLNode? Clone()
    {
        return new JustifyNode(justify);
    }

    public TextJustify get_justify()
    {
        return justify;
    }

    public void set_justify(TextJustify new_justify)
    {
        justify = new_justify;
    }
}

public partial class ClipNode
{
    public ClipNode()
    {
        rect = default;
    }

    public ClipNode(global::Liberty.Platform.Interop.Rect new_rect)
    {
        rect = new_rect;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        context.set_clip_rect(rect);
    }

    public override RDLNode? Clone()
    {
        return new ClipNode(rect);
    }
}

public partial class StyleNode
{
    public StyleNode()
    {
        style_id = 0;
    }

    public StyleNode(ushort new_style_id)
    {
        style_id = new_style_id;
    }

    public ushort get_style_id()
    {
        return style_id;
    }

    public void set_style_id(ushort new_style_id)
    {
        style_id = new_style_id;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        StyleCollection.get_style(style_id).execute(context, render);
    }

    public override RDLNode? Clone()
    {
        return new StyleNode(style_id);
    }
}

public partial class RDLRefNode
{
    public override void Execute(TextRenderContext context, bool render)
    {
        list.execute(context, render);
    }

    public override void Update(float delta)
    {
        list.update(delta);
    }

    public override void GetElementSize(ref int size)
    {
        size = list.get_element_count();
    }

    public override void GetElementPos(int element, TextRenderContext context, ref int pos)
    {
        float x = 0;
        float y = 0;
        float height = 0;
        if (list.get_element_pos(context, element, ref x, ref y, ref height))
        {
            pos = FloatToInt(x);
        }
        else
        {
            pos = 0;
        }
    }

    public override RDLNode? Clone()
    {
        return new RDLRefNode(list);
    }
}

public partial class RenderDisplayList
{
    public void execute(TextRenderContext context, bool render)
    {
        foreach (RDLNodePtr entry in nodes)
        {
            entry.node!.Execute(context, render);
        }
    }

    public void update(float delta)
    {
        foreach (RDLNodePtr entry in nodes)
        {
            entry.node!.Update(delta);
        }
    }

    public int get_element_count()
    {
        int count = 0;
        foreach (RDLNodePtr entry in nodes)
        {
            int size = 0;
            entry.node!.GetElementSize(ref size);
            count += size;
        }
        return count;
    }

    public bool get_element_pos(TextRenderContext context, int element, ref float x, ref float y, ref float height)
    {
        int pos = 0;
        foreach (RDLNodePtr entry in nodes)
        {
            int size = 0;
            entry.node!.GetElementSize(ref size);
            if (element < size)
            {
                entry.node.GetElementPos(element, context, ref pos);
                break;
            }
            entry.node.Execute(context, false);
            element -= size;
        }
        x = context.get_pos_h() + pos;
        y = context.get_pos_v();
        height = context.get_cell_height();
        return true;
    }
}

public partial struct StyleCollection
{
    public partial class Style
    {
        public void set(TextRenderAttributes attributes)
        {
            nodes.Clear();
            TRANode node = new(attributes, 0xFFFFFFFF, 0);
            nodes.Add(new RDLNodePtr(node));
        }
    }
}

public partial struct StyleCollection
{
    public static void set_style(ushort id, RenderDisplayList style)
    {
        GetOrAddStyle(id).CopyNodes(style.nodes);
    }

    public static void set_style(ushort id, TextRenderAttributes attributes)
    {
        GetOrAddStyle(id).set(attributes);
    }

    private static Style GetOrAddStyle(ushort id)
    {
        if (!mStyles.TryGetValue(id, out Style? style))
        {
            style = new Style();
            mStyles.Add(id, style);
        }
        return style;
    }

    private static RenderDisplayList get_style_empty = new();

    public static RenderDisplayList get_style(ushort id)
    {
        return mStyles.TryGetValue(id, out Style? style) ? style : get_style_empty;
    }
}

public partial class BinaryRDLReader
{
    public override bool read_buffer(RenderDisplayList list, global::System.ReadOnlySpan<byte> buffer, uint size)
    {
        const uint ChunkSize = RDLChunk.CHUNK_SIZE;
        bool result = true;
        int chunk = 0;
        while (size >= ChunkSize)
        {
            RDLChunk header = RDLChunk.read(buffer, chunk);
            int data = chunk + (int)ChunkSize;
            if (header.length > size - ChunkSize)
            {
                result = false;
                break;
            }
            if (header.length != 0)
            {
                switch (header.type)
                {
                    case (uint)RDLChunkType.CHUNK_ATTRIBUTES:
                        if (header.length < 8)
                        {
                            result = false;
                            break;
                        }
                        {
                            TextRenderAttributes attributes = new();
                            attributes.value = read_uint(buffer, data);
                            TRANode node = new(attributes, read_uint(buffer, data + 4), 0);
                            list.nodes.Add(new RDLNodePtr(node));
                        }
                        break;

                    case (uint)RDLChunkType.CHUNK_TEXT:
                        {
                            string source = read_text(buffer, data, (int)(header.length / 2));
                            TextNode node = new(source, source.Length);
                            list.nodes.Add(new RDLNodePtr(node));
                        }
                        break;

                    case (uint)RDLChunkType.CHUNK_POSITION:
                        if (header.length < 9)
                        {
                            result = false;
                            break;
                        }
                        {
                            byte flags = buffer[data];
                            PositionNode node = new();
                            node.set_pos(read_float(buffer, data + 5), read_float(buffer, data + 1));
                            node.set_rel_h((flags & 1) != 0);
                            node.set_rel_v((flags & 2) != 0);
                            list.nodes.Add(new RDLNodePtr(node));
                        }
                        break;

                    case (uint)RDLChunkType.CHUNK_PARAGRAPH:
                        {
                            ParagraphNode node = new();
                            list.nodes.Add(new RDLNodePtr(node));
                        }
                        break;

                    case (uint)RDLChunkType.CHUNK_STYLE:
                        if (header.length < 2)
                        {
                            result = false;
                            break;
                        }
                        {
                            StyleNode node = new(read_ushort(buffer, data));
                            list.nodes.Add(new RDLNodePtr(node));
                        }
                        break;

                    default:
                        result = false;
                        break;
                }
            }

            uint skip = header.length + ChunkSize;
            chunk += (int)skip;
            size -= skip;
        }
        return result;
    }

    public override void extract_text_from_buffer(ref string text, uint max_length, global::System.ReadOnlySpan<byte> buffer, uint size)
    {
        const uint ChunkSize = RDLChunk.CHUNK_SIZE;
        uint count = 0;
        char[] output = new char[max_length];
        int chunk = 0;
        while (size >= ChunkSize && count < max_length)
        {
            RDLChunk header = RDLChunk.read(buffer, chunk);
            if (header.length > size - ChunkSize)
            {
                break;
            }
            if (header.length != 0)
            {
                switch (header.type)
                {
                    case (uint)RDLChunkType.CHUNK_ATTRIBUTES:
                    case 3:
                    case (uint)RDLChunkType.CHUNK_POSITION:
                    case (uint)RDLChunkType.CHUNK_PARAGRAPH:
                        break;

                    case (uint)RDLChunkType.CHUNK_TEXT:
                        {
                            string source = read_text(buffer, chunk + (int)ChunkSize, (int)(header.length / 2));
                            uint length = (uint)source.Length;
                            if (length > max_length - count - 1)
                            {
                                length = max_length - count - 1;
                            }
                            global::System.MemoryExtensions.AsSpan(source, 0, (int)length).CopyTo(global::System.MemoryExtensions.AsSpan(output, (int)count));
                            count += length;
                        }
                        break;

                    default:
                        break;
                }
            }
            uint skip = header.length + ChunkSize;
            chunk += (int)skip;
            size -= skip;
        }
        text = new string(output, 0, (int)count);
    }
}

public partial class BinaryRDLWriter
{
    public override bool write_buffer(RenderDisplayList list, global::System.Span<byte> buffer, uint size, ref uint written)
    {
        const uint ChunkSize = RDLChunk.CHUNK_SIZE;
        uint offset = 0;
        foreach (RDLNodePtr entry in list.nodes)
        {
            int chunk = (int)offset;
            int data = chunk + (int)ChunkSize;
            RDLNode node = entry.node!;
            TRANode? tra = node.ToTRANode();
            PositionNode? position = node.ToPositionNode();
            TextNode? text = node.ToTextNode();
            RDLRefNode? reference = node.ToRDLRefNode();
            ParagraphNode? paragraph = node.ToParagraphNode();
            StyleNode? style = node.ToStyleNode();
            TextPtrNode? text_ptr = node.ToTextPtrNode();

            RDLChunk header = new() { type = 0, length = 0 };
            if (tra != null)
            {
                header = new() { type = (uint)RDLChunkType.CHUNK_ATTRIBUTES, length = 8 };
            }
            else if (position != null)
            {
                header = new() { type = (uint)RDLChunkType.CHUNK_POSITION, length = 9 };
            }
            else if (text_ptr != null)
            {
                header = new() { type = (uint)RDLChunkType.CHUNK_TEXT, length = ((uint)text_ptr.get_text_length() + 1u) * 2u };
            }
            else if (text != null)
            {
                header = new() { type = (uint)RDLChunkType.CHUNK_TEXT, length = (uint)(text.text.Length + 1) * 2u };
            }
            else if (paragraph != null)
            {
                header = new() { type = (uint)RDLChunkType.CHUNK_PARAGRAPH, length = 0 };
            }
            else if (style != null)
            {
                header = new() { type = (uint)RDLChunkType.CHUNK_STYLE, length = sizeof(ushort) };
            }
            else if (reference != null)
            {
                uint reference_written = 0;
                if (!write_buffer(reference.get_list(), buffer.Slice(chunk), size - offset, ref reference_written))
                {
                    written = offset + reference_written;
                    return false;
                }
                offset += reference_written;
                continue;
            }
            else
            {
                continue;
            }

            if ((ulong)offset + ChunkSize + header.length > size)
            {
                written = offset;
                return false;
            }
            header.write(buffer.Slice(chunk));
            switch (header.type)
            {
                case (uint)RDLChunkType.CHUNK_ATTRIBUTES:
                    global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(data), tra!.attributes.value);
                    global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(data + 4), tra.mask);
                    break;
                case (uint)RDLChunkType.CHUNK_POSITION:
                    buffer[data] = (byte)((position!.is_rel_v() ? 2 : 0) | (position.is_rel_h() ? 1 : 0));
                    global::System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(data + 1), position.get_pos_v());
                    global::System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(data + 5), position.get_pos_h());
                    break;
                case (uint)RDLChunkType.CHUNK_TEXT:
                    if (text_ptr != null)
                    {
                        write_text(buffer.Slice(data), global::System.MemoryExtensions.AsSpan(text_ptr.get_text(), 0, (int)(header.length - 2) / 2));
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(data + (int)header.length - 2), 0);
                    }
                    else
                    {
                        write_text(buffer.Slice(data), text!.text);
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(data + (int)header.length - 2), 0);
                    }
                    break;
                case (uint)RDLChunkType.CHUNK_STYLE:
                    global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(data), style!.get_style_id());
                    break;
            }
            offset += ChunkSize + header.length;
        }
        written = offset;
        return true;
    }
}

public static partial class Globals
{
    public static void InitializeRichText(int height)
    {
        if (initialized)
        {
            ShutdownRichText();
        }
        text_scale = height / TEXT_HEIGHT;
        image_scale = height / IMAGE_HEIGHT;

        int shadow = FloatToInt(text_scale + text_scale);
        DeviceTRC.set_drop_shadow_offset(shadow, shadow);
        initialized = true;
    }

    public static void ReinitializeRichTextFonts()
    {
        for (int i = 0; i < STANDARD_FONT_COUNT; i++)
        {
            DeviceTRC.release_font(i);
            DeviceTRC.static_set_font(i, standard_fonts[i].desc, text_scale);
        }
    }

    public static void SetStandardFont(int index, TextRenderContext.FontDesc desc)
    {
        StandardFont font = standard_fonts[index];
        font.name = desc.name!;
        font.desc.name = font.name;
        font.desc.bold = desc.bold;
        font.desc.italic = desc.italic;
        font.desc.underline = desc.underline;
        font.desc.height = desc.height;
    }

    public static void ShutdownRichText()
    {
        for (int i = 0; i < STANDARD_FONT_COUNT; i++)
        {
            DeviceTRC.release_font(i);
        }
        initialized = false;
    }

    public static void LayoutRichText(TextRenderContext context, RenderDisplayList source, int width, RenderDisplayList dest, int x, int y, bool single_line, out int height, bool wrap)
    {
        List<RDLNode> pieces = [];
        context.push_state();

        int max_width = width;
        TextNode ellipsis = new("...", -1);
        TextRenderAttributes ellipsis_font = new();
        ellipsis_font.value = 0;
        ellipsis_font.flags = ELLIPSIS_FONT;
        TRANode ellipsis_attributes = new(ellipsis_font, 0xFF, 0);

        context.push_state();
        ellipsis_attributes.Execute(context, false);
        VisualSize ellipsis_size = new();
        ellipsis.GetVisualSize(context, ellipsis_size);
        context.pop_state();

        if (single_line && ellipsis_size.width < width)
        {
            width -= ellipsis_size.width;
        }

        RDLNode? node = null;
        TextJustify justify = JUSTIFY_LEFT;
        List<LineItem> line = [];
        int remaining = width;
        int line_y = y;
        Stack<NodeRange> ranges = [];
        ranges.Push(new NodeRange(source));

        while (ranges.Count != 0 || node != null || line.Count != 0)
        {
            bool line_full = false;

            if (node == null && ranges.Count != 0)
            {
                NodeRange range = ranges.Peek();
                if (range.next == range.nodes.Count)
                {
                    ranges.Pop();
                    continue;
                }
                node = range.nodes[range.next++].node!;

                RDLRefNode? reference = node.ToRDLRefNode();
                if (reference != null)
                {
                    ranges.Push(new NodeRange(reference.get_list()));
                    node = null;
                    continue;
                }
                StyleNode? style = node.ToStyleNode();
                if (style != null)
                {
                    ranges.Push(new NodeRange(StyleCollection.get_style(style.get_style_id())));
                    node = null;
                    continue;
                }
            }

            if (node != null)
            {
                ParagraphNode? paragraph = node.ToParagraphNode();
                JustifyNode? justify_node = node.ToJustifyNode();
                if (paragraph != null)
                {
                    node.Execute(context, false);
                    VisualSize size = new();
                    node.GetVisualSize(context, size);
                    line.Add(new LineItem { size = size, node = node, paragraph = true });
                    node = null;
                }
                else if (justify_node != null)
                {
                    justify = justify_node.get_justify();
                    node.Execute(context, false);
                    node = null;
                    continue;
                }
                else
                {
                    VisualSize size = new();
                    node.GetVisualSize(context, size);
                    if (size.width <= remaining)
                    {
                        node.Execute(context, false);
                        line.Add(new LineItem { size = size, node = node, paragraph = false });
                        remaining -= size.width;
                        node = null;
                        continue;
                    }

                    RDLNode? first = null;
                    RDLNode? second = null;
                    if (!single_line && wrap && node.SplitAtSize(context, remaining, 0, ref first, ref second))
                    {
                        pieces.Add(first);
                        pieces.Add(second);
                        first!.GetVisualSize(context, size);
                        line.Add(new LineItem { size = size, node = first, paragraph = false });
                        node = second;
                    }
                    else if (!single_line && remaining != width && wrap)
                    {
                    }
                    else if (node.SplitAtSize(context, remaining, 1, ref first, ref second))
                    {
                        pieces.Add(first);
                        pieces.Add(second);
                        first!.GetVisualSize(context, size);
                        line.Add(new LineItem { size = size, node = first, paragraph = false });
                        node = second;
                    }
                    else
                    {
                        if (!single_line)
                        {
                            line.Add(new LineItem { size = size, node = node, paragraph = false });
                        }
                        node = null;
                    }
                    line_full = true;
                }
            }

            if (single_line && line_full)
            {
                if (ellipsis_size.width >= max_width)
                {
                    line.Clear();
                }
                line.Add(new LineItem { size = new VisualSize(), node = ellipsis_attributes, paragraph = false });
                line.Add(new LineItem { size = ellipsis_size, node = ellipsis, paragraph = false });
            }

            int above = 0;
            int below = 0;
            int line_width = 0;
            foreach (LineItem item in line)
            {
                if (item.size.height - item.size.ascent > below)
                {
                    below = item.size.height - item.size.ascent;
                }
                if (item.size.ascent > above)
                {
                    above = item.size.ascent;
                }
                line_width += item.size.width;
            }

            int pos_x = x;
            switch (justify)
            {
                case JUSTIFY_LEFT:
                    pos_x = x;
                    break;
                case JUSTIFY_CENTER:
                    pos_x = x + (max_width - line_width) / 2;
                    break;
                case JUSTIFY_RIGHT:
                    pos_x = x + max_width - line_width;
                    break;
            }

            foreach (LineItem item in line)
            {
                if (!item.paragraph)
                {
                    if (item.size.width > 0)
                    {
                        PositionNode position = new();
                        position.set_pos_v((float)(line_y + above - item.size.ascent));
                        position.set_rel_v(false);
                        position.set_pos_h((float)pos_x);
                        position.set_rel_h(false);
                        dest.nodes.Add(new RDLNodePtr(position));
                    }
                    dest.nodes.Add(new RDLNodePtr(item.node!));
                }
                pos_x += item.size.width;
            }

            line_y += above + below;
            line.Clear();
            remaining = width;
            if (single_line)
            {
                break;
            }
        }

        foreach (RDLNode piece in pieces)
        {
            piece.Delete();
        }
        context.pop_state();

        height = line_y - y;
    }

    public static int lex_compare(RenderDisplayList first, RenderDisplayList second, bool case_sensitive)
    {
        int it_first = 0;
        int it_second = 0;
        string? text_first = null;
        int at_first = 0;
        int length_first = 0;
        string? text_second = null;
        int at_second = 0;
        int length_second = 0;

        for (;;)
        {
            for (; text_first == null && it_first < first.nodes.Count; ++it_first)
            {
                RDLNode node = first.nodes[it_first].node!;
                TextNode? text_node = node.ToTextNode();
                TextPtrNode? text_ptr_node = node.ToTextPtrNode();
                if (text_node != null)
                {
                    length_first = text_node.text.Length;
                    if (length_first != 0)
                    {
                        text_first = text_node.text;
                        at_first = 0;
                    }
                }
                else if (text_ptr_node != null)
                {
                    text_first = text_ptr_node.get_text();
                    at_first = 0;
                    length_first = text_ptr_node.get_text_length();
                }
            }
            while (text_second == null && it_second < second.nodes.Count)
            {
                RDLNode node = second.nodes[it_second].node!;
                TextNode? text_node = node.ToTextNode();
                TextPtrNode? text_ptr_node = node.ToTextPtrNode();
                if (text_node != null)
                {
                    length_second = text_node.text.Length;
                    if (length_second != 0)
                    {
                        text_second = text_node.text;
                        at_second = 0;
                        break;
                    }
                }
                else if (text_ptr_node != null)
                {
                    text_second = text_ptr_node.get_text();
                    at_second = 0;
                    length_second = text_ptr_node.get_text_length();
                    break;
                }
                ++it_second;
            }

            if (text_second == null)
            {
                return text_first != null ? 1 : 0;
            }
            if (text_first == null)
            {
                return -1;
            }
            while (length_first > 0 && length_second > 0)
            {
                int difference = case_sensitive ? text_first[at_first] - text_second[at_second]
                    : AsciiLower(text_first[at_first]) - AsciiLower(text_second[at_second]);
                if (difference != 0)
                {
                    return difference;
                }
                at_first++;
                at_second++;
                length_first--;
                length_second--;
            }
            if (length_first <= 0)
            {
                text_first = null;
                length_first = 0;
            }
            if (length_second <= 0)
            {
                text_second = null;
                length_second = 0;
            }
        }
    }
}

internal static partial class RichDisplayList_cpp
{
    internal static int AsciiLower(char c) => char.IsAsciiLetterUpper(c) ? c + 32 : c;

    internal const string UNICODE_FACE = "Arial Unicode MS";
    internal const string DISPLAY_FACE = "Vibrocentric";

    public partial class StandardFont
    {
        public StandardFont(string? face, int height)
        {
            name = face!;
            desc.name = name;
            desc.height = height;
            desc.bold = false;
            desc.italic = false;
            desc.underline = false;
        }

        public TextRenderContext.FontDesc desc = new();
        public string name = "";
    }

    internal const int STANDARD_FONT_COUNT = 32;
    internal static StandardFont[] standard_fonts =
    [
        new(UNICODE_FACE, 22), new(UNICODE_FACE, 26), new(DISPLAY_FACE, 16), new(DISPLAY_FACE, 18),
        new(UNICODE_FACE, 22), new(UNICODE_FACE, 26), new(DISPLAY_FACE, 16), new(DISPLAY_FACE, 18),
        new(UNICODE_FACE, 22), new(UNICODE_FACE, 26), new(DISPLAY_FACE, 16), new(DISPLAY_FACE, 18),
        new(UNICODE_FACE, 22), new(UNICODE_FACE, 26), new(DISPLAY_FACE, 16), new(DISPLAY_FACE, 18),
        new(UNICODE_FACE, 22), new(UNICODE_FACE, 26), new(DISPLAY_FACE, 16), new(DISPLAY_FACE, 18),
        new(UNICODE_FACE, 22), new(UNICODE_FACE, 26), new(DISPLAY_FACE, 16), new(DISPLAY_FACE, 18),
        new(UNICODE_FACE, 22), new(UNICODE_FACE, 26), new(DISPLAY_FACE, 16), new(DISPLAY_FACE, 18),
        new(UNICODE_FACE, 22), new(UNICODE_FACE, 26), new(DISPLAY_FACE, 16), new(DISPLAY_FACE, 18),
    ];
    internal static readonly TextRenderContext.FontDesc[] FONT_STYLES =
    [
        new() { name = "", height = 0, bold = false, italic = false, underline = false },
        new() { name = "", height = 0, bold = true, italic = false, underline = false },
        new() { name = "", height = 0, bold = false, italic = true, underline = false },
        new() { name = "", height = 0, bold = true, italic = true, underline = false },
        new() { name = "", height = 0, bold = false, italic = false, underline = true },
        new() { name = "", height = 0, bold = true, italic = false, underline = true },
        new() { name = "", height = 0, bold = false, italic = true, underline = true },
        new() { name = "", height = 0, bold = true, italic = true, underline = true },
    ];
    internal static readonly TextRenderAttributes INITIAL_ATTRIBUTES = new(0, 0xFFFFFF);
    internal static bool initialized = false;
    internal static float text_scale = 1.0f;
    internal static float image_scale = 1.0f;
    internal const float TEXT_HEIGHT = 768.0f;
    internal const float IMAGE_HEIGHT = 600.0f;
    internal const byte ELLIPSIS_FONT = 0x10;

    public partial class SelectedFont
    {
        public SelectedFont(nint dc, nint font)
        {
            this.dc = dc;
            old = global::Liberty.Platform.Gdi.SelectObject(dc, font);
        }

        protected virtual void Destruct()
        {
            global::Liberty.Platform.Gdi.SelectObject(dc, old);
        }

        public void Delete() => Destruct();

        private nint dc;
        private nint old;
    }

    internal static bool split_text(string? text, int length, TextRenderContext context, int width, uint flags, ref RDLNode? first, ref RDLNode? second)
    {
        int fit = 0;
        context.get_text_fit(text, width, ref fit, length);
        if (fit < length)
        {
            if ((flags & 1) == 0)
            {
                while (fit > 0 && !char.IsWhiteSpace(text![fit - 1]))
                {
                    fit--;
                }
            }
            if (fit != 0)
            {
                first = new TextNode(text!, fit);
                second = new TextNode(text!.Substring(fit), length - fit);
                return true;
            }
        }
        second = null;
        first = null;
        return false;
    }

    public partial class LineItem
    {
        public VisualSize size = new();
        public RDLNode? node;
        public bool paragraph;
    }

    public partial class NodeRange
    {
        public NodeRange(RenderDisplayList list)
        {
            nodes = list.nodes;
        }

        public List<RDLNodePtr> nodes;
        public int next;
    }

    public partial struct RDLChunk
    {
        public const int CHUNK_SIZE = 8;

        public uint type;
        public uint length;

        public static RDLChunk read(global::System.ReadOnlySpan<byte> buffer, int offset)
        {
            return new RDLChunk { type = read_uint(buffer, offset), length = read_uint(buffer, offset + 4) };
        }

        public readonly void write(global::System.Span<byte> buffer)
        {
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer, type);
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(4), length);
        }
    }

    public enum RDLChunkType : uint
    {
        CHUNK_ATTRIBUTES = 1,
        CHUNK_TEXT = 2,
        CHUNK_POSITION = 4,
        CHUNK_PARAGRAPH = 5,
        CHUNK_STYLE = 6,
    }

    private static global::System.ReadOnlySpan<byte> read_bytes(global::System.ReadOnlySpan<byte> buffer, int offset, int size)
    {
        if (offset + size <= buffer.Length)
        {
            return buffer.Slice(offset, size);
        }
        byte[] value = new byte[size];
        int available = global::System.Math.Min(size, buffer.Length - offset);
        if (available > 0)
        {
            buffer.Slice(offset, available).CopyTo(value);
        }
        return value;
    }

    internal static uint read_uint(global::System.ReadOnlySpan<byte> buffer, int offset)
    {
        return global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(read_bytes(buffer, offset, 4));
    }

    internal static ushort read_ushort(global::System.ReadOnlySpan<byte> buffer, int offset)
    {
        return global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(read_bytes(buffer, offset, 2));
    }

    internal static float read_float(global::System.ReadOnlySpan<byte> buffer, int offset)
    {
        return global::System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(read_bytes(buffer, offset, 4));
    }

    internal static string read_text(global::System.ReadOnlySpan<byte> buffer, int offset, int units)
    {
        char[] text = new char[units];
        int count = 0;
        while (count < units)
        {
            char unit = (char)global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(offset + count * 2, 2));
            if (unit == '\0')
            {
                break;
            }
            text[count++] = unit;
        }
        return new string(text, 0, count);
    }

    internal static void write_text(global::System.Span<byte> buffer, global::System.ReadOnlySpan<char> text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(i * 2, 2), text[i]);
        }
    }
}
