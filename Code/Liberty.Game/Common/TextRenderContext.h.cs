
namespace Liberty.Game.Common;

public partial class VisualSize
{
    public int width = 0;
    public int height = 0;
    public int ascent = 0;
    public int descent = 0;
}

public abstract partial class TextRenderContext
{
    public partial class FontDesc : IClone<FontDesc>
    {
        public string? name;
        public int height;
        public bool bold;
        public bool italic;
        public bool underline;

        public FontDesc Clone()
        {
            TextRenderContext.FontDesc copy = new();
            copy.name = name;
            copy.height = height;
            copy.bold = bold;
            copy.italic = italic;
            copy.underline = underline;
            return copy;
        }

        public void CopyFrom(FontDesc other)
        {
            name = other.name;
            height = other.height;
            bold = other.bold;
            italic = other.italic;
            underline = other.underline;
        }
    }

    public partial class Image
    {
        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public float width;
        public float height;
    }

    public partial class State
    {
        public TextRenderAttributes attributes = new();
        public int posV;
        public int posH;
        public global::Liberty.Platform.Interop.Rect clip;
    }

    public abstract int get_cell_width();

    public abstract int get_cell_height();

    public abstract void get_text_visual_size(string? text, VisualSize size, int length);

    public abstract void get_font_metrics(ref int ascent, ref int descent);

    public abstract void get_text_fit(string? text, int width, ref int fit, ref int extents, VisualSize size, int length);

    public abstract void execute_text(string? text, bool render, int length);

    public abstract void execute_image(TextRenderContext.Image? image, bool render);

    public abstract void set_clip_rect(in global::Liberty.Platform.Interop.Rect rect);

    public abstract void get_clip_rect(ref global::Liberty.Platform.Interop.Rect rect);

    public abstract TextRenderContext.Image? create_image(string? file_name);

    public abstract void destroy_image(TextRenderContext.Image? image);

    public void set_pos(int h, int v)
    {
        set_pos_v(v);
        set_pos_h(h);
    }

    public void set_origin(int h, int v)
    {
        set_origin_v(v);
        set_origin_h(h);
    }

    public StdList<TextRenderContext.State> states = new(() => new TextRenderContext.State());
    public StdList<TextRenderAttributes> defaultStack = new(() => new TextRenderAttributes());
    public TextRenderAttributes currentAttributes = new();
    public TextRenderAttributes defaultAttributes = new();
    public int posV;
    public int posH;
    public int originV;
    public int originH;
}
