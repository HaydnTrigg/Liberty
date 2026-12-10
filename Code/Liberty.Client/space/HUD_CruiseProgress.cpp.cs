
namespace Liberty.Client;
using static Liberty.Client.HUD_CruiseProgress_cpp;

public partial class HUD_CruiseProgress : WinControl, HUDItem
{
    public TextControl? text;
    public string chargingText { get; set => field = Text.Fit(value, 47); } = "";
    public string disruptedText { get; set => field = Text.Fit(value, 47); } = "";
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
    public HUD_CruiseProgress(INI_Reader ini)
    {
        text = null;
        chargingText = "";
        disruptedText = "";
        HUDItem_state.name = "HUD_CruiseProgress";
        setup(null, 0);
        name = "HUD_CruiseProgress";
        active = false;
        type = "HUD_CruiseProgress";
        charging = false;
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        text = create_text("CruiseProgressText", "SubHeader", new Vector(-0.243f, -0.263f, 0.0f), null, 0.485f, 0.04f,
            0.9f, 0, 1, 0, true);
        text!.block!.set_wrap(true);
        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        string loaded = chargingText;
        LoadResourceString(IDS_CRUISE_CHARGING, ref loaded, 48);
        chargingText = loaded;
        loaded = disruptedText;
        LoadResourceString(IDS_CRUISE_DISRUPTED, ref loaded, 48);
        disruptedText = loaded;
        return base.setup(parent, param);
    }

    public override void draw()
    {
        string buffer;

        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_HUD) == 0)
            return;
        GameObject? player = Space_GetPlayer();
        if (player == null || !Mouse_IsEnabled() || Letterbox_IsOn())
            return;
        CShip? ship = CShip.cast(player.CBase_state.cobj);
        if (ship == null)
            return;
        CEEngine? engine = CEEngine.cast(ship.equipManager.FindFirst(CEquip.ENGINE_TYPE));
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
            text.handle_message(WIN_SET_COLOR, MsgArg.Of(colorRed), 1);
            buffer = Text.Fit(CFormat.Swprintf("%ls - %d", disruptedText, FloatToInt(global::System.MathF.Ceiling(-elapsed))), 63);
            text.handle_message(TEXT_SET_TEXT, buffer, 0);
            text.draw();
        }
        else if (charge < 1.0f)
        {
            text!.keep_place(true, !charging);
            charging = true;
            text.handle_message(WIN_SET_COLOR, MsgArg.Of(colorLightBlue), 1);
            buffer = Text.Fit(CFormat.Swprintf("%ls - %d%%", chargingText, DoubleToInt(charge * 100.0f + 0.5)), 63);
            text.handle_message(TEXT_SET_TEXT, buffer, 0);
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
    internal static HUDFACTORY<HUD_CruiseProgress> factory;
    internal const uint IDS_CRUISE_CHARGING = 1413;
    internal const uint IDS_CRUISE_DISRUPTED = 1615;
}
