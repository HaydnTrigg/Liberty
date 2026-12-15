using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class HudCruiseProgress : WindowControl, IHudItem
{
    public TextControl Text;
    public string ChargingText = "";
    public string DisruptedText = "";
    public bool ChargeShown;

    public HudItemState ItemState { get; } = new();

    protected override void Destruct()
    {
        base.Destruct();
        ItemState.Delete();
    }

    internal const StringId IdsCruiseCharging = (StringId)1413;
    internal const StringId IdsCruiseDisrupted = (StringId)1615;

    public HudCruiseProgress()
    {
        ChargingText = "";
        DisruptedText = "";
        Setup(null, null);
        Name = "HUD_CruiseProgress";
        Active = false;
        Type = "HUD_CruiseProgress";
        ChargeShown = false;
    }

    [MemberNotNull(nameof(Text))]
    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Text = CreateText("CruiseProgressText", "SubHeader", new Vector(-0.243f, -0.263f, 0.0f), null, 0.485f, 0.04f,
            StringId.None, TextAlignment.Center, StringId.None, true);
        Text.Block.SetWrap(true);
        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        ResourceStrings.Load(IdsCruiseCharging, ref ChargingText, 48);
        ResourceStrings.Load(IdsCruiseDisrupted, ref DisruptedText, 48);
        return base.Setup(parent, setup);
    }

    public override void Draw()
    {
        string buffer;

        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.Hud))
            return;
        ClientGameObject? player = Space.GetPlayer();
        if (player == null || !Mouse.IsEnabled() || Letterbox.IsOn())
            return;
        Ship? ship = Ship.Cast(player.Link.CommonObject);
        if (ship == null)
            return;
        EngineEquip? engine = EngineEquip.Cast(ship.EquipManager.FindFirst(EquipType.Engine));
        if (engine == null)
            return;

        if (!engine.CruiseEngaged)
        {
            ChargeShown = false;
            return;
        }

        float chargeTime = engine.EngineArchetype().CruiseChargeTime;
        if (chargeTime == 0.0f)
            return;
        float elapsed = engine.CruiseChargeTimeElapsed;
        float charge = elapsed / chargeTime;
        if (charge < 0.0f)
        {
            ChargeShown = false;
            Text.KeepPlace(false, false);
            Text.SetCustomColor(InterfaceColors.Red, true);
            buffer = $"{DisruptedText} - {FloatToInt(global::System.MathF.Ceiling(-elapsed))}";
            Text.ReplaceText(buffer);
            Text.Draw();
        }
        else if (charge < 1.0f)
        {
            Text.KeepPlace(true, !ChargeShown);
            ChargeShown = true;
            Text.SetCustomColor(InterfaceColors.LightBlue, true);
            buffer = $"{ChargingText} - {DoubleToInt(charge * 100.0f + 0.5)}%";
            Text.ReplaceText(buffer);
            Text.Draw();
        }
    }

    public override void Update()
    {
        if (Mouse.IsEnabled() && Space.GetPlayer() != null)
        {
            SetHidden(false);
            Active = true;
        }
        else
            SetHidden(true);
        base.Update();
    }

    public override void UpdateDisabled()
    {
        if (Mouse.IsEnabled() && Space.GetPlayer() != null)
            SetHidden(false);
        base.UpdateDisabled();
    }
}
