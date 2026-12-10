
namespace Liberty.Client;
using static Liberty.Client.CargoBarControl_cpp;

public partial class CargoBarControl
{
    public CargoBarControl()
    {
        capacity = 0.0f;
        used = 0.0f;
        endHighlight = 0.0f;
        startHighlight = 0.0f;
        horizontal = false;
        mouseOver = false;
        flash = false;
        hasTip = false;
        labelIds = 0;
        frame = true;
        barVisible = true;
        highlight = new RGBA(255, 255, 0, 255);
    }

    public override Matrix3 get_hardpoint_orientation()
    {
        if (parent != null && parent.as_control() != null)
        {
            return hardpointTransform.Orientation;
        }
        Matrix3 identity = Matrix3.Identity;
        return identity;
    }

    public override Vector get_hardpoint_position()
    {
        if (parent != null && parent.as_control() != null)
        {
            return hardpointTransform.Translation;
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        INI_Reader? ini = param.AsObject<INI_Reader>();
        bool result = base.setup(parent, 0);
        if (ini == null || !result)
        {
            return result;
        }

        while (ini.read_value())
        {
            if (ini.is_value("mesh"))
            {
                set_model(ini.get_value_string(), null);
            }

            if (ini.is_value("offset"))
            {
                offset = ini.get_vector();
            }
            else if (ini.is_value("hardpoint"))
            {
                get_parent_hardpoint(ini.get_value_string(), ref hardpointTransform);
            }
            else if (ini.is_value("mouse_size"))
            {
                size = ini.get_vector();
            }
            else if (ini.is_value("horizontal"))
            {
                horizontal = ini.value_num(0) != 0.0;
            }
            else if (ini.is_value("tooltip"))
            {
                hasTip = ini.value_num(0) != 0.0;
            }
            else if (ini.is_value("tooltip2"))
            {
                labelIds = DoubleToInt(ini.value_num(0));
                hasTip = true;
            }
            else if (ini.is_value("color"))
            {
                byte alpha = (byte)DoubleToInt(ini.value_num(3));
                byte blue = (byte)DoubleToInt(ini.value_num(2));
                byte green = (byte)DoubleToInt(ini.value_num(1));
                byte red = (byte)DoubleToInt(ini.value_num(0));
                color = new RGBA(red, green, blue, alpha);
            }
            else if (ini.is_value("color_highlight"))
            {
                byte alpha = (byte)DoubleToInt(ini.value_num(3));
                byte blue = (byte)DoubleToInt(ini.value_num(2));
                byte green = (byte)DoubleToInt(ini.value_num(1));
                byte red = (byte)DoubleToInt(ini.value_num(0));
                highlight = new RGBA(red, green, blue, alpha);
            }
        }
        return result;
    }

    public void init(string? model, in Vector offset, string? hardpointName, in Vector mouseSize, bool horizontal, int labelIds, RGBA color, RGBA highlight)
    {
        set_model(model, null);
        this.offset = offset;
        if (hardpointName != null)
        {
            get_parent_hardpoint(hardpointName, ref hardpointTransform);
        }
        size = mouseSize;
        this.horizontal = horizontal;
        hasTip = labelIds != 0;
        this.labelIds = labelIds;
        this.color = color;
        this.highlight = highlight;
    }

    public override void draw()
    {
        if (!barVisible)
        {
            return;
        }

        base.draw();

        Transform world = new(transform.Orientation, transform.Translation + offset);
        glWorldTransform(null, world);
        glDisable(GL_TEXTURE_2D);
        glDisable(GL_DEPTH_TEST);

        if (capacity != 0.0f)
        {
            float width = size.x * 2.0f;
            float height = size.y * 2.0f;
            float left = -size.x;
            float bottom = -size.y;
            float length = horizontal ? width : height;
            if (length != 0.0f)
            {
                float start = 0.0f;
                if (startHighlight != 0.0f)
                {
                    start = startHighlight / capacity * length;
                    if (horizontal)
                    {
                        DrawQuad(left, bottom, left + start, bottom + height, highlight, 255);
                    }
                    else
                    {
                        DrawQuad(left, bottom, left + width, bottom + start, highlight, 255);
                    }
                }

                float scale = 1.0f / capacity;
                float filled = scale * used * length;
                float end = 0.0f;
                if (endHighlight != 0.0f)
                {
                    end = scale * endHighlight * length;
                    float from = filled - (horizontal ? size.x : size.y) - end;
                    if (horizontal)
                    {
                        DrawQuad(from, bottom, from + end, bottom + height, highlight, 255);
                    }
                    else
                    {
                        DrawQuad(left, from, left + width, from + end, highlight, 255);
                    }
                }

                float amount = filled - start - end;
                if (horizontal)
                {
                    DrawQuad(start - size.x, bottom, start - size.x + amount, bottom + height, color, color.a);
                }
                else
                {
                    DrawQuad(left, start - size.y, left + width, start - size.y + amount, color, color.a);
                }
            }
        }

        if (frame)
        {
            glColor4ub(colorLightBlueAlpha.r, colorLightBlueAlpha.g, colorLightBlueAlpha.b, colorLightBlueAlpha.a);
            glBegin(GL_LINE_LOOP);
            glVertex3f(-size.x, -size.y, 0.0f);
            glVertex3f(size.x, -size.y, 0.0f);
            glVertex3f(size.x, size.y, 0.0f);
            glVertex3f(-size.x, size.y, 0.0f);
            glEnd();
        }

        post_draw();
    }

    public override void move_to(in Vector position)
    {
        base.move_to(get_hardpoint_position() + position);
    }

    public override void turn_to(in Matrix3 orientation)
    {
        base.turn_to(orientation * get_hardpoint_orientation());
    }

    public override void update()
    {
        if (hasTip && mouseOver)
        {
            int amount = FloatToInt(used);
            int total = FloatToInt(capacity);
            if (labelIds != 0)
            {
                string label = "";
                string text;
                LoadResourceString((uint)labelIds, ref label, 255);
                text = Text.Fit(CFormat.Swprintf("%ls %d/%d", label, amount, total), 255);
                RequestTip(text, this);
            }
            else if (toolTip != 0)
            {
                using ToolTipInfo tip = new();
                tip.id = (int)(tip.ids = (uint)toolTip);
                ToolTip_Request(tip);
            }
            else
            {
                string text;
                text = Text.Fit(CFormat.Swprintf("%d/%d", amount, total), 127);
                RequestTip(text, this);
            }
        }
        base.update();
    }

    public override void on_mouse_enter(in Vector mouse)
    {
        mouseOver = true;
        notify_parent(WIN_MOUSE_ENTER, 0);
    }

    public override void on_mouse_leave(in Vector mouse)
    {
        mouseOver = false;
        notify_parent(WIN_MOUSE_LEAVE, 0);
    }

    public override bool hit_test(in Vector mouse)
    {
        Transform world = new(transform.Orientation, transform.Translation + offset);
        return size.hit(world, mouse);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_SET_RENDER_FLAGS:
                frame = (arg1.Value & 0xFFFF0000) == 0;
                break;

            case WIN_MOUSE_ENTER:
                flash = true;
                break;

            case WIN_MOUSE_LEAVE:
                flash = false;
                break;

            case CARGOBAR_SET_COLOR:
            {
                uint bits = arg1.AsUInt();
                color = new RGBA((byte)bits, (byte)(bits >> 8), (byte)(bits >> 16), (byte)(bits >> 24));
                break;
            }

            case CARGOBAR_SET_AMOUNT:
                capacity = (float)(nuint)arg1.Value;
                used = (float)(nuint)arg2.Value;
                break;

            case CARGOBAR_SET_HIGHLIGHTS:
                endHighlight = (float)(nuint)arg1.Value;
                startHighlight = (float)(nuint)arg2.Value;
                break;

            case WIN_SET_TOOLTIP:
                toolTip = arg1.AsInt();
                hasTip = arg1 != 0;
                break;

            case WIN_HIDE:
                if (arg1 != 0)
                {
                    hide();
                }
                else
                {
                    show();
                }
                break;

            case CARGOBAR_SET_INVISIBLE:
                barVisible = arg1 == 0;
                break;
        }
        return 0;
    }
}

internal static partial class CargoBarControl_cpp
{
    internal static WINFACTORY<CargoBarControl> factory;

    internal static void DrawQuad(float left, float bottom, float right, float top, in RGBA color, byte alpha)
    {
        glColor4ub(color.r, color.g, color.b, alpha);
        glBegin(GL_QUADS);
        glVertex3f(left, bottom, 0.0f);
        glVertex3f(right, bottom, 0.0f);
        glVertex3f(right, top, 0.0f);
        glVertex3f(left, top, 0.0f);
        glEnd();
    }

    internal static void RequestTip(string? text, CargoBarControl? control)
    {
        using ToolTipInfo tip = new();
        tip.text.CopyFrom(text);
        tip.id = ToolTip_ObjectId(control!);
        tip.ids = 0;
        ToolTip_Request(tip);
    }
}
