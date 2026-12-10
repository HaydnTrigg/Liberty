
namespace Liberty.Client;
using static Liberty.Client.WinListBox_cpp;

public partial class TextWin
{
    protected override void Destruct()
    {
        text.clear();
        base.on_close();
        text.Delete();
        base.Destruct();
    }

    public override void on_close()
    {
        text.clear();
        base.on_close();
    }

    public void init()
    {
        unknownE0 = false;
        unknownE3 = false;
        background = false;
        unknownE2 = true;
        enabled = true;
        halign = 0;
        size = DEFAULT_TEXT_SIZE;
        color = colorLightBlue;
        blinkColor = colorYellow;
        disabledColor = colorGrey;
    }

    public virtual void set_text(string? str)
    {
        text.set_text(str);
    }

    public void set_font(string? nickname, float size)
    {
        text.set_font(Font.FindFont(nickname));
        this.size = size;
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || !visible)
        {
            return;
        }

        bottom = -height;
        left = 0.0f;
        right = width;
        top = 0.0f;

        bool mouseOver = Win3D_GetMouseOver() == this;
        RGBA blink = BlinkColor(blinkColor);
        if (enabled)
        {
            Font.SetColor(mouseOver ? blink : color);
        }
        else
        {
            Font.SetColor(disabledColor);
        }

        Vector position = transform.Translation;
        ScreenPoint extent = Font.SizeToScreen(width, height, position.Z);
        ScreenPoint pos = Font.ToScreen(position);
        TextBox box = new();
        box.x = pos.x;
        box.y = pos.y;
        box.w = extent.x;
        box.h = extent.y;
        box.halign = halign;
        box.valign = 0;
        box.draw(text, 0.0f, 0.0f);
    }
}

public partial class ListBox
{
    public bool set_text(int index, string? str)
    {
        if (index >= count || index >= MAX_ITEMS)
        {
            return false;
        }

        if (items[index].str == null)
        {
            items[index].str = Font.CreateString();
        }
        if (items[index].str != null)
        {
            items[index].str!.set_font(font);
            items[index].str!.set_text(str);
        }
        return true;
    }

    public MsgArg get_value(int index)
    {
        if (index != -1 && index < count && index < MAX_ITEMS)
        {
            return values[index];
        }
        return 0;
    }

    public int add(string? str, MsgArg value)
    {
        if (count >= MAX_ITEMS)
        {
            return -1;
        }

        int index = count++;
        set_text(index, str);
        set_value(index, value);
        return index;
    }

    protected override void Destruct()
    {
        for (int i = MAX_ITEMS - 1; i >= 0; i--)
        {
            items[i].Delete();
        }
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        reset();
        return base.setup(parent, param);
    }

    public ListBox()
    {
        reset();
        font = Font.FindFont("ListText");
        textSize = DEFAULT_TEXT_SIZE;
    }

    public override void update()
    {
        base.update();

        clocks.advance((float)Timing_GetDelta());

        Vector origin = transform.Translation;
        ScreenPoint pos = Font.ToScreen(origin);
        ScreenPoint extent = Font.SizeToScreen(width, height, origin.Z);
        mouseOver = -1;
        if (MousePosition.X >= pos.x && MousePosition.X <= pos.x + extent.x &&
            MousePosition.Y >= pos.y && MousePosition.Y <= pos.y + extent.y)
        {
            int lineHeight = font!.get_height();
            int line = FloatToInt((MousePosition.Y - pos.y) / lineHeight);
            if (line >= 0 && line < count)
            {
                mouseOver = top + line;
            }
        }
    }

    public override void draw()
    {
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_TEXTURE_2D);

        Vector origin = transform.Translation;
        ScreenPoint pos = Font.ToScreen(origin);
        ScreenPoint cur = pos;
        ScreenPoint extent = Font.SizeToScreen(width, height, origin.Z);
        int maxWidth = DoubleToInt(global::System.Math.Floor(extent.x));

        global::System.Span<float> at = stackalloc float[2];
        int last = top + lines;
        if (last > count)
        {
            last = count;
        }
        for (int i = top; i < last; i++)
        {
            if (selected == i)
            {
                Font.SetColor(colorYellow);
            }
            else if (blinkLine == i)
            {
                Font.SetColor(BlinkColor());
            }
            else
            {
                Font.SetColor(colorLightBlueAlpha);
            }

            if (items[i].str != null)
            {
                string? str = items[i].str!.get_text();
                if (str != null)
                {
                    TextSize size = font!.get_size(str, -1);
                    int cut = 0;
                    if ((int)size.width > maxWidth)
                    {
                        cut = (int)(size.width - (uint)maxWidth);
                    }
                    at[0] = cur.x;
                    at[1] = cur.y;
                    items[i].str!.draw(at, 0.0f, (float)cut);
                }
            }
            cur.y += (uint)font!.get_height();
        }

        glMatrixMode(GL_PROJECTION);
        glPushProjection();
        glOrthoScreen();

        float x0 = pos.x;
        float y0 = pos.y;
        float x1 = pos.x + extent.x;
        float y1 = pos.y + extent.y;
        if (frame)
        {
            glBegin(GL_LINES);
            glColor3ubv(stackalloc byte[] { listDark.r, listDark.g, listDark.b });
            glVertex3f(x0, y0, 0.0f);
            glVertex3f(x1, y0, 0.0f);
            glVertex3f(x0, y0, 0.0f);
            glVertex3f(x0, y1, 0.0f);
            glColor3ubv(stackalloc byte[] { listLight.r, listLight.g, listLight.b });
            glVertex3f(x1, y0, 0.0f);
            glVertex3f(x1, y1, 0.0f);
            glVertex3f(x0, y1, 0.0f);
            glVertex3f(x1, y1, 0.0f);
            glEnd();
        }
        if (grid)
        {
            int step = font!.get_height();
            glColor3ubv(stackalloc byte[] { listLight.r, listLight.g, listLight.b });
            glBegin(GL_LINES);
            for (int i = 0; i <= lines; i++)
            {
                float y = y0 + i * step;
                glVertex3f(x0, y, 0.0f);
                glVertex3f(x1, y, 0.0f);
            }
            glEnd();
        }
        glMatrixMode(GL_PROJECTION);
        glPopProjection();

        base.draw();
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

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (!selectable || @event!.type == WINEVENT_RELEASED || @event.key != KEY_BUTTON0)
        {
            return false;
        }

        selected = mouseOver;
        if (selected >= count)
        {
            selected = -1;
        }
        if (parent == null)
        {
            return false;
        }

        MsgArg str = MsgArg.Of(get_text(selected));
        if (@event.type == WINEVENT_PRESSED)
        {
            parent.handle_command(LISTBOX_CLICKED, str, selected);
            return true;
        }
        if (@event.type == WINEVENT_DOUBLE_CLICKED)
        {
            parent.handle_command(LISTBOX_DOUBLECLICKED, str, selected);
            return true;
        }
        return false;
    }
}

public partial class StringRef
{
    protected virtual void Destruct()
    {
        if (str != null)
        {
            str.Release();
            str = null;
        }
    }

    public void Delete() => Destruct();
}

internal static partial class WinListBox_cpp
{
    internal const float DEFAULT_TEXT_SIZE = 0.002f;
    internal static readonly RGBA listDark = new(55, 73, 90, 255);
    internal static readonly RGBA listLight = new(155, 205, 255, 255);
}
