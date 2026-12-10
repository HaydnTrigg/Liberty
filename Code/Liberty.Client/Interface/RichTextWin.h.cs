global using static Liberty.Client.RichTextWin_h;

namespace Liberty.Client;

public partial class RichTextDC
{
    public RichTextDC()
    {
        width = height = -1;
        dc = 0;
        bitmap = 0;
        old = 0;
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public void create(int w, int h)
    {
        if (w != width || h != height)
        {
            release();
            width = w;
            height = h;
            nint screen = global::Liberty.Platform.Gdi.GetDC(0);
            dc = global::Liberty.Platform.Gdi.CreateCompatibleDC(screen);
            if (dc != 0)
            {
                bitmap = global::Liberty.Platform.Gdi.CreateCompatibleBitmap(screen, width, height);
                if (bitmap != 0)
                {
                    old = global::Liberty.Platform.Gdi.SelectObject(dc, bitmap);
                }
            }
            global::Liberty.Platform.Gdi.ReleaseDC(0, screen);
        }
    }

    public nint get_dc()
    {
        return dc;
    }

    public int get_width()
    {
        return width;
    }

    public int get_height()
    {
        return height;
    }

    public nint dc;
    public nint bitmap;
    public nint old;
    public int width;
    public int height;
}

public partial class BaseRichTextWin : WinControl
{
    public virtual bool layout_lines()
    {
        return true;
    }

    public float get_width()
    {
        return width;
    }

    public void set_origin(int v, int h)
    {
        trc.set_origin_v(v);
        trc.set_origin_h(h);
    }

    public float width;
    public float height;
    public float left;
    public float top;
    public float right;
    public float bottom;
    public global::Liberty.Platform.Interop.Rect rect;
    public int pixelWidth;
    public int pixelHeight;
    public int scrollX;
    public int scrollY;
    public RenderDisplayList unknown368 = new();
    public RenderDisplayList lines = new();
    public int textHeight;
    public DeviceTRC trc = new();
    public RichTextDC dc = new();
    public int pitch;
    public global::Liberty.Game.Runtime.ComPtr<global::Liberty.Client.Ximage.IBigImage2> image = new();
    public UIScroll? scrollV;
    public UIScroll? scrollH;
    public float scrollSize;
    public float margin;
    public bool dirtyLayout;
    public bool dirtyImage;
    public bool outline;
    public byte[] outlineColor = new byte[4];
    public bool autoScrollBar;
    public int verticalAlign;
    public ToolTipInfo tip = new();
    public bool hasTip;
    public bool noHit;
    public bool frozen;
    public float alpha;
    public bool followEnd;
    public Vector textOffset;
}

public partial class RichTextWin : BaseRichTextWin
{
    public RenderDisplayList list = new();
    public bool wrap;
}

public static partial class Globals
{
    public const ushort RICHTEXT_BUTTON_STYLE = 0x828B;
    public const ushort RICHTEXT_TEXT_STYLE = 0x9CA4;
    public const ushort RICHTEXT_BODY_STYLE = 0x76EC;
    public const ushort RICHTEXT_HEADING_STYLE = 0xF64;
    public const ushort RICHTEXT_CENTERED_HEADING_STYLE = 0x4433;
    public const ushort RICHTEXT_TITLE_STYLE = 0x1DF5;
    public const ushort RICHTEXT_SUBTITLE_STYLE = 0x43E0;
    public const ushort RICHTEXT_LABEL_STYLE = 0x5724;
    public const ushort RICHTEXT_HIGHLIGHT_STYLE = 0x3D0A;
    public const ushort RICHTEXT_NOTICE_STYLE = 0x3EA8;
    public const ushort RICHTEXT_SYSTEM_STYLE = 0xD801;
    public const ushort RICHTEXT_COLUMN_STYLE = 0xD824;
    public const ushort RICHTEXT_COLUMN_SORTED_STYLE = 0xD190;
    public const ushort RICHTEXT_ROW_STYLE = 0x69F5;
    public const ushort RICHTEXT_ROW_SELECTED_STYLE = 0x3343;
    public const ushort RICHTEXT_ROW_INACTIVE_STYLE = 0xBB80;
    public const string RICHTEXT_PARAGRAPH = "<RDL><TEXT><PARA/></TEXT></RDL>";
}

public static partial class RichTextWin_h
{
    public const int RICHTEXT_ALIGN_SCROLL = 0;
    public const int RICHTEXT_ALIGN_TOP = 1;
    public const int RICHTEXT_ALIGN_CENTER = 2;
    public const int RICHTEXT_ALIGN_BOTTOM = 3;
}
