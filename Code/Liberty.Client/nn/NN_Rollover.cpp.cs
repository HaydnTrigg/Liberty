
namespace Liberty.Client;
using static Liberty.Client.NN_Rollover_cpp;

public partial class Rollover
{
    public Rollover()
    {
        init();
        visible = false;
        rolloverWindow = this;
    }

    protected override void Destruct()
    {
        if (rolloverWindow == this)
        {
            rolloverWindow = null;
        }
        info.Delete();
        base.Destruct();
    }

    public new void init()
    {
        zOrder = 10;
        timer = 0.0f;
        delay = 0.0f;
        hoverTime = 0.0f;
        x = -0.51f;
        xAlternate = 0.2f;
        wasShown = false;
        text.set_font(Font.FindFont("Rollover"));
        text.max_lines = 4;
        text.set_wrap(true);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        base.setup(parent, param);
        visible = false;
        layer = 7;
        unknownE0 = false;
        size = ROLLOVER_TEXT_SIZE;
        background = true;
        backColor = ROLLOVER_BACK_COLOR;
        color = ROLLOVER_TEXT_COLOR;
        PlaceAtTop(this);
        load();
        return true;
    }

    public void tick(double dt)
    {
        if (!Mouse_IsEnabled())
        {
            visible = false;
            timer = 0.0f;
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
            delay = ROLLOVER_DELAY;
        }

        wasShown = visible;

        if (lastMousePosition.X == MousePosition.X && lastMousePosition.Y == MousePosition.Y)
        {
            hoverTime += (float)dt;
        }
        else
        {
            lastMousePosition = MousePosition;
            hoverTime = 0.0f;
        }

        if (timer > 0.0f)
        {
            timer -= (float)dt;
            if (timer <= 0.0f)
            {
                timer = 0.0f;
                visible = false;
            }
        }
        else
        {
            visible = false;
        }
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == WIN_COMMAND_HIDE)
        {
            visible = false;
            return true;
        }
        return false;
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || !visible || Letterbox_IsOn())
        {
            return;
        }

        glDepthMask(0);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_CULL_FACE);

        text.set_size(ROLLOVER_TEXT_WIDTH, transform.Translation.Z);
        TextSize textSize = text.get_size();
        width = (float)textSize.width;
        height = (float)textSize.height;
        left = 0.0f;
        top = 0.0f;
        right = width;
        bottom = -height;

        ScreenPoint p = Font.ToScreen(transform.Translation);
        if (background)
        {
            ToolTip_DrawBox(global::System.MathF.Floor(p.x), global::System.MathF.Floor(p.y), width + 3.0f, height + 2.0f, backColor);
        }

        Font.SetColor(color);
        TextBox box = new();
        box.x = p.x + 1.0f;
        box.y = p.y;
        box.w = (float)textSize.width;
        box.h = (float)textSize.height;
        box.halign = TextBox.ALIGN_NEAR;
        box.valign = TextBox.ALIGN_NEAR;
        box.draw(text, 0.0f, 0.0f);

        glEnable(GL_DEPTH_TEST);
        glDepthMask(1);
    }

    public void load()
    {
        string path = "";
        GetFileSysPath(ref path, "interface\\Rollover.ini", null);

        using INI_Reader ini = new();
        if (!ini.open(path, false))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("RolloverTable"))
            {
                continue;
            }
            while (ini.read_value())
            {
                if (ini.is_value("map"))
                {
                    uint ids = (uint)FloatToInt(ini.get_value_float(0));
                    uint rollover = (uint)FloatToInt(ini.get_value_float(1));
                    table.insert(new StdPair<uint, uint>(ids, rollover));
                }
            }
        }
    }

    public void request(ToolTipInfo tip)
    {
        if (!CanShow(this, tip))
        {
            return;
        }
        if (timer > 0.0f)
        {
            return;
        }
        if (!((info.id == tip.id && wasShown) || delay > 0.0f || hoverTime >= ROLLOVER_HOVER_TIME))
        {
            return;
        }

        var it = table.find(tip.ids);
        if (it == table.end())
        {
            return;
        }

        using ToolTipInfo rollover = new();
        rollover.ids = it.Value.second;
        rollover.id = tip.id;
        rollover.text.CopyFrom(tip.text);

        active = true;
        if (info.id == rollover.id)
        {
            visible = true;
            return;
        }

        PlaceAtTop(this);
        info.id = rollover.id;
        visible = true;
        info.ids = rollover.ids;
        if (rollover.ids != 0)
        {
            string loaded = "";
            LoadResourceString(rollover.ids, ref loaded, neuroNetBufferSize);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, loaded);
            set_text(NeuroNet_Text());
        }
        else
        {
            set_text(rollover.text.str);
        }
        move_to(position);
        KnowledgeMap_Learn(rollover.ids);
    }

    public void show(ToolTipInfo tip, float time)
    {
        if (!CanShow(this, tip))
        {
            return;
        }

        active = true;
        if (info.id == tip.id && timer > 0.0f)
        {
            visible = true;
            return;
        }

        PlaceAtTop(this);
        timer = time;
        visible = true;
        info.id = tip.id;
        info.ids = tip.ids;
        if (info.ids != 0)
        {
            string loaded = "";
            LoadResourceString(info.ids, ref loaded, neuroNetBufferSize);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, loaded);
            set_text(NeuroNet_Text());
        }
        else
        {
            set_text(tip.text.str);
        }
        move_to(position);
        KnowledgeMap_Learn(tip.ids);
    }

    public void show(ToolTipInfo tip, float time, float x)
    {
        if (!CanShow(this, tip))
        {
            return;
        }

        active = true;
        if (info.id == tip.id && timer > 0.0f)
        {
            visible = true;
            return;
        }

        position = new Vector(x, ROLLOVER_Y, -1.0f);
        timer = time;
        visible = true;
        info.id = tip.id;
        info.ids = tip.ids;
        if (info.ids != 0)
        {
            string loaded = "";
            LoadResourceString(info.ids, ref loaded, neuroNetBufferSize);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, loaded);
            set_text(NeuroNet_Text());
        }
        else
        {
            set_text(tip.text.str);
        }
        move_to(position);
        KnowledgeMap_Learn(tip.ids);
    }
}

public static partial class Globals
{
    public static void Rollover_Update(double dt)
    {
        if (rolloverWindow != null)
        {
            rolloverWindow.tick(dt);
        }
    }

    public static void Rollover_Request(ToolTipInfo tip)
    {
        if (rolloverWindow != null)
        {
            rolloverWindow.request(tip);
        }
    }

    public static void Rollover_ShowTip(ToolTipInfo tip, float time)
    {
        if (rolloverWindow != null)
        {
            rolloverWindow.show(tip, time);
        }
    }

    public static void Rollover_Show(uint ids, float time)
    {
        if (rolloverWindow != null)
        {
            using ToolTipInfo tip = new();
            tip.id = (int)ids;
            tip.ids = ids;
            rolloverWindow.show(tip, time);
        }
    }

    public static void Rollover_ShowTipAt(ToolTipInfo tip, float time, float x)
    {
        if (rolloverWindow != null)
        {
            rolloverWindow.show(tip, time, x);
        }
    }

    public static void Rollover_ShowAt(uint ids, float time, float x)
    {
        if (rolloverWindow != null)
        {
            using ToolTipInfo tip = new();
            tip.id = (int)ids;
            tip.ids = ids;
            rolloverWindow.show(tip, time, x);
        }
    }

    public static void Rollover_Destroy()
    {
        if (rolloverWindow != null)
        {
            rolloverWindow.on_close();
            rolloverWindow.Delete();
        }
    }

    public static void Rollover_Hide()
    {
        if (rolloverWindow != null)
        {
            rolloverWindow.timer = 0.0f;
            rolloverWindow.visible = false;
        }
    }

    public static void CensusRollover(CensusWriter census)
    {
        census.section("client.rollover");
        census.flag("rollover.window", rolloverWindow != null);
        if (rolloverWindow == null)
        {
            return;
        }
        foreach (ref var e in rolloverWindow.table)
        {
            uint ids = e.first;
            uint rollover = e.second;
            string key = Text.Fit(CFormat.Sprintf("rollover %u", ids), 32 - 1);
            census.integer(key, rollover);
        }
        census.integer("rollover.count", (long)rolloverWindow.table.size());
    }
}

internal static partial class NN_Rollover_cpp
{
    internal static readonly RGBA ROLLOVER_BACK_COLOR = new(0x43, 0x43, 0x43, 0xFF);
    internal static readonly RGBA ROLLOVER_TEXT_COLOR = new(0x87, 0xC3, 0xE0, 0xFF);
    internal const float ROLLOVER_TEXT_SIZE = 0.0011f;
    internal const float ROLLOVER_TEXT_WIDTH = 0.29f;
    internal const float ROLLOVER_Y = 0.385f;
    internal const float ROLLOVER_HOVER_TIME = 0.25f;
    internal const float ROLLOVER_DELAY = 0.5f;
    internal static WINFACTORY<Rollover> factory;
    internal static global::Liberty.Platform.Interop.Point lastMousePosition = new global::Liberty.Platform.Interop.Point { X = 0, Y = 0 };

    internal static void PlaceAtTop(Rollover? window)
    {
        float x = Main_InIntro() ? window!.xAlternate : window!.x;
        window.position = new Vector(x, ROLLOVER_Y, -1.0f);
    }

    internal static bool CanShow(Rollover? window, ToolTipInfo tip)
    {
        if (tip.ids == 0)
        {
            return false;
        }
        if (!Mouse_IsEnabled())
        {
            window!.visible = false;
            return false;
        }
        return PerfOptions.FindCallback("enable_rollover")!.applied >= 0.999;
    }
}
