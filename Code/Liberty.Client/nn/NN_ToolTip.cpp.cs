
namespace Liberty.Client;
using static Liberty.Client.NN_ToolTip_cpp;

public partial class ToolTip
{
    protected override void Destruct()
    {
        if (toolTipWindow == this)
        {
            toolTipWindow = null;
        }
        info.Delete();
        base.Destruct();
    }

    public new void init()
    {
        zOrder = 10;
        delay = 0.0f;
        hoverTime = 0.0f;
        wasShown = false;
        dismissed = false;
        requested = false;
        showDelay = 0.25f;
        unknownEC = 4.0f;
        lineHeight = -42.0f;
        text.set_font(Font.FindFont("ToolTip"));
        text.set_wrap(true);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        base.setup(parent, param);
        visible = false;
        layer = 7;
        return true;
    }

    public void set(ToolTipInfo tip)
    {
        info.id = tip.id;
        info.ids = tip.ids;
        info.pos = tip.pos;
        info.offset = tip.offset;
        info.hasPos = tip.hasPos;

        backColor = TIP_BACK_COLOR;
        background = true;
        unknownE0 = true;
        unknownD4 = TIP_FRAME_COLOR;
        color = TIP_TEXT_COLOR;
        size = TIP_TEXT_SIZE;

        string str;
        if (tip.text.str == null)
        {
            string buffer = "";
            if (LoadResourceString(info.ids, ref buffer, 128) == 0)
            {
                buffer = "";
            }
            str = buffer;
        }
        else
        {
            str = tip.text.str;
        }

        if (str == " ")
        {
            hide();
            return;
        }

        KeyBinding binding = new();
        if (tip.command != 0 && KeyMap_FindBinding(tip.command, binding) && binding.key != 0)
        {
            string name = "";
            KeyMap_GetKeyName(binding, ref name, 256);
            str += " (";
            str += name;
            str += ")";
        }

        set_text(str);
        place(tip);
    }

    public void place(ToolTipInfo tip)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = interfaceCamera.Pane;
        Vector topLeft = ScreenToWorld(interfaceCamera, (float)pane.X0, (float)pane.Y0);
        Vector bottomRight = CornerToWorld(interfaceCamera, pane.X1, pane.Y1);
        Vector pos = Win3D_GetMousePosition();

        pos = pos * (-1.0f / pos.Z);
        topLeft = topLeft * (-1.0f / topLeft.Z);
        bottomRight = bottomRight * (-1.0f / bottomRight.Z);

        if (tip.hasPos)
        {
            pos = tip.pos;
            pos.X -= tip.offset.X;
            pos.Y -= tip.offset.Y;
            pos = pos * (-1.0f / pos.Z);
            pos.X += 0.004f;
            pos.Y -= 0.03f;
        }

        text.set_size(TIP_TEXT_WIDTH, transform.Translation.Z);
        uint pixels = text.get_size().width + 4;
        float w = pixels / (interfaceCamera.Hpc * interfaceCamera.ZNear);
        if (pos.X + w > bottomRight.X)
        {
            pos.X = bottomRight.X - w;
        }
        if (pos.X < topLeft.X)
        {
            pos.X = topLeft.X + 0.004f;
        }

        float h = lineHeight * size;
        if (pos.Y + h < bottomRight.Y)
        {
            pos.Y -= h * 1.5f;
        }

        move_to(pos);
    }

    public void tick(double dt)
    {
        if (!requested)
        {
            hide();
        }
        requested = false;

        if (!Mouse_IsEnabled())
        {
            hide();
            return;
        }

        if (!visible)
        {
            active = false;
            if (delay > 0.0f)
            {
                delay -= (float)dt;
                if (delay < 0.0f)
                {
                    delay = 0.0f;
                }
            }
        }
        else
        {
            delay = showDelay;
        }

        wasShown = visible;
        visible = false;

        if (lastMousePosition.X == MousePosition.X && lastMousePosition.Y == MousePosition.Y)
        {
            hoverTime += (float)dt;
        }
        else
        {
            lastMousePosition = MousePosition;
            hoverTime = 0.0f;
        }

        if ((mouseButtons & 3) != 0)
        {
            dismissed = true;
        }
    }

    public void request(ToolTipInfo tip)
    {
        requested = true;
        if (!Mouse_IsEnabled())
        {
            hide();
            return;
        }

        Rollover_Request(tip);
        if (PerfOptions.FindCallback("enable_tooltips")!.applied < 0.999)
        {
            return;
        }

        if (dismissed && is_same(tip))
        {
            visible = false;
            return;
        }
        if (dismissed)
        {
            dismissed = false;
            delay = 0.0f;
            hoverTime = 0.0f;
        }

        if (is_same(tip) && wasShown)
        {
            show();
            return;
        }
        if (delay > 0.0f || hoverTime >= showDelay)
        {
            set(tip);
            show();
        }
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_DRAW_TEXT_CONTROLS) == 0 ||
            !visible || Letterbox_IsOn())
        {
            return;
        }

        NeuroNet_FlushControls();
        glDepthMask(0);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_CULL_FACE);

        text.set_size(TIP_TEXT_WIDTH, transform.Translation.Z);
        left = 0.0f;
        top = 0.0f;
        right = width;
        bottom = -height;
        TextSize textSize = text.get_size();
        width = (float)textSize.width;
        height = (float)textSize.height;

        ScreenPoint p = Font.ToScreen(transform.Translation);
        if (background)
        {
            ToolTip_DrawBox(global::System.MathF.Floor(p.x), global::System.MathF.Floor(p.y), width + 3.0f, height + 2.0f, backColor);
        }

        Font.SetColor(color);
        TextBox box = new();
        box.x = p.x + 1.0f;
        box.y = p.y;
        box.w = get_width();
        box.h = get_height();
        box.halign = TextBox.ALIGN_CENTER;
        box.valign = TextBox.ALIGN_NEAR;
        box.draw(text, 0.0f, 0.0f);

        glEnable(GL_DEPTH_TEST);
        glDepthMask(1);
    }
}

public static partial class Globals
{
    public static void ToolTip_DrawBox(float x, float y, float width, float height, in RGBA color)
    {
        glMatrixMode(GL_PROJECTION);
        glPushProjection();
        glOrthoScreen();

        glColor4ubv(stackalloc byte[] { color.r, color.g, color.b, color.a });
        glDisable(GL_TEXTURE_2D);
        glBegin(GL_QUADS);
        glVertex3f(x, y, 0.0f);
        glVertex3f(x + width, y, 0.0f);
        glVertex3f(x + width, y + height, 0.0f);
        glVertex3f(x, y + height, 0.0f);
        glEnd();

        glColor4ubv(stackalloc byte[] { colorLightBlueAlpha.r, colorLightBlueAlpha.g, colorLightBlueAlpha.b, colorLightBlueAlpha.a });
        glBegin(GL_LINE_LOOP);
        glVertex3f(x, y, 0.0f);
        glVertex3f(x + width, y, 0.0f);
        glVertex3f(x + width, y + height, 0.0f);
        glVertex3f(x, y + height, 0.0f);
        glEnd();

        glMatrixMode(GL_PROJECTION);
        glPopProjection();
    }

    public static void ToolTip_Update(double dt)
    {
        if (toolTipWindow != null)
        {
            toolTipWindow.tick(dt);
        }
    }

    public static bool ToolTip_IsRequested()
    {
        if (toolTipWindow != null)
        {
            return toolTipWindow.requested;
        }
        return false;
    }

    public static bool ToolTip_GetInfo(ToolTipInfo? tip)
    {
        if (toolTipWindow == null)
        {
            return false;
        }

        tip!.id = toolTipWindow.info.id;
        tip.ids = toolTipWindow.info.ids;
        tip.pos = toolTipWindow.info.pos;
        tip.offset = toolTipWindow.info.offset;
        tip.hasPos = toolTipWindow.info.hasPos;
        return true;
    }

    public static void ToolTip_Request(ToolTipInfo tip)
    {
        if (toolTipWindow != null)
        {
            toolTipWindow.request(tip);
        }
    }

    public static void ToolTip_Hide()
    {
        if (toolTipWindow != null)
        {
            toolTipWindow.hide();
        }
    }
}

internal static partial class NN_ToolTip_cpp
{
    internal static readonly RGBA TIP_BACK_COLOR = new(0x43, 0x61, 0x70, 0xFF);
    internal static readonly RGBA TIP_FRAME_COLOR = new(0x87, 0xC3, 0xE0, 0x19);
    internal static readonly RGBA TIP_TEXT_COLOR = new(0xB9, 0xF7, 0xFF, 0xFF);
    internal const float TIP_TEXT_SIZE = 0.0011f;
    internal const float TIP_TEXT_WIDTH = 0.35f;
    internal static WINFACTORY<ToolTip> factory;
    internal static global::Liberty.Platform.Interop.Point lastMousePosition = new global::Liberty.Platform.Interop.Point { X = 0, Y = 0 };

    internal static Vector CornerToWorld(EngineCamera camera, int x, int y)
    {
        Vector v = default;
        v.X = camera.znear * ((x - camera.center_x) / camera.hpc);
        v.Y = camera.znear * ((y - camera.center_y) / camera.vpc);
        v.Z = -camera.znear;
        return camera.transform.Orientation * v;
    }
}
