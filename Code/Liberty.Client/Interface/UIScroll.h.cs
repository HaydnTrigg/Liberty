global using static Liberty.Client.UIScroll_h;

namespace Liberty.Client;

public partial class ScrollRect
{
    public ScrollRect()
    {
        left = 0.0f;
        top = 0.0f;
        right = 0.0f;
        bottom = 0.0f;
        hot = false;
    }

    public void set(float l, float t, float r, float b)
    {
        left = l;
        top = t;
        right = r;
        bottom = b;
    }

    public bool contains(in Vector point)
    {
        return point.X >= left && point.X <= right && point.Y <= top && point.Y >= bottom;
    }

    public float left;
    public float top;
    public float right;
    public float bottom;
    public bool hot;
}

public partial class UIScroll : WinControl
{
    public Vector to_plane(in Vector mouse)
    {
        Vector p = mouse;
        p *= transform.Translation.Z / p.Z;
        return inverse.RotateTranslate(p);
    }

    public bool on_bar(in Vector point)
    {
        return point.X >= 0.0f && point.X < width && point.Y <= 0.0f && point.Y > -height;
    }

    public void tell_parent(uint message)
    {
        if (parent != null)
        {
            WinControl? control = parent.as_control();
            if (control != null)
                control.handle_message(message, MsgArg.Of(as_control()), 0);
        }
    }

    public void notify()
    {
        if (parent != null)
        {
            parent.handle_command(SCROLL_MOVED, MsgArg.Of(this), 0);
            WinControl? control = parent.as_control();
            if (control != null)
            {
                control.handle_message(SCROLL_CHANGED, MsgArg.Of(this),
                    FloatToInt(scrollPosition));
            }
        }
    }

    public bool enabled;
    public bool useColor;
    public RGBA color = new();
    public float width;
    public float height;
    public ScrollRect up = new();
    public ScrollRect down = new();
    public ScrollRect before = new();
    public ScrollRect after = new();
    public ScrollRect thumb = new();
    public StdVector<ScrollRect?> parts = new();
    public float arrow;
    public bool discrete;
    public int repeat;
    public float repeatDelay;
    public float minimum;
    public float maximum;
    public float scrollPosition;
    public float page;
    public float step;
    public bool dragging;
    public float dragOffset;
    public Transform inverse = Transform.Identity;
    public byte[] frameColor = new byte[4];
    public byte[] fillColor = new byte[4];
    public byte[] hotFrameColor = new byte[4];
    public byte[] hotFillColor = new byte[4];
    public Vector origin;
    public float savedPage;
    public bool horizontal;
}

public partial class UICycle : UIScroll
{
}

public static partial class UIScroll_h
{
    public const int SCROLL_SET_RANGE = 0x37;
    public const int SCROLL_SET_POS = 0x38;
    public const int SCROLL_GET_POS = 0x3B;
    public const int SCROLL_CHANGED = 0x3E;
    public const int SCROLL_MOVED = 0xF005;
}
