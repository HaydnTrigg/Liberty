
namespace Liberty.Client;
using static Liberty.Client.CargoBarControl_cpp;

public partial class CargoBarControl
{
    public CargoBarControl()
    {
        capacity = 0.0f;
        used = 0.0f;
        mouseOver = false;
        hasTip = false;
        labelIds = 0;
        frame = true;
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

    public void init(string? model, in Vector offset, string? hardpointName, in Vector mouseSize, int labelIds, RGBA color)
    {
        set_model(model, null);
        this.offset = offset;
        if (hardpointName != null)
        {
            get_parent_hardpoint(hardpointName, ref hardpointTransform);
        }
        size = mouseSize;
        hasTip = labelIds != 0;
        this.labelIds = labelIds;
        this.color = color;
    }

    public override void draw()
    {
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
            if (width != 0.0f)
            {
                float scale = 1.0f / capacity;
                float filled = scale * used * width;
                DrawQuad(left, bottom, left + filled, bottom + height, color, color.a);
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

    public override int handle_message(uint message, MsgArg wParam, MsgArg lParam)
    {
        switch (message)
        {
            case WIN_SET_RENDER_FLAGS:
                frame = (wParam.Value & 0xFFFF0000) == 0;
                break;

            case WIN_MOUSE_ENTER:
                break;

            case WIN_MOUSE_LEAVE:
                break;

            case CARGOBAR_SET_COLOR:
            {
                uint bits = wParam.AsUInt();
                color = new RGBA((byte)bits, (byte)(bits >> 8), (byte)(bits >> 16), (byte)(bits >> 24));
                break;
            }

            case CARGOBAR_SET_AMOUNT:
                capacity = (float)(nuint)wParam.Value;
                used = (float)(nuint)lParam.Value;
                break;

            case WIN_SET_TOOLTIP:
                toolTip = wParam.AsInt();
                hasTip = wParam != 0;
                break;

            case WIN_HIDE:
                if (wParam != 0)
                {
                    hide();
                }
                else
                {
                    show();
                }
                break;
        }
        return 0;
    }
}

internal static partial class CargoBarControl_cpp
{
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
