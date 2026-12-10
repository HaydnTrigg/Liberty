global using static Liberty.Client.WinListBox_h;

namespace Liberty.Client;

public partial class TextWin : Win3D
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        Win3D_SetParent(this, parent);
        Win3D_Open(this);
        closed = false;
        active = true;
        visible = true;
        init();
        width = 0.1f;
        height = 0.1f;
        return true;
    }

    public override bool hit_test(in Vector mouse)
    {
        Vector p = mouse * (transform.Translation.Z / mouse.Z);
        float dx = p.X - transform.Translation.X;
        if (dx >= 0.0f && dx <= width)
        {
            float dy = transform.Translation.Y - p.Y;
            if (dy >= 0.0f && dy <= height)
            {
                return true;
            }
        }
        return false;
    }

    public float get_width()
    {
        return width;
    }

    public float get_height()
    {
        return height;
    }

    public TextBlock text = new();
    public float size;
    public float width;
    public float height;
    public float left;
    public float top;
    public float right;
    public float bottom;
    public RGBA color = new();
    public RGBA blinkColor = new();
    public RGBA unknownD4 = new();
    public RGBA backColor = new();
    public RGBA disabledColor = new();
    public bool unknownE0;
    public bool background;
    public bool unknownE2;
    public bool unknownE3;
    public bool unknownE4;
    public bool unknownE5;
    public bool enabled;
    public int halign;
}

public partial class StringRef
{
    public StringRef()
    {
        str = null;
    }

    public Font.String? str;
}

public partial struct ListClocks
{
    public ListClocks()
    {
        time1 = 0.0f;
        time2 = 0.0f;
    }

    public void advance(float dt)
    {
        time1 += dt;
        time2 += dt;
    }

    public float time1;
    public float time2;
}

public partial class ListBox : Win3D
{
    public const int MAX_ITEMS = 256;

    public override void on_mouse_over(in Vector mouse)
    {
        clocks.time1 = clocks.time2 = 10.0f;
    }

    public void reset()
    {
        selected = -1;
        mouseOver = -1;
        blinkLine = -1;
        count = 0;
        lines = 16;
        top = 0;
        frame = true;
        grid = false;
        selectable = true;
    }

    public void set_value(int index, MsgArg value)
    {
        if (index < count && index < MAX_ITEMS)
        {
            values[index] = value;
        }
    }

    public string? get_text(int index)
    {
        if (index >= 0 && index < count && index < MAX_ITEMS && items[index].str != null)
        {
            return items[index].str!.get_text();
        }
        return null;
    }

    public void set_selected(int index)
    {
        if (index >= -1 && index < count)
        {
            selected = index;
        }
    }

    public void set_blink_line(int index)
    {
        if (index >= -1 && index < count)
        {
            blinkLine = index;
        }
    }

    public int mouseOver;
    public int blinkLine;
    public IFont? font;
    public float textSize;
    public MsgArg[] values = new MsgArg[256];
    public StringRef[] items = Arrays.New<StringRef>(256);
    public int top;
    public ListClocks clocks = new();
    public float width;
    public float height;
    public bool frame;
    public bool grid;
    public bool selectable;
    public int count;
    public int lines;
    public int selected;
}

public static partial class WinListBox_h
{
    public const int LISTBOX_CLICKED = 0xF001;
    public const int LISTBOX_DOUBLECLICKED = 0xF002;
}
