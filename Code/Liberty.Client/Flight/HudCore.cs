using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class HudCore : WindowControl, IHudItem, Event.IHandler
{
    public StaticControl HullBar;
    public StaticControl ShieldBar;
    public StaticControl PowerBar;
    public TextControl VelocityText;
    public TextControl ThrustText;
    public int ShownSpeed;
    public int ShownThrustPercent;
    public StaticControl NumberBoxes;

    public HudItemState ItemState { get; } = new();

    protected override void Destruct()
    {
        Event.IHandler.Destruct(this);
        base.Destruct();
        ItemState.Delete();
    }

    internal const uint PowerBarColor = 0xFFA7A15E;
    internal const uint ShieldBarColor = 0xFF3E3DB5;
    internal const uint HullBarColor = 0xFF782A33;
    internal const StringId IdsHullGauge = (StringId)1136;
    internal const StringId IdsShieldGauge = (StringId)1137;
    internal const StringId IdsPowerGauge = (StringId)1010;
    internal const StringId IdsVelocityHigh = (StringId)1318;

    public HudCore()
    {
        Setup(null, null);
        Name = "HUD_Core";
        Type = "HUD_Core";
        ShownSpeed = -999;
        ShownThrustPercent = -1;
    }

    [MemberNotNull(nameof(HullBar), nameof(ShieldBar), nameof(PowerBar), nameof(VelocityText), nameof(ThrustText),
        nameof(NumberBoxes))]
    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Vector none = new Vector(0.0f, 0.0f, 0.0f);
        Vector barSize = new Vector(0.085f, 0.0055f, 0.0f);

        SetModel("Interface\\hud\\HUD_guagewindow.cmp", null);
        NumberBoxes = CreateStatic("Background2", "Interface\\hud\\HUD_numberboxes.cmp", new Vector(0.005f, -0.365f, -1.0f),
            null, none, false, false, false, true, false, false, 0);
        HullBar = CreateStatic("HealthBar", "Interface\\hud\\HUD_hullgauge.3db", new Vector(0.005f, -0.376f, -1.0f), null,
            barSize, false, false, false, true, false, false, 0);
        HullBar.SetToolTip(IdsHullGauge);
        ShieldBar = CreateStatic("ShieldBar", "Interface\\hud\\HUD_shieldgauge.3db", new Vector(0.005f, -0.366f, -1.0f),
            null, barSize, false, false, false, true, false, false, 0);
        ShieldBar.SetToolTip(IdsShieldGauge);
        PowerBar = CreateStatic("PowerBar", "Interface\\hud\\HUD_energygauge.3db", new Vector(0.005f, -0.355f, -1.0f), null,
            barSize, false, false, false, true, false, false, 0);
        PowerBar.SetToolTip(IdsPowerGauge);
        VelocityText = CreateText("VelocityText", "Normal", new Vector(0.108f, 0.008f, 0.0f), null, 0.056f, 0.03f, StringId.None,
            TextAlignment.Center, StringId.None, true);
        ThrustText = CreateText("ThrustText", "Normal", new Vector(-0.16f, 0.008f, 0.0f), null, 0.056f, 0.03f, StringId.None, TextAlignment.Center,
            StringId.None, true);
        Size = new Vector(0.1f, 0.02f, 0.0f);
        MouseAreaOffset = new Vector(0.005f, 0.0f, 0.0f);
        ((Event.IHandler)this).Add(UserCommand.MinimizeHud);
        SetOffset(new Vector(0.005f, -0.365f, -1.0f));
        MoveTo(Transform.Translation);
        return base.Setup(parent, setup);
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (NeuroNet.IsUnavailable())
            return false;
        if (@event != UserCommand.MinimizeHud || HudStatus.Instance == null || HudTarget.Current == null)
            return false;

        if (!HudStatus.Instance.IsOpen && !HudTarget.Current.IsOpen)
        {
            HudStatus.Instance.Handle(UserCommand.MinimizeHud);
            HudTarget.Current.Handle(UserCommand.MinimizeHud);
        }
        else
        {
            if (HudStatus.Instance.IsOpen)
                HudStatus.Instance.Handle(UserCommand.MinimizeHud);
            if (HudTarget.Current.IsOpen)
                HudTarget.Current.Handle(UserCommand.MinimizeHud);
        }
        NeuroNet.CloseWindow();
        return true;
    }

    public void DrawBar(float y, uint color, float ratio)
    {
        float height = (float)(DisplayManager.ScreenHeight * (1.0 / 192.0));
        float eightSegmentsSpan = (float)(DisplayManager.ScreenWidth * 0.08544921875);
        int segmentSpacing = DoubleToInt(eightSegmentsSpan / 8.0);
        float segmentWidth = (float)(segmentSpacing * 0.8);
        float barLength = (float)(segmentSpacing * 16);
        float halfBarLength = (float)(barLength * 0.5);

        QuadCache.SetGroup(new QuadGroup("core_bars"));
        QuadCache.Batch batch = QuadCache.GetBatch(QuadCache.DefaultImage, QuadBlend.None, false);
        QuadRect rectangle = new QuadRect();
        rectangle.X0 = (float)(DisplayManager.ScreenWidth / 2 - halfBarLength + segmentSpacing * 0.5);
        rectangle.Y0 = (float)(DisplayManager.ScreenHeight * (y / 768.0));
        rectangle.X1 = rectangle.X0 + segmentWidth;
        rectangle.Y1 = rectangle.Y0 + height * 2.0f;
        float end = rectangle.X0 + barLength * ratio;
        if (rectangle.X1 > end)
            rectangle.X1 = end;
        for (int segmentIndex = 0; segmentIndex < 16; segmentIndex++)
        {
            batch.AddQuad(rectangle, QuadCache.DefaultImage.Uv, color);
            rectangle.X0 += segmentSpacing;
            if (rectangle.X0 > end)
                break;
            rectangle.X1 += segmentSpacing;
            if (rectangle.X1 > end)
                rectangle.X1 = end;
        }

        using global::Liberty.Graphics.ScopedRenderState depthFunction = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.Always);
        QuadCache.Flush(RenderHost.Pipeline, QuadCache.CurrentGroupKey);
    }

    public override void Draw()
    {
        string buffer;

        if (Space.IsLoading() || !ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.Hud) || !Mouse.IsEnabled() ||
            Space.GetPlayer() == null || Letterbox.IsOn())
            return;
        NumberBoxes.Draw();
        DrawModel();

        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
            return;
        Ship? ship = Ship.Cast(player.Link.CommonObject);
        if (ship == null)
            return;

        DrawBar(735.0f, PowerBarColor, ship.GetPowerRatio());

        float capacity = 0.0f;
        float strength = 0.0f;
        EquippedObject? @object = EquippedObject.Cast(player.Link.CommonObject);
        if (@object != null)
            HudObjectInfo.GetShieldPoints(@object, out capacity, out strength, out _);
        float shields = 0.0f;
        if (capacity > 0.0f)
        {
            shields = strength / capacity;
            if (shields > 1.0f)
                shields = 1.0f;
        }
        DrawBar(745.0f, ShieldBarColor, shields);

        if (@object == null)
            return;
        DrawBar(755.0f, HullBarColor, @object.GetRelativeHealth());

        float speed;
        if (ship.IsUsingTradelane())
            speed = ship.GetTradelaneSpeed();
        else
        {
            speed = -Vector.Dot(ship.GetOrientation().GetK(), ship.GetVelocity());
            if (ship.IsCruiseActive() && speed > 300.0f)
                speed = 300.0f;
        }
        if (speed > 0.00001f && speed < 1.0f)
            speed = 1.0f;
        else if (speed < -0.00001f && speed > -1.0f)
            speed = -1.0f;

        int value = FloatToInt(speed);
        if (ShownSpeed != value)
        {
            ShownSpeed = value;
            if (value > 999)
                VelocityText.ReplaceTextIds(IdsVelocityHigh);
            else
            {
                buffer = value.ToString(CultureInfo.InvariantCulture);
                VelocityText.SetTextAscii(buffer);
            }
        }

        value = FloatToInt(ship.GetThrustPowerRatio() * 100.0f);
        if (ShownThrustPercent != value)
        {
            ShownThrustPercent = value;
            Rgba color = value < 25 ? InterfaceColors.Red : InterfaceColors.LightBlue;
            ThrustText.SetCustomColor(color, true);
            buffer = $"{value}%";
            ThrustText.SetTextAscii(buffer);
        }

        VelocityText.Draw();
        ThrustText.Draw();
    }
}
