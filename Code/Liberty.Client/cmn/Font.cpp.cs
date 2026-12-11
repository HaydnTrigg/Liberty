
using System.Collections.Generic;
using System;
using System.Text;
namespace Liberty.Client;
using static Liberty.Client.Font_cpp;

public partial class TextBox
{
    public void draw(Font.String? str, float left, float right)
    {
        TextSize size = str!.get_size();
        global::System.Span<float> pos = stackalloc float[2];
        switch (halign)
        {
            case ALIGN_CENTER:
                pos[0] = (w - size.width) * 0.5f + x;
                break;

            case ALIGN_FAR:
                pos[0] = w + x - size.width;
                break;

            default:
                pos[0] = x;
                break;
        }

        switch (valign)
        {
            case ALIGN_CENTER:
                pos[1] = (h - size.height) * 0.5f + y;
                break;

            case ALIGN_FAR:
                pos[1] = h + y - size.height;
                break;

            default:
                pos[1] = y;
                break;
        }

        str.draw(pos, left, right);
    }

    public void draw(TextBlock? text, float left, float right)
    {
        if (text == null)
        {
            return;
        }

        float x0 = x;
        float y0 = y;
        text.set_max_width((uint)FloatToInt(w));
        if (text.stamp != generation)
        {
            text.layout();
        }

        uint count = (uint)text.lines.Count;
        for (uint i = 0; i < count; i++)
        {
            Font.String? str = text.lines[(int)i].str;
            if (str != null)
            {
                TextSize size = str.get_size();
                x = x0;
                y = i * size.height + y0;
                draw(str, left, right);
            }
        }
    }
}

public partial class TextBlock
{
    public TextBlock()
    {
        max_lines = 0x7FFF;
        font = null;
        stamp = 0;
        max_width = 0x7FFF;
        wrap = false;
    }

    public void clear()
    {
        text.destroy();
        foreach (TextBlock.Line line in lines)
        {
            line.Delete();
        }

        lines.Clear();
        stamp = 0;
    }

    public TextSize get_size()
    {
        if (stamp != generation)
        {
            layout();
        }

        return size;
    }

    public int get_line_count()
    {
        if (stamp != generation)
        {
            layout();
        }

        return lines.Count;
    }

    public void set_size(float size, float distance)
    {
        float d = global::System.MathF.Abs(distance);
        if (d < 0.001f)
        {
            d = 1.0f;
        }

        float width = interfaceCamera.hpc / interfaceCamera.znear * (interfaceCamera.znear / d) * size;
        set_max_width((uint)DoubleToInt(global::System.Math.Floor(width + 0.5)));
    }

    public Font.String? get_line(uint index, bool number)
    {
        Font.String? str = null;
        if (index < (uint)lines.Count)
        {
            if (lines[(int)index].number == number)
            {
                str = lines[(int)index].str;
            }
            else
            {
                lines[(int)index].str!.Release();
                lines[(int)index].str = null;
            }
        }

        if (str == null)
        {
            if (number)
            {
                str = new FontNumberString();
            }
            else
            {
                str = new FontString();
            }

            str.set_font(font);
        }

        if (index < (uint)lines.Count)
        {
            lines[(int)index].str = str;
            lines[(int)index].number = number;
        }
        else
        {
            lines.Add(new TextBlock.Line(str, number));
            str.Release();
        }

        return str;
    }

    public void measure()
    {
        size.width = 0;
        size.height = 0;
        foreach (TextBlock.Line line in lines)
        {
            TextSize s = line.str!.get_size();
            if (s.width > size.width)
            {
                size.width = s.width;
            }

            size.height += s.height;
        }
    }

    public void layout()
    {
        stamp = generation;
        if (text.str == null || text.str.Length == 0 || font == null)
        {
            return;
        }

        int count = 0;
        if (wrap)
        {
            WString[] split = new WString[MAX_LAYOUT_LINES];
            for (int i = 0; i < split.Length; i++)
            {
                split[i] = new WString();
            }
            int max = max_lines < MAX_LAYOUT_LINES ? (int)max_lines : (int)MAX_LAYOUT_LINES;
            WrapText(font, text.str, (float)max_width, split, ref count, max);
            for (int i = 0; i < count; i++)
            {
                Font.String? str = get_line((uint)i, false);
                string s = split[i].str!;
                for (int n = s.Length; n > 1;)
                {
                    if (s[--n] != ' ')
                    {
                        break;
                    }

                    s = s.Substring(0, n);
                }

                split[i].str = s;
                str!.set_text(split[i].ToString());
            }
        }
        else
        {
            if (font.count_fit(max_width, text.str, -1) > 0)
            {
                count = 1;
                get_line(0, false)!.set_text(text.str);
            }
        }

        for (int i = count; i < lines.Count; i++)
        {
            lines[i].Delete();
        }

        lines.RemoveRange(count, lines.Count - count);
        measure();
    }

    public void set_text(string? s)
    {
        if (text.NotEqual(s))
        {
            if (!text.empty())
            {
                clear();
            }

            text.assign(s);
            stamp = 0;
        }
    }

    public void set_number(string? s)
    {
        if (!text.empty())
        {
            clear();
        }

        ((Font.NumberString)get_line(0, true)!).print(s);
        measure();
    }
}

public static partial class Font
{
    public static Font.String? CreateString()
    {
        return new FontString();
    }

    public static ScreenPoint SizeToScreen(float w, float h, float distance)
    {
        float d = global::System.MathF.Abs(distance);
        if (d < 0.001f)
        {
            d = 1.0f;
        }

        float scale = interfaceCamera.znear / d;
        ScreenPoint size = default;
        size.x = interfaceCamera.hpc / interfaceCamera.znear * scale * w;
        size.y = -(interfaceCamera.vpc / interfaceCamera.znear * scale * h);
        return size;
    }

    public static ScreenPoint ToScreen(in Vector point)
    {
        ScreenPoint screen = default;
        float z = 0.0f;
        if (!interfaceCamera.PointToScreen(ref screen.x, ref screen.y, ref z, point))
        {
            screen.x = 0;
            screen.y = 0;
        }

        return screen;
    }

    public static void SetColor(in RGBA color)
    {
        textColor = color;
    }

    public static IFont? FindFont(string? nickname)
    {
        foreach (FontImp font in fonts)
        {
            if (string.Equals(font.get_nickname(), nickname, StringComparison.OrdinalIgnoreCase))
            {
                return font;
            }
        }

        return null;
    }
}

public static partial class Globals
{
    public static void Font_ReadFile(string? file, global::Liberty.Files.FileSystems.FileSystem? fs)
    {
        string path = "";
        GetFileSysPath(ref path, file, fs);

        INI_Reader ini = new INI_Reader();
        if (!ini.open(path))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("TrueType"))
            {
                continue;
            }

            string nickname = "";
            string font = "";
            float fixedHeight = 0.0f;
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    nickname = ini.get_value_string() ?? "";
                }
                else if (ini.is_value("font"))
                {
                    font = ini.get_value_string(0) ?? "";
                }
                else if (ini.is_value("fixed_height"))
                {
                    fixedHeight = ini.get_value_float(0);
                }
            }

            FontImp f = new();
            fonts.Add(f);
            f.set_nickname(nickname);

            FontDesc desc = new FontDesc();
            desc.face = font;
            desc.height = fixedHeight;
            if (!f.init(desc))
            {
                GameLog.Error($"Lancer/cmn/Font.cpp(1921) : *** ERROR: failed to create FONT font {nickname}");
            }
        }
    }

    public static void Font_Shutdown()
    {
        bitmap.release();
        foreach (FontImp font in fonts)
        {
            font.Delete();
        }

        fonts.Clear();
        pool.clear();
        ResetEntries();
        QuadCache.Clear();
    }

    public static void Font_Flush()
    {
        glPushProjection();
        glOrthoScreen();

        uint magFilter, minFilter;
        RenderHost.Pipeline.GetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, out magFilter);
        RenderHost.Pipeline.GetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, out minFilter);
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, global::Liberty.Graphics.D3D8Values.FilterPoint);
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, global::Liberty.Graphics.D3D8Values.FilterPoint);

        ScopedRenderState zfunc = new ScopedRenderState(RenderHost.Pipeline, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        ScopedRenderState zwrite = new ScopedRenderState(RenderHost.Pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0);
        QuadCache.Flush(RenderHost.Pipeline, fontGroup);
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, magFilter);
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, minFilter);
        glPopProjection();

        zwrite.Delete();
        zfunc.Delete();
    }

    public static void Font_Reset()
    {
        if (++generation == 0)
        {
            generation = 1;
        }

        ResetEntries();
        bitmap.release();
        bitmap.init();
    }

    public static void CensusFonts(CensusWriter census)
    {
        census.section("client.font");
        int index = 0;
        foreach (FontImp font in fonts)
        {
            using CensusScope scope = new(census, $"font[{index++}]");
            census.text("nickname", font.nickname);
            census.text("name", font.name);
            census.text("face", font.face);
            census.real("fixed_height", font.height);
        }
        using CensusScope scope1 = new(census, "font");
        census.integer("count", index);
    }
}

internal static partial class Font_cpp
{
    internal const string NUMBER_CHARS = "-.0123456789MK%/";
    internal const int NUMBER_CHAR_COUNT = 17;
    internal const uint BITMAP_SIZE = 256;
    internal static readonly RGBA SHADOW_COLOR = new(8, 8, 8, 255);
    internal const uint MAX_LAYOUT_LINES = 1024;
    internal static int generation = 1;
    internal static RGBA textColor = new();
    internal static QuadGroup fontGroup = new("font");

    internal static uint QuadColor(in RGBA color)
    {
        return (uint)(textColor.a << 24 | color.r << 16 | color.g << 8 | color.b);
    }

    internal static uint NextPow2(uint n)
    {
        if ((n & (n - 1)) == 0)
        {
            return n;
        }

        uint i = n > 64 ? 128u : 1u;
        while (i < n)
        {
            i <<= 1;
        }

        return i;
    }

    public partial class FontBitmap
    {
        public void init()
        {
            width = BITMAP_SIZE;
            height = BITMAP_SIZE;
            bits = new ushort[width * height];
            bmi = default;
            bmi.bmiHeader.biSize = (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<global::Liberty.Platform.Gdi.BITMAPINFOHEADER>();
            bmi.bmiHeader.biBitCount = 16;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biCompression = 0;
            bmi.bmiHeader.biSizeImage = width * height * sizeof(ushort);
            bmi.bmiHeader.biWidth = (int)width;
            bmi.bmiHeader.biHeight = -(int)height;

            nint dc = global::Liberty.Platform.Gdi.GetDC(0);
            hdc = global::Liberty.Platform.Gdi.CreateCompatibleDC(dc);
            hbm = global::Liberty.Platform.Gdi.CreateCompatibleBitmap(dc, (int)width, (int)height);
            global::Liberty.Platform.Gdi.GetDIBits(hdc, hbm, 0, 1, ref bmi, 0);
            global::Liberty.Platform.Gdi.ReleaseDC(0, dc);

            old = global::Liberty.Platform.Gdi.SelectObject(hdc, hbm);
            global::Liberty.Platform.Gdi.SetTextAlign(hdc, 0 | 0);
            global::Liberty.Platform.Gdi.SetBkColor(hdc, 0x000000);
            global::Liberty.Platform.Gdi.SetBkMode(hdc, 1);
            global::Liberty.Platform.Gdi.SetTextColor(hdc, 0xFFFFFF);
        }

        public void release()
        {
            bits = null;
            bmi = default;
            global::Liberty.Platform.Gdi.SelectObject(hdc, old);
            global::Liberty.Platform.Gdi.DeleteObject(hbm);
            global::Liberty.Platform.Gdi.DeleteDC(hdc);
        }

        public nint hbm;
        public nint old;
        public ushort[]? bits;
        public global::Liberty.Platform.Gdi.BITMAPINFO bmi;
        public nint hdc;
        public uint width;
        public uint height;
    }

    internal static FontBitmap bitmap = new();

    public partial class FontTexture
    {
        public uint total_width()
        {
            uint total = 0;
            for (FontTexture? t = this; t != null; t = t.next)
            {
                total += t.width;
            }

            return total;
        }

        public uint total_height()
        {
            uint total = 0;
            for (FontTexture? t = this; t != null; t = t.below)
            {
                total += t.height;
            }

            return total;
        }

        public uint handle = 0;
        public uint width = 0;
        public uint height = 0;
        public uint text_height = 0;
        public uint x = 0;
        public uint y = 0;
        public uint used_width = 0;
        public uint used_height = 0;
        internal FontTexture? next;
        internal FontTexture? below;
    }

    public partial class FontTexturePool
    {
        internal FontTexture? get(uint width, uint height)
        {
            for (int i = 0; i < free.Count; i++)
            {
                FontTexture t1 = free[i];
                if (t1.width >= width && t1.height >= height)
                {
                    free.RemoveAt(i);
                    return t1;
                }
            }

            FontTexture t = new FontTexture();
            PixelFormatID pf = new PixelFormatID(16, 5, 5, 5, 1);
            t.width = NextPow2(width);
            t.height = NextPow2(height);
            if (RenderHost.Pipeline.CreateTexture((int)t.width, (int)t.height, pf.pf, 1, out t.handle) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                GameLog.Warning("Lancer/cmn/Font.cpp(217) : *** WARNING: FontString - failed to create texture");
                return null;
            }

            return t;
        }

        internal void release(FontTexture? list)
        {
            FontTexture? row = list;
            while (row != null)
            {
                FontTexture? t = row;
                row = row.below;
                while (t != null)
                {
                    FontTexture p = t;
                    t = t.next;
                    p.below = null;
                    p.next = null;
                    free.Add(p);
                }
            }
        }

        public void clear()
        {
            foreach (FontTexture t in free)
            {
                if (RenderHost.Started)
                {
                    RenderHost.Pipeline.DestroyTexture(t.handle);
                }
            }

            free.Clear();
        }

        internal List<FontTexture> free = [];
    }

    internal static FontTexturePool pool = new();

    public partial class ScopedSelectObject : global::System.IDisposable
    {
        public ScopedSelectObject(nint hdc, nint @object)
        {
            this.hdc = hdc;
            old = global::Liberty.Platform.Gdi.SelectObject(hdc, @object);
        }

        protected virtual void Destruct()
        {
            global::Liberty.Platform.Gdi.SelectObject(hdc, old);
        }

        public void Delete() => Destruct();

        public void Dispose() => Delete();

        public nint hdc;
        public nint old;
    }

    public partial class FontString : Font.String
    {
        public FontString()
        {
            set_shadow_color(SHADOW_COLOR);
        }

        protected virtual void Destruct()
        {
            release_textures();
            text.destroy();
        }

        public void Delete() => Destruct();

        public override void AddRef()
        {
            ++refs;
        }

        public override void Release()
        {
            int result = --refs;
            if (result <= 0)
            {
                Delete();
            }
        }

        public override void set_font(IFont? f)
        {
            if (font != f)
            {
                release_textures();
                stamp = 0;
                font = f;
            }
        }

        public override IFont? get_font()
        {
            return font;
        }

        public override string? get_text()
        {
            return text.str;
        }

        public override void set_text(string? s)
        {
            if (text.NotEqual(s))
            {
                release_textures();
                text.assign(s);
                stamp = 0;
            }
        }

        public override TextSize get_size()
        {
            if (stamp != generation)
            {
                stamp = generation;
                if (font != null)
                {
                    TextSize s = font.get_size(text.str, -1);
                    if (s.width != size.width || s.height != size.height)
                    {
                        release_textures();
                        size = s;
                    }
                }
            }

            return size;
        }

        public override void set_shadow_color(in RGBA color)
        {
            shadow_color = color;
            set_shadow(true);
        }

        public override void set_shadow(bool on)
        {
            shadow = on;
        }

        public void release_textures()
        {
            if (textures != null)
            {
                pool.release(textures);
                textures = null;
            }
        }

        internal FontTexture? get_textures(bool exact)
        {
            if (stamp != generation)
            {
                release_textures();
            }

            if (textures == null)
            {
                render(exact);
            }

            return textures;
        }

        public bool textures_hold(in TextSize grid, uint height)
        {
            if (textures == null)
            {
                return false;
            }

            if (textures.total_width() < grid.width || textures.total_height() < grid.height)
            {
                release_textures();
            }
            else if (textures.text_height == height)
            {
                return true;
            }

            return false;
        }

        public WString text = new();
        public IFont? font;
        public int refs = 1;
        internal FontTexture? textures;
        public TextSize size = new();
        public int stamp = 0;
        public RGBA shadow_color = new();
        public bool shadow = false;
    }

    public partial class FontEntry
    {
        public FontEntry(IFont? font)
        {
            this.font = font;
        }

        protected virtual void Destruct()
        {
            reset();
        }

        public void Delete() => Destruct();

        public int Release()
        {
            int result = --refs;
            if (result <= 0)
            {
                Delete();
            }

            return result;
        }

        public int get_width(int c)
        {
            update();
            return widths[c];
        }

        public ref readonly QuadRect get_uv(int c)
        {
            update();
            return ref uv[c];
        }

        public void reset()
        {
            if (@string != null)
            {
                @string.Release();
                @string = null;
            }

            stamp = 0;
        }

        internal FontString? @string;
        public int stamp = 0;
        public int[] widths = new int[18];
        public QuadRect[] uv = new QuadRect[17];
        public IFont? font;
        public int refs = 1;
    }

    public partial class FontNumberString : Font.NumberString
    {
        public FontNumberString()
        {
            set_shadow_color(SHADOW_COLOR);
        }

        protected virtual void Destruct()
        {
            if (entry != null)
            {
                release_entry();
            }
        }

        public void Delete() => Destruct();

        public override void AddRef()
        {
            ++refs;
        }

        public override void Release()
        {
            int result = --refs;
            if (result <= 0)
            {
                Delete();
            }
        }

        public override void set_font(IFont? f)
        {
            if (font != f)
            {
                font = f;
                if (entry != null)
                {
                    release_entry();
                }

                stamp = 0;
            }
        }

        public override IFont? get_font()
        {
            return font;
        }

        public override string? get_text()
        {
            return "";
        }

        public override void set_text(string? text)
        {
        }

        public override void set_shadow_color(in RGBA color)
        {
            shadow_color = color;
            set_shadow(true);
        }

        public override void set_shadow(bool on)
        {
            shadow = on;
        }

        public List<byte> chars = [];
        public IFont? font;
        public int refs = 1;
        public RGBA shadow_color = new();
        public bool shadow = false;
        public int stamp = 0;
        public TextSize size = new();
        internal FontEntry? entry;
    }

    internal static WString numberText = new("-.0123456789MK%/");
    internal static Dictionary<IFont, FontEntry> entries = [];

    internal static FontEntry? GetEntry(IFont? font)
    {
        if (font == null)
        {
            return null;
        }

        if (entries.TryGetValue(font, out FontEntry? entry))
        {
            entry.refs++;
        }
        else
        {
            entry = new FontEntry(font);
            entries.Add(font, entry);
        }

        return entry;
    }

    internal static void ResetEntries()
    {
        foreach (FontEntry entry in entries.Values)
        {
            entry.reset();
        }
    }

    public partial class FontDesc
    {
        public string? face;
        public float height = 0.0f;
        public bool bold = false;
        public bool italic = false;
        public bool underline = false;
    }

    public partial class FontImp : IFont
    {
        protected virtual void Destruct()
        {
            release();
        }

        public void Delete() => Destruct();

        public override string? get_nickname()
        {
            return nickname;
        }

        public override float get_fixed_height()
        {
            return height;
        }

        public override nint get_hfont()
        {
            validate();
            return hfont;
        }

        public override int get_height()
        {
            validate();
            if (hfont != 0)
            {
                return metrics.tmHeight;
            }

            return get_pixel_height();
        }

        public override int get_pixel_height()
        {
            return pixel_height;
        }

        public void release()
        {
            hfont = 0;
            hdc = 0;
            stamp = 0;
        }

        public void set_nickname(string? s)
        {
            if (name.Length == 0)
            {
                name = s ?? "";
            }

            nickname = s ?? "";
        }

        public void char_width(uint c, ref int width)
        {
            width = 0;
            global::Liberty.Platform.Gdi.GetCharWidth32(hdc, c, c, out width);
        }

        public float get_ratio(int pixels, int width)
        {
            const string sample = "In the beginning the Earth was without form and void.";
            make_font(pixels);
            TextSize size = get_size(sample, -1);
            return (float)size.width / width;
        }

        public void validate()
        {
            if (stamp != generation)
            {
                stamp = generation;
                float pixels = get_fixed_height() * screenHeight;
                int offset = get_offset();
                make_font(DoubleToInt(global::System.Math.Floor(offset + pixels + 0.5)));
            }
        }

        public string nickname = "";
        public string name = "";
        public string face = "";
        public float height = 0.0f;
        public int pixel_height = 0;
        public nint hdc;
        public global::Liberty.Platform.Gdi.LOGFONT logfont;
        public nint hfont;
        public int font_height = 0;
        public global::Liberty.Platform.Gdi.TEXTMETRIC metrics;
        public int stamp = 0;
        public Dictionary<int, int> offsets = [];
    }

    internal static List<FontImp> fonts = [];

    internal static void WrapText(IFont? font, string? text, float width, global::System.Span<WString> lines, ref int count, int max)
    {
        const int WORD_SPACE = 0;
        const int WORD_LINE_FEED = 1;
        const int WORD_TEXT_END = 2;
        const int WORD_TOO_WIDE = 3;

        StringBuilder line = new();
        int p = 0;
        int left = text!.Length;
        int n = 0;
        while (left > 0)
        {
            bool full = false;
            bool first = true;
            float room = width;
            line.Clear();
            do
            {
                int chars = 0;
                float wordWidth = 0.0f;
                bool end = false;
                int kind = -1;
                do
                {
                    if (p + chars == text.Length)
                    {
                        kind = WORD_TEXT_END;
                        break;
                    }

                    char c = text[p + chars];
                    float w = font!.get_char_width(c);

                    if (c == '\r' || c == '\n')
                    {
                        kind = WORD_LINE_FEED;
                        end = true;
                    }
                    else if (c == ' ' || c == '\t')
                    {
                        kind = WORD_SPACE;
                        end = true;
                    }
                    else if (!(wordWidth + w <= room) && !(first && chars == 0))
                    {
                        kind = WORD_TOO_WIDE;
                        break;
                    }

                    wordWidth += w;
                    chars++;
                }
                while (!end);

                if (first || kind != WORD_TOO_WIDE)
                {
                    for (int i = 0; i < chars; i++, p++)
                    {
                        if (text[p] != '\r' && text[p] != '\n')
                        {
                            line.Append(text[p]);
                        }
                    }

                    room -= wordWidth;
                    left -= chars;
                }

                if (kind != WORD_SPACE)
                {
                    full = true;
                }

                first = false;
            }
            while (!full);

            if (n < max)
            {
                lines[n].assign(line.ToString());
                n++;
            }
        }

        count = n;
    }

    public partial class FontString
    {
        public void render(bool exact)
        {
            if (font == null)
            {
                return;
            }

            TextSize tex = get_size();
            TextSize size = tex;
            if (!exact)
            {
                tex.width = NextPow2(size.width);
                tex.height = NextPow2(size.height);
                if (tex.width > bitmap.width || tex.height > bitmap.height)
                {
                    return;
                }
            }

            if (textures_hold(tex, size.height))
            {
                return;
            }

            if (textures == null)
            {
                FontTexture? first = null;
                FontTexture? row1 = null;
                for (int h = (int)tex.height; h > 0; h -= (int)bitmap.height)
                {
                    uint th = (uint)h < bitmap.height ? (uint)h : bitmap.height;
                    FontTexture? prev = null;
                    for (int w = (int)tex.width; w > 0; w -= (int)bitmap.width)
                    {
                        FontTexture? t = pool.get((uint)w < bitmap.width ? (uint)w : bitmap.width, th);
                        if (t == null)
                        {
                            pool.release(first);
                            return;
                        }
                        if (prev == null)
                        {
                            if (first == null)
                            {
                                first = t;
                            }
                            else
                            {
                                row1!.below = t;
                            }

                            row1 = t;
                        }
                        else
                        {
                            prev.next = t;
                        }

                        prev = t;
                        t.x = tex.width - (uint)w;
                        t.y = tex.height - (uint)h;
                    }
                }

                textures = first;
                if (first == null)
                {
                    return;
                }
            }

            bool ok = true;
            FontTexture? row = textures;
            using ScopedSelectObject select = new ScopedSelectObject(bitmap.hdc, font.get_hfont());
            for (int h = (int)size.height; h > 0; h -= (int)bitmap.height)
            {
                uint th = (uint)h < bitmap.height ? (uint)h : bitmap.height;
                FontTexture? t = row;
                for (int w = (int)size.width; w > 0; t = t.next, w -= (int)bitmap.width)
                {
                    uint tw = (uint)w < bitmap.width ? (uint)w : bitmap.width;
                    t!.used_width = tw;
                    t.used_height = th;

                    global::Liberty.Platform.Interop.Rect rect = new global::Liberty.Platform.Interop.Rect { Left = 0, Top = 0, Right = (int)tw, Bottom = (int)th };
                    if (!global::Liberty.Platform.Gdi.ExtTextOut(bitmap.hdc, -(int)t.x, -(int)t.y, 2, rect, text.ToString()!, (int)text.length()))
                    {
                        GameLog.Warning("Lancer/cmn/Font.cpp(868) : *** WARNING: FontString - ExtTextOutW failed.\n");
                        ok = false;
                    }
                    else if (ok)
                    {
                        global::Liberty.Platform.Gdi.SelectObject(bitmap.hdc, bitmap.old);
                        global::Liberty.Platform.Gdi.GetDIBits(bitmap.hdc, bitmap.hbm, 0, bitmap.height, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<ushort>(bitmap.bits)), ref bitmap.bmi, 0);
                        global::Liberty.Platform.Gdi.SelectObject(bitmap.hdc, bitmap.hbm);

                        ushort[] src = bitmap.bits!;
                        int srcIndex = 0;
                        global::Liberty.Graphics.LockedLevel @lock = default;
                        if (RenderHost.Pipeline.LockTexture(t.handle, 0, out @lock) == global::Liberty.Graphics.GraphicsResult.Ok)
                        {
                            global::System.Span<byte> bytes = @lock.Bytes;
                            int dst = 0;
                            for (uint y = 0; y < th; y++)
                            {
                                global::System.Span<ushort> pixels = global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(bytes.Slice(dst));
                                for (uint x = 0; x < tw; x++)
                                {
                                    pixels[(int)x] = (ushort)(src[srcIndex + (int)x] | ((src[srcIndex + (int)x] != 0 ? 1 : 0) << 15));
                                }

                                srcIndex += (int)bitmap.width;
                                dst += (int)@lock.Pitch;
                            }

                            RenderHost.Pipeline.UnlockTexture(t.handle, 0);
                        }
                        else
                        {
                            GameLog.Warning("Lancer/cmn/Font.cpp(900) : *** WARNING: FontString - Could not lock texture.");
                            ok = false;
                        }
                    }
                }

                row = row!.below;
            }

            if (ok)
            {
                textures.text_height = size.height;
            }
        }

        public override void draw(global::System.ReadOnlySpan<float> pos, float left, float right)
        {
            if (!ConfigOptionOn(CONFIG_TEXT))
            {
                return;
            }

            if (text.str == null || text.str.Length == 0)
            {
                return;
            }

            float offset = (float)((screenWidth > 800 ? 1 : 0) + 1);
            global::System.Span<float> p = stackalloc float[] { global::System.MathF.Floor(pos[0]), global::System.MathF.Floor(pos[1]) };
            TextSize text_size = get_size();
            int clip_left = 0;
            int clip_right = screenWidth - 1;
            int cut_left = DoubleToInt(global::System.Math.Floor((double)left));
            int cut_right = DoubleToInt(global::System.Math.Floor((double)right));
            if (cut_right > 0 || cut_left > 0)
            {
                clip_right = FloatToInt(p[0] - cut_left + text_size.width - cut_right);
                if (clip_right < 0)
                {
                    clip_right = 0;
                }

                if (clip_right > screenWidth - 1)
                {
                    clip_right = screenWidth - 1;
                }

                if (cut_left > 0)
                {
                    clip_left = FloatToInt(p[0]);
                    p[0] -= cut_left;
                    if (clip_left < 0)
                    {
                        clip_left = 0;
                    }
                }
            }

            QuadCache.SetGroup(fontGroup);
            for (FontTexture? row = get_textures(true); row != null; row = row.below)
            {
                for (FontTexture? t = row; t != null; t = t.next)
                {
                    float x0 = t.x + p[0] - 0.5f;
                    float y0 = t.y + p[1] - 0.5f;
                    QuadRect uv = new QuadRect { x0 = 0.0f, y0 = 0.0f, x1 = (float)t.used_width / (float)t.width, y1 = (float)t.used_height / (float)t.height };
                    QuadImage image = new QuadImage();
                    image.texture = t.handle;
                    QuadCache.Batch? batch = QuadCache.GetBatch(image, 2, false);
                    QuadRect r = new QuadRect { x0 = x0, y0 = y0, x1 = t.used_width + x0, y1 = t.used_height + y0 };
                    QuadRect s = new QuadRect { x0 = r.x0 + offset, y0 = r.y0 + offset, x1 = r.x1 + offset, y1 = r.y1 + offset };
                    if (QuadCache.Clip(ref r.x0, ref r.x1, ref uv.x0, ref uv.x1, (float)clip_left, (float)clip_right, r.x1 - r.x0 + 1.0f) == 0)
                    {
                        continue;
                    }

                    if (QuadCache.Clip(ref r.y0, ref r.y1, ref uv.y0, ref uv.y1, 0.0f, (float)(screenHeight - 1), r.y1 - r.y0 + 1.0f) == 0)
                    {
                        return;
                    }

                    if (shadow)
                    {
                        QuadRect suv = new QuadRect { x0 = 0.0f, y0 = 0.0f, x1 = (float)t.used_width / (float)t.width, y1 = (float)t.used_height / (float)t.height };
                        if (QuadCache.Clip(ref s.x0, ref s.x1, ref suv.x0, ref suv.x1, (float)clip_left, (float)clip_right, s.x1 - s.x0 + 1.0f) != 0 &&
                            QuadCache.Clip(ref s.y0, ref s.y1, ref suv.y0, ref suv.y1, 0.0f, (float)(screenHeight - 1), s.y1 - s.y0 + 1.0f) != 0)
                        {
                            batch!.add_quad(s, suv, QuadColor(shadow_color));
                        }
                    }

                    batch!.add_quad(r, uv, QuadColor(textColor));
                }
            }
        }
    }

    public partial class FontEntry
    {
        internal FontString? get_string()
        {
            if (@string == null)
            {
                @string = (FontString)Font.CreateString()!;
                @string.set_font(font);
                @string.text.assign(numberText.str, numberText.size);
                if (@string.get_textures(false) == null)
                {
                    @string.Release();
                    @string = null;
                }
            }

            return @string;
        }

        public void update()
        {
            if (stamp == generation)
            {
                return;
            }

            FontString? s = get_string();
            if (s == null)
            {
                return;
            }

            stamp = generation;
            FontTexture? t = s.get_textures(false);
            if (t == null)
            {
                return;
            }

            s.get_font()!.get_widths(s.get_text(), (int)s.text.size, widths);
            float v = (float)t.used_height / (float)t.height;
            float u = 0.0f;
            float x = 0.0f;
            for (int i = 0; i < NUMBER_CHAR_COUNT; i++)
            {
                x += widths[i];
                float u1 = x / t.width;
                uv[i].x0 = u;
                uv[i].y0 = 0.0f;
                uv[i].x1 = u1;
                uv[i].y1 = v;
                u = u1;
            }
        }
    }

    public partial class FontNumberString
    {
        public override void draw(global::System.ReadOnlySpan<float> pos, float left, float right)
        {
            if (chars.Count == 0)
            {
                return;
            }

            if (entry == null)
            {
                entry = GetEntry(font);
            }

            FontEntry? e = entry;
            if (e == null)
            {
                return;
            }

            FontString? s = e.get_string();
            if (s == null)
            {
                return;
            }

            FontTexture? t = s.get_textures(false);
            if (t == null)
            {
                return;
            }

            QuadCache.SetGroup(fontGroup);
            float offset = (float)((screenWidth > 800 ? 1 : 0) + 1);
            float x = (float)(global::System.Math.Floor((double)pos[0]) - 0.5);
            float y = (float)(global::System.Math.Floor((double)pos[1]) - 0.5);
            QuadImage image = new QuadImage();
            image.texture = t.handle;
            QuadCache.Batch? batch = QuadCache.GetBatch(image, 2, true);
            e.update();
            TextSize text_size = get_size();

            QuadRect r = new QuadRect { x0 = x, y0 = y, x1 = text_size.width + x + offset, y1 = text_size.height + y + offset };
            QuadRect uv = new QuadRect { x0 = 0.0f, y0 = e.uv[0].y0, x1 = 1.0f, y1 = e.uv[0].y1 };
            if (QuadCache.Clip(ref r.y0, ref r.y1, ref uv.y0, ref uv.y1, 0.0f, (float)(screenHeight - 1), r.y1 - r.y0 + 1.0f) == 0)
            {
                return;
            }

            if (QuadCache.Clip(ref r.x0, ref r.x1, ref uv.x0, ref uv.x1, 0.0f, (float)(screenWidth - 1), r.x1 - r.x0 + 1.0f) == 0)
            {
                return;
            }

            float cx = x;
            foreach (byte index in chars)
            {
                float w = (float)e.get_width(index);
                ref readonly QuadRect cuv = ref e.get_uv(index);
                float x0 = cx;
                cx += w;
                if (x0 < r.x0)
                {
                    continue;
                }

                if (cx >= r.x1)
                {
                    return;
                }

                if (shadow)
                {
                    QuadRect sr = new QuadRect { x0 = x0 + offset, y0 = r.y0 + offset, x1 = cx + offset, y1 = r.y1 };
                    QuadRect suv = new QuadRect { x0 = cuv.x0, y0 = uv.y0, x1 = cuv.x1, y1 = uv.y1 };
                    if (QuadCache.Clip(ref sr.x0, ref sr.x1, ref suv.x0, ref suv.x1, 0.0f, (float)(screenWidth - 1), sr.x1 - sr.x0 + 1.0f) != 0)
                    {
                        batch!.add_quad(sr, suv, QuadColor(shadow_color));
                    }
                }

                QuadRect cr = new QuadRect { x0 = x0, y0 = r.y0, x1 = cx, y1 = r.y1 - offset };
                QuadRect cuv2 = new QuadRect { x0 = cuv.x0, y0 = uv.y0, x1 = cuv.x1, y1 = uv.y1 };
                if (cr.y1 >= r.y0)
                {
                    batch!.add_quad(cr, cuv2, QuadColor(textColor));
                }
            }
        }

        private static bool print_numbersReady = false;

        private static sbyte[] print_numberIndex = new sbyte[256];

        public override void print(string? text)
        {
            chars.Clear();

            if (!print_numbersReady)
            {
                print_numbersReady = true;
                for (int i = 0; i < NUMBER_CHARS.Length; i++)
                {
                    print_numberIndex[NUMBER_CHARS[i]] = (sbyte)i;
                }
            }

            foreach (char character in text!)
            {
                chars.Add((byte)print_numberIndex[(byte)character]);
            }

            stamp = 0;
        }

        public void release_entry()
        {
            IFont font = entry!.font!;
            bool found = entries.ContainsKey(font);
            int count = entry.Release();
            entry = null;
            if (found && count <= 0)
            {
                entries.Remove(font);
            }
        }

        public override TextSize get_size()
        {
            if (stamp != generation)
            {
                stamp = generation;
                size.width = 0;
                size.height = 0;
                if (entry == null)
                {
                    entry = GetEntry(font);
                }

                FontEntry? e = entry;
                FontString? s = e != null ? e.get_string() : null;
                if (s != null)
                {
                    size.height = s.get_size().height;
                    foreach (byte c in chars)
                    {
                        size.width += (uint)e!.get_width(c);
                    }
                }
            }

            return size;
        }
    }

    public partial class FontImp
    {
        internal bool init(FontDesc desc)
        {
            release();

            face = desc.face ?? "";

            logfont = default;
            logfont.lfWeight = desc.bold ? 700 : 400;
            logfont.lfCharSet = 1;
            logfont.lfOutPrecision = 4;
            logfont.lfClipPrecision = 0;
            logfont.lfQuality = 4;
            logfont.lfPitchAndFamily = 0 | 0;
            logfont.lfFaceName = face;
            logfont.lfItalic = (byte)(desc.italic ? 1 : 0);
            logfont.lfUnderline = (byte)(desc.underline ? 1 : 0);
            logfont.lfStrikeOut = 0;

            if (hdc == 0)
            {
                hdc = global::Liberty.Platform.Gdi.CreateCompatibleDC(0);
            }

            height = desc.height;
            validate();
            pixel_height = metrics.tmHeight;
            name = $"{desc.face},{pixel_height}";
            return true;
        }

        public void make_font(int pixels)
        {
            if (hfont != 0)
            {
                if (font_height == pixels || pixels == metrics.tmHeight)
                {
                    return;
                }

                global::Liberty.Platform.Gdi.DeleteObject(hfont);
                hfont = 0;
            }

            logfont.lfHeight = pixels;
            hfont = global::Liberty.Platform.Gdi.CreateFontIndirect(logfont);
            if (hfont == 0)
            {
                GameLog.Error($"Lancer/cmn/Font.cpp(1295) : *** ERROR: failed to create font {nickname} height={pixels}\n");
                return;
            }

            font_height = pixels;
            global::Liberty.Platform.Gdi.SelectObject(hdc, hfont);
            global::Liberty.Platform.Gdi.GetTextMetrics(hdc, out metrics);
            stamp = generation;
        }

        public int find_offset(float h, int width, int screen_height, float target)
        {
            int offset = 0;
            int pixels = DoubleToInt(global::System.Math.Floor(screen_height * h + 0.5));
            float ratio = get_ratio(pixels, width);
            int step = ratio > target ? -1 : 1;
            while (global::System.Math.Abs((double)(ratio - target)) > 0.001 && (uint)get_height() <= (uint)(pixels + offset))
            {
                ratio = get_ratio(pixels + step + offset, width);
                if (step > 0)
                {
                    if (ratio > target)
                    {
                        break;
                    }

                    offset += step;
                    continue;
                }

                offset += step;
                if (ratio <= target)
                {
                    break;
                }

                if (pixels + offset <= 4)
                {
                    break;
                }
            }

            return offset;
        }

        public int get_offset()
        {
            if (height == 0.0f)
            {
                return 0;
            }

            if (offsets.TryGetValue(screenWidth, out int known))
            {
                return known;
            }

            bool had = hfont != 0;
            int old = font_height;
            int pixels = DoubleToInt(global::System.Math.Floor(height * 600.0f + 0.5));
            float target = get_ratio(pixels, 800);
            int offset = find_offset(height, screenWidth, screenHeight, target);
            offsets[screenWidth] = offset;
            if (had)
            {
                make_font(old);
            }

            return offset;
        }

        public override TextSize get_size(string? text, int length)
        {
            validate();
            if (text == null || length == 0)
            {
                return new TextSize(0, 0);
            }

            nint dc = hdc;
            nint old = global::Liberty.Platform.Gdi.SelectObject(dc, hfont);
            if (length == -1)
            {
                length = text.Length;
            }

            global::Liberty.Platform.Gdi.SIZE size;
            TextSize result = new TextSize(0, 0);
            if (global::Liberty.Platform.Gdi.GetTextExtentPoint32(hdc, text, length, out size))
            {
                result = new TextSize((uint)size.cx, (uint)size.cy);
            }

            global::Liberty.Platform.Gdi.SelectObject(dc, old);
            return result;
        }

        public override float get_char_width(char c)
        {
            validate();
            nint dc = hdc;
            nint old = global::Liberty.Platform.Gdi.SelectObject(dc, hfont);
            int width = 0;
            char_width(c, ref width);
            global::Liberty.Platform.Gdi.SelectObject(dc, old);
            return (float)width;
        }

        public override void get_widths(string? text, int length, global::System.Span<int> widths)
        {
            validate();
            nint dc = hdc;
            nint old = global::Liberty.Platform.Gdi.SelectObject(dc, hfont);
            if (length == -1)
            {
                length = text!.Length;
            }

            for (int i = 0; i < length; i++)
            {
                int width = 0;
                char_width(i < text!.Length ? text[i] : '\0', ref width);
                widths[i] = width;
            }

            global::Liberty.Platform.Gdi.SelectObject(dc, old);
        }

        public override int count_fit(uint width, string? text, int length)
        {
            validate();
            int count = 0;
            uint used = 0;
            uint chars = length == -1 ? (uint)text!.Length : (uint)length;
            nint dc = hdc;
            nint old = global::Liberty.Platform.Gdi.SelectObject(dc, hfont);
            for (uint i = 0; i < chars && used < width; i++)
            {
                int w = 0;
                char_width(i < text!.Length ? text[(int)i] : '\0', ref w);
                if (used + (uint)w > width)
                {
                    break;
                }

                count++;
                used += (uint)w;
            }

            global::Liberty.Platform.Gdi.SelectObject(dc, old);
            return count;
        }
    }
}
