
namespace Liberty.Client;
using static Liberty.Client.HUD_CruiseProgress_cpp;

public partial class HUD_CruiseProgress : WinControl, HUDItem
{
    public TextControl? text;
    public string chargingText = "";
    public string disruptedText = "";
    public bool charging;

    public HUDItem_State HUDItem_state { get; } = new();

    protected override void Destruct()
    {
        base.Destruct();
        HUDItem_state.Delete();
    }
}

public partial class HUD_CruiseProgress
{
    public HUD_CruiseProgress()
    {
        text = null;
        chargingText = "";
        disruptedText = "";
        setup(null, 0);
        name = "HUD_CruiseProgress";
        active = false;
        type = "HUD_CruiseProgress";
        charging = false;
    }

    public override bool setup(Win3D? parent, object? param)
    {
        text = create_text("CruiseProgressText", "SubHeader", new Vector(-0.243f, -0.263f, 0.0f), null, 0.485f, 0.04f,
            0, 1, 0, true);
        text!.block!.set_wrap(true);
        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        LoadResourceString(IDS_CRUISE_CHARGING, ref chargingText, 48);
        LoadResourceString(IDS_CRUISE_DISRUPTED, ref disruptedText, 48);
        return base.setup(parent, param);
    }

    public override void draw()
    {
        string buffer;

        if (!ConfigOptionOn(CONFIG_INTERFACE) || !ConfigOptionOn(CONFIG_HUD))
            return;
        GameObject? player = Space_GetPlayer();
        if (player == null || !Mouse_IsEnabled() || Letterbox_IsOn())
            return;
        CShip? ship = CShip.cast(player.CBase_state.cobj);
        if (ship == null)
            return;
        CEEngine? engine = CEEngine.cast(ship.equipManager.FindFirst(EquipType.ENGINE));
        if (engine == null)
            return;

        if (!engine.cruiseEngaged)
        {
            charging = false;
            return;
        }

        float chargeTime = engine.EngineArch()!.cruiseChargeTime;
        if (chargeTime == 0.0f)
            return;
        float elapsed = engine.cruiseChargeTimeElapsed;
        float charge = elapsed / chargeTime;
        if (charge < 0.0f)
        {
            charging = false;
            text!.keep_place(false, false);
            text.set_custom_color(colorRed, true);
            buffer = $"{disruptedText} - {FloatToInt(global::System.MathF.Ceiling(-elapsed))}";
            text.replace_text(buffer);
            text.draw();
        }
        else if (charge < 1.0f)
        {
            text!.keep_place(true, !charging);
            charging = true;
            text.set_custom_color(colorLightBlue, true);
            buffer = $"{chargingText} - {DoubleToInt(charge * 100.0f + 0.5)}%";
            text.replace_text(buffer);
            text.draw();
        }
    }

    public override void update()
    {
        if (Mouse_IsEnabled() && Space_GetPlayer() != null)
        {
            set_hidden(false);
            active = true;
        }
        else
            set_hidden(true);
        base.update();
    }

    public override void update_disabled()
    {
        if (Mouse_IsEnabled() && Space_GetPlayer() != null)
            set_hidden(false);
        base.update_disabled();
    }
}

internal static partial class HUD_CruiseProgress_cpp
{
    internal const uint IDS_CRUISE_CHARGING = 1413;
    internal const uint IDS_CRUISE_DISRUPTED = 1615;
}
