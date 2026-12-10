
namespace Liberty.Client;

public partial struct TextSize
{
    public TextSize()
    {
    }

    public TextSize(uint width, uint height)
    {
        this.width = width;
        this.height = height;
    }

    public uint width = 0;
    public uint height = 0;
}

public partial struct ScreenPoint
{
    public float x;
    public float y;
}

public static partial class Font
{
    public abstract partial class String
    {
        public abstract int AddRef();

        public abstract int Release();

        public abstract void set_font(IFont? font);

        public abstract IFont? get_font();

        public abstract string? get_text();

        public abstract void set_text(string? text);

        public abstract TextSize get_size();

        public abstract void set_shadow_color(in RGBA color);

        public abstract void set_shadow(bool shadow);

        public abstract void draw(global::System.ReadOnlySpan<float> pos, float left, float right);
    }

    public abstract partial class NumberString : Font.String
    {
        public abstract void print_float(float value, int decimals, sbyte suffix);

        public abstract void print_int(int value, sbyte suffix);

        public abstract void print(string? format, params object?[] args);
    }
}

public abstract partial class IFont
{
    public abstract string? get_name();

    public abstract string? get_nickname();

    public abstract float get_fixed_height();

    public abstract nint get_hfont();

    public abstract global::Liberty.Platform.Gdi.LOGFONT? get_logfont();

    public abstract float get_char_width(char c);

    public abstract int get_height();

    public abstract int get_pixel_height();

    public abstract TextSize get_size(string? text, int length);

    public abstract int count_fit(uint width, string? text, int length);

    public abstract int get_widths(string? text, int length, global::System.Span<int> widths);
}

public partial class TextBlock
{
    public partial class Line : IClone<Line>
    {
        public Line()
        {
            str = null;
            number = false;
        }

        public Line(Font.String? str, bool number = false)
        {
            this.str = str;
            this.number = number;
            if (str != null)
                str.AddRef();
        }

        protected virtual void Destruct()
        {
            if (str != null)
                str.Release();
        }

        public void Delete() => Destruct();

        public Font.String? str;
        public bool number;

        public Line Clone()
        {
            Line copy = new();
            copy.str = str;
            copy.number = number;
            if (copy.str != null)
                copy.str.AddRef();
            return copy;
        }

        public void CopyFrom(Line other)
        {
            if (other.str != null)
                other.str.AddRef();
            if (str != null)
                str.Release();
            str = other.str;
            number = other.number;
        }
    }

    protected virtual void Destruct()
    {
        clear();
    }

    public void Delete() => Destruct();

    public void set_max_width(uint width)
    {
        if (width != max_width)
        {
            max_width = width;
            stamp = 0;
        }
    }

    public void set_wrap(bool value)
    {
        if (wrap != value)
        {
            wrap = value;
            stamp = 0;
        }
    }

    public void set_font(IFont? f)
    {
        if (font != f)
        {
            font = f;
            foreach (TextBlock.Line line in lines)
                line.str!.set_font(font);
            stamp = 0;
        }
    }

    public WString text = new();
    public uint max_lines;
    public StdVector<TextBlock.Line> lines = new(() => new TextBlock.Line());
    public IFont? font;
    public TextSize size = new();
    public int stamp;
    public uint max_width;
    public bool wrap;

    public void Zero()
    {
        text.str = null;
        text.size = 0;
        max_lines = 0;
        lines.clear();
        font = null;
        size = new TextSize(0, 0);
        stamp = 0;
        max_width = 0;
        wrap = false;
    }
}

public partial class TextBox
{
    public const int ALIGN_NEAR = 0;
    public const int ALIGN_CENTER = 1;
    public const int ALIGN_FAR = 2;

    public float x;
    public float y;
    public float w;
    public float h;
    public int halign;
    public int valign;
}
