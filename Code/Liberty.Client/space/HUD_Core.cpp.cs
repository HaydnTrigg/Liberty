
namespace Liberty.Client;
using static Liberty.Client.HUD_Core_cpp;

public partial class HUD_Core : WinControl, HUDItem, Event.Handler
{
    public StaticControl? healthBar;
    public StaticControl? shieldBar;
    public StaticControl? powerBar;
    public TextControl? velocityText;
    public TextControl? thrustText;
    public int velocity;
    public int thrust;
    public StaticControl? background;

    public HUDItem_State HUDItem_state { get; } = new();

    protected override void Destruct()
    {
        Event.Handler.Destruct(this);
        base.Destruct();
        HUDItem_state.Delete();
    }
}

public partial class HUD_Core
{
    public HUD_Core(INI_Reader ini)
    {
        HUDItem_state.name = "Core";
        setup(null, 0);
        name = "HUD_Core";
        type = "HUD_Core";
        velocity = -999;
        thrust = -1;
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        Vector none = new Vector(0.0f, 0.0f, 0.0f);
        Vector barSize = new Vector(0.085f, 0.0055f, 0.0f);

        set_model("Interface\\hud\\HUD_guagewindow.cmp", null);
        background = create_static("Background2", "Interface\\hud\\HUD_numberboxes.cmp", new Vector(0.005f, -0.365f, -1.0f),
            null, none, false, false, false, true, false, false, true, 0, 0, false, none);
        healthBar = create_static("HealthBar", "Interface\\hud\\HUD_hullgauge.3db", new Vector(0.005f, -0.376f, -1.0f), null,
            barSize, false, false, false, true, false, false, true, 0, 0, false, none);
        healthBar!.handle_message(WIN_SET_TOOLTIP, IDS_HULL_GAUGE, 0);
        shieldBar = create_static("ShieldBar", "Interface\\hud\\HUD_shieldgauge.3db", new Vector(0.005f, -0.366f, -1.0f),
            null, barSize, false, false, false, true, false, false, true, 0, 0, false, none);
        shieldBar!.handle_message(WIN_SET_TOOLTIP, IDS_SHIELD_GAUGE, 0);
        powerBar = create_static("PowerBar", "Interface\\hud\\HUD_energygauge.3db", new Vector(0.005f, -0.355f, -1.0f), null,
            barSize, false, false, false, true, false, false, true, 0, 0, false, none);
        powerBar!.handle_message(WIN_SET_TOOLTIP, IDS_POWER_GAUGE, 0);
        velocityText = create_text("VelocityText", "Normal", new Vector(0.108f, 0.008f, 0.0f), null, 0.056f, 0.03f, 1.0f, 0,
            1, 0, true);
        thrustText = create_text("ThrustText", "Normal", new Vector(-0.16f, 0.008f, 0.0f), null, 0.056f, 0.03f, 1.0f, 0, 1,
            0, true);
        size = new Vector(0.1f, 0.02f, 0.0f);
        mouseAreaOffset = new Vector(0.005f, 0.0f, 0.0f);
        ((Event.Handler)this).add(USER_MINIMIZE_HUD);
        set_offset(new Vector(0.005f, -0.365f, -1.0f));
        move_to(transform.Translation);
        return base.setup(parent, param);
    }

    public virtual bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable())
            return false;
        if (@event != USER_MINIMIZE_HUD || hudStatus == null || hudTarget == null)
            return false;

        if (!hudStatus.shown && !hudTarget.shown)
        {
            hudStatus.handle(USER_MINIMIZE_HUD);
            hudTarget.handle(USER_MINIMIZE_HUD);
        }
        else
        {
            if (hudStatus.shown)
                hudStatus.handle(USER_MINIMIZE_HUD);
            if (hudTarget.shown)
                hudTarget.handle(USER_MINIMIZE_HUD);
        }
        NeuroNet_CloseWindow();
        return true;
    }

    public void draw_bar(float y, uint color, float ratio)
    {
        float height = (float)(screenHeight * (1.0 / 192.0));
        float total = (float)(screenWidth * 0.08544921875);
        int segment = DoubleToInt(total / 8.0);
        float width = (float)(segment * 0.8);
        float length = (float)(segment * 16);
        float half = (float)(length * 0.5);

        QuadCache.SetGroup(new QuadGroup("core_bars"));
        QuadCache.Batch? batch = QuadCache.GetBatch(QuadCache.defaultImage, 0, false);
        QuadRect rect = new QuadRect();
        rect.x0 = (float)(screenWidth / 2 - half + segment * 0.5);
        rect.y0 = (float)(screenHeight * (y / 768.0));
        rect.x1 = rect.x0 + width;
        rect.y1 = rect.y0 + height * 2.0f;
        float end = rect.x0 + length * ratio;
        if (rect.x1 > end)
            rect.x1 = end;
        for (int i = 0; i < 16; i++)
        {
            batch!.add_quad(rect, QuadCache.defaultImage.uv, color);
            rect.x0 += segment;
            if (rect.x0 > end)
                break;
            rect.x1 += segment;
            if (rect.x1 > end)
                rect.x1 = end;
        }

        using ScopedRenderState zfunc = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        QuadCache.Flush(ClientDALib.Pipeline, QuadCache.currentGroupKey);
    }

    public override void draw()
    {
        string buffer;

        if (Space_IsLoading() || GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_HUD) == 0 || !Mouse_IsEnabled() ||
            Space_GetPlayer() == null || Letterbox_IsOn())
            return;
        background!.draw();
        draw_model();

        GameObject? player = Space_GetPlayer();
        if (player == null)
            return;
        CShip? ship = CShip.cast(player.CBase_state.cobj);
        if (ship == null)
            return;

        draw_bar(735.0f, POWER_BAR_COLOR, ship.get_power_ratio());

        float capacity = 0.0f;
        float strength = 0.0f;
        CEqObj? @object = CEqObj.cast(player.CBase_state.cobj);
        if (@object != null)
            HUD_GetShieldPoints(@object, ref capacity, ref strength, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<bool>());
        float shields = 0.0f;
        if (capacity > 0.0f)
        {
            shields = strength / capacity;
            if (shields > 1.0f)
                shields = 1.0f;
        }
        draw_bar(745.0f, SHIELD_BAR_COLOR, shields);

        if (@object == null)
            return;
        draw_bar(755.0f, HULL_BAR_COLOR, @object.get_relative_health());

        float speed;
        if (ship.is_using_tradelane())
            speed = ship.get_tradelane_speed();
        else
        {
            speed = -Vector.Dot(ship.get_orientation().GetK(), ship.get_velocity());
            if (ship.is_cruise_active() && speed > 300.0f)
                speed = 300.0f;
        }
        if (speed > 0.00001f && speed < 1.0f)
            speed = 1.0f;
        else if (speed < -0.00001f && speed > -1.0f)
            speed = -1.0f;

        int value = FloatToInt(speed);
        if (velocity != value)
        {
            velocity = value;
            if (value > 999)
                velocityText!.handle_message(TEXT_SET_IDS, IDS_VELOCITY_HIGH, 0);
            else
            {
                buffer = CFormat.Sprintf("%d", value);
                velocityText!.set_text_ascii(buffer);
            }
        }

        value = FloatToInt(ship.get_thrust_power_ratio() * 100.0f);
        if (thrust != value)
        {
            thrust = value;
            RGBA color = value < 25 ? colorRed : colorLightBlue;
            thrustText!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
            buffer = CFormat.Sprintf("%d%%%%", value);
            thrustText.set_text_ascii(buffer);
        }

        velocityText!.draw();
        thrustText!.draw();
        post_draw();
    }
}

public static partial class Globals
{
    public static void HUD_GetShieldPoints(CEqObj? @object, ref float capacity, ref float strength, ref bool active)
    {
        capacity = 0.0f;
        strength = 0.0f;
        if (@object!.get_id() == NoShieldsID())
            return;

        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.SHIELD_TYPE);
        for (CEquip? equip = @object.equipManager.Traverse(traverser); equip != null;
            equip = @object.equipManager.Traverse(traverser))
        {
            CEShield? shield = CEShield.cast(equip);
            if (shield == null)
                continue;

            float max = shield.GetMaxHitPoints();
            float offline = (float)FloatToInt(shield.GetOfflineThreshold() * max);
            float points = max - offline;
            if (points < 0.0f)
                points = 0.0f;
            capacity += points;
            if (shield.IsActive() && !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref active))
                active = true;
            if (shield.IsFunctioning())
            {
                points = shield.GetHitPoints() - offline;
                if (points < 0.0f)
                    points = 0.0f;
                strength += points;
            }
        }
    }

    public static bool HUD_IsUnvisitedSolar(CSimple? @object)
    {
        GameObject? client = ObjDB_FindByID(@object!.get_id(), (int)OBJDB_ANY);
        if (client != null)
        {
            uint type = 0;
            client.get_type(ref type);
            if ((type & (OBJ_SOLARS | OBJ_SHIPS | OBJ_LOOT)) != 0 && ((Simple)client).listed)
                return false;
        }
        CSolar? solar = CSolar.cast((CObject?)@object);
        if (solar != null)
        {
            byte visit = solar.GetVisitValue();
            byte state = 0;
            Player_GetVisitedState(@object.get_id(), ref state);
            if (((state | visit) & VISITED_SEEN) == 0)
                return true;
        }
        return false;
    }

    public static byte HUD_GetVisitFlags(CSimple? @object)
    {
        CSolar? solar = CSolar.cast((CObject?)@object);
        if (solar != null)
        {
            byte visit = solar.GetVisitValue();
            byte state = 0;
            Player_GetVisitedState(solar.get_id(), ref state);
            return (byte)(state | visit);
        }
        return VISITED_SEEN;
    }

    public static uint HUD_GetTypeName(CSimple? @object)
    {
        uint type = @object!.get_type();
        if ((type & OBJ_MOON) != 0)
            return IDS_TYPE_MOON;
        if ((type & OBJ_PLANET) != 0)
            return IDS_TYPE_PLANET;
        if ((type & OBJ_SUN) != 0)
            return IDS_TYPE_SUN;
        if ((type & (OBJ_SATELLITE | OBJ_MISSION_SATELLITE)) != 0)
            return IDS_TYPE_SATELLITE;
        if ((type & OBJ_JUMP_GATE) != 0)
            return IDS_TYPE_JUMP_GATE;
        if ((type & OBJ_TRADELANE_RING) != 0)
            return IDS_TYPE_TRADELANE_RING;
        if ((type & OBJ_STATION) != 0)
            return IDS_TYPE_STATION;
        return IDS_TYPE_OTHER;
    }
}

internal static partial class HUD_Core_cpp
{
    internal static HUDFACTORY<HUD_Core> factory;
    internal const uint POWER_BAR_COLOR = 0xFFA7A15E;
    internal const uint SHIELD_BAR_COLOR = 0xFF3E3DB5;
    internal const uint HULL_BAR_COLOR = 0xFF782A33;
    internal const uint IDS_HULL_GAUGE = 1136;
    internal const uint IDS_SHIELD_GAUGE = 1137;
    internal const uint IDS_POWER_GAUGE = 1010;
    internal const uint IDS_VELOCITY_HIGH = 1318;
    internal const uint IDS_TYPE_MOON = 1184;
    internal const uint IDS_TYPE_PLANET = 1185;
    internal const uint IDS_TYPE_SUN = 1186;
    internal const uint IDS_TYPE_SATELLITE = 1187;
    internal const uint IDS_TYPE_JUMP_GATE = 1188;
    internal const uint IDS_TYPE_TRADELANE_RING = 1189;
    internal const uint IDS_TYPE_STATION = 1190;
    internal const uint IDS_TYPE_OTHER = 1191;

    internal static uint NoShieldsID_id;
    internal static bool NoShieldsID_id_guard;

    internal static uint NoShieldsID()
    {
        if (!NoShieldsID_id_guard)
        {
            NoShieldsID_id = CreateID("Ku07_02");
            NoShieldsID_id_guard = true;
        }
        return NoShieldsID_id;
    }
}
