using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class HudManeuvers : WindowControl, IHudItem, Event.IHandler, IRequestCallback
{
    public ButtonControl?[] Buttons = new ButtonControl?[4];

    public List<Maneuver> Maneuvers = [];

    public int FormationRequestState;

    public Watcher<SpaceObject> FormationTarget = new();

    public float TrailDistance;

    public int FrameButtonCount;

    public StaticControl? Frame;

    public StaticControl? Tab;

    public int TabModel;

    public ButtonControl? CruiseButton;

    public WindowSize FrameSize = new();

    public WindowSize TabSize = new();

    public float ThrottleRate;

    public HudItemState ItemState { get; } = new();

    public HudManeuvers(IniFileReader ini)
    {
        Instance = this;
        while (ini.ReadValue())
        {
            if (!ini.IsValue("maneuver"))
                continue;
            Maneuver maneuver = new Maneuver();
            maneuver.Nickname = ini.GetValueString(0)!;
            maneuver.ToolTipId = FloatToInt(ini.GetValueFloat(1));
            maneuver.IconName = ini.GetValueString(3)!;
            uint key = 0;
            maneuver.KeyEvent = NameValue.Find(s_maneuverKeys, maneuver.Nickname, ref key, 4) ? (int)key : 0;
            maneuver.Behavior = BehaviorTypes.GetBehaviorId(maneuver.Nickname);
            maneuver.LitIconName = ini.GetValueString(4)!;
            maneuver.Icon = ButtonIcons.Find(maneuver.IconName);
            maneuver.LitIcon = ButtonIcons.Find(maneuver.LitIconName);
            Maneuvers.Add(maneuver);
        }
        Setup(null, 0);
        Name = "HUD_Maneuvers";
        Type = "HUD_Maneuvers";
        FormationRequestState = 0;
        FormationTarget.CopyFrom((SpaceObject?)null);
        TrailDistance = TrailDistanceStart;
        FrameButtonCount = 0;
        ThrottleRate = 0.0f;
        TabModel = 1;
    }

    protected override void Destruct()
    {
        Instance = null;
        FormationTarget.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
        ItemState.Delete();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        Frame = CreateStatic("ManeuverFrame", "Interface\\HUD\\HUD_maneuverbox9.cmp", new Vector(0.0f, 0.176f, -0.5f), null,
            new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        FrameButtonCount = 9;
        FrameSize.Set(Frame!.Object);

        for (int buttonIndex = 0; buttonIndex < 4; buttonIndex++)
        {
            Buttons[buttonIndex] = null;
            if (buttonIndex >= Maneuvers.Count)
                continue;
            string name = $"ManeuverButton{buttonIndex}";
            Maneuver maneuver = Maneuvers[buttonIndex];
            ButtonControl? button = CreateButtonControl(name, maneuver.IconName, null, "ui_select_item", null,
                s_buttonPositions[buttonIndex], null, new Vector(0.014f, 0.014f, 0.0f), false, false, maneuver.ToolTipId, 0,
                maneuver.KeyEvent);
            Buttons[buttonIndex] = button;
            button!.HomePosition = s_buttonPositions[buttonIndex];
            button.Hide();
        }

        Tab = CreateStatic("ManeuverTab", s_tabModel, new Vector(0.0f, 0.292f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false,
            false, false, true, false, false, 0);
        Tab!.Hide();
        TabSize.Set(Tab.Object);

        CruiseButton = CreateButtonControl("ManeuverCruiseButton", "interface\\HUD\\hud_mnvrwarp.3db", null,
            "ui_select_item", null, new Vector(0.0f, 0.297f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false,
            3065, 0, UserCommand.Cruise);
        CruiseButton!.Hide();

        foreach (int @event in s_maneuverEvents)
            ((Event.IHandler)this).Add(@event);

        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        return base.Setup(parent, argument);
    }

    public virtual bool Handle(int @event)
    {
        if (@event == UserCommand.ManeuverBrakeReverse && !KeyMap.GetState()!.Down)
        {
            PlayerControls.SetBrakeReverse(false);
            return true;
        }

        if (NeuroNet.IsUnavailable() || Letterbox.IsOn())
        {
            if (IsSlideKey(@event) && !KeyMap.GetState()!.Down)
            {
                PlayerControls.StrafeBurst(0);
                return true;
            }
            return false;
        }

        BehaviorManager? behavior = ExistingPlayerBehavior();
        if (behavior == null)
            return false;
        int current = behavior.CurrentBehavior;

        switch (@event)
        {
            case UserCommand.ManeuverTrailCloser:
                if (current == BehaviorTypes.Trail)
                {
                    TrailDistance -= TrailDistanceStep;
                    if (TrailDistance < TrailDistanceMin)
                        TrailDistance = TrailDistanceMin;
                    PlayerControls.SetDirection(0.0f, 0.0f, TrailDistance);
                }
                return true;

            case UserCommand.ManeuverTrailFarther:
                if (current == BehaviorTypes.Trail)
                {
                    TrailDistance += TrailDistanceStep;
                    if (TrailDistance > TrailDistanceMax)
                        TrailDistance = TrailDistanceMax;
                    PlayerControls.SetDirection(0.0f, 0.0f, TrailDistance);
                }
                return true;

            case UserCommand.ManeuverCorkscrewEvade:
                StartManeuver(BehaviorTypes.Evade, false);
                return true;

            case UserCommand.ManeuverSlideEvadeLeft:
            case UserCommand.ManeuverSlideEvadeRight:
            case UserCommand.ManeuverSlideEvadeUp:
            case UserCommand.ManeuverSlideEvadeDown:
                if (KeyMap.GetState()!.Down)
                    PlayerControls.StrafeBurst(StrafeDirection(@event));
                else if (KeyMap.IsCommandKeyDown(UserCommand.ManeuverSlideEvadeLeft))
                    PlayerControls.StrafeBurst(StrafeDirection(UserCommand.ManeuverSlideEvadeLeft));
                else if (KeyMap.IsCommandKeyDown(UserCommand.ManeuverSlideEvadeRight))
                    PlayerControls.StrafeBurst(StrafeDirection(UserCommand.ManeuverSlideEvadeRight));
                else if (KeyMap.IsCommandKeyDown(UserCommand.ManeuverSlideEvadeUp))
                    PlayerControls.StrafeBurst(StrafeDirection(UserCommand.ManeuverSlideEvadeUp));
                else if (KeyMap.IsCommandKeyDown(UserCommand.ManeuverSlideEvadeDown))
                    PlayerControls.StrafeBurst(StrafeDirection(UserCommand.ManeuverSlideEvadeDown));
                else
                    PlayerControls.StrafeBurst(0);
                return true;

            case UserCommand.Cruise:
                PlayerControls.SetCruise(!PlayerControls.IsCruiseEngaged());
                return true;

            case UserCommand.Cancel:
            {
                if (NeuroNet.IsWindowOpen())
                    return false;

                if (!HudStatus.Instance!.RearView && HudStatus.Instance.TurretView)
                {
                    KeyMap.SendEvent(UserCommand.AutoTurret, false);
                    return true;
                }

                Ship? ship = Ship.Cast(Space.GetPlayer());
                if (ship != null && !ship.IsLaunching())
                {
                    int running = ship.GetBehaviorInterface()!.CurrentBehavior;
                    bool canceled = false;
                    if (running != BehaviorTypes.None && running != BehaviorTypes.FreeFlight)
                    {
                        if (!StartManeuver(BehaviorTypes.FreeFlight, false))
                            return false;
                        canceled = true;
                    }
                    if (PlayerControls.IsCruiseEngaged())
                    {
                        PlayerControls.SetCruise(false);
                        canceled = true;
                    }
                    if (canceled)
                        Messaging.Say(NicknameId.Create("cancelled"));
                }
                return true;
            }

            case UserCommand.ManeuverEngineKill:
                PlayerControls.SetEngineEngaged(!PlayerControls.IsEngineActive());
                return true;

            case UserCommand.ManeuverBrakeReverse:
                PlayerControls.SetBrakeReverse(KeyMap.GetState()!.Down);
                return true;

            case UserCommand.IncreaseThrottle:
                ThrottleRate = KeyMap.GetState()!.Down ? 1.0f : 0.0f;
                return true;

            case UserCommand.DecreaseThrottle:
                if (PlayerControls.IsCruiseEngaged())
                    PlayerControls.SetCruise(false);
                ThrottleRate = KeyMap.GetState()!.Down ? -1.0f : 0.0f;
                return true;

            case UserCommand.Wheel:
                if (Mouse.Wheel < 0)
                {
                    float throttle = PlayerControls.GetThrottle() - ThrottleWheelStep;
                    if (throttle < 0.0f)
                        throttle = 0.0f;
                    PlayerControls.SetThrottle(throttle);
                }
                else if (Mouse.Wheel > 0)
                {
                    float throttle = PlayerControls.GetThrottle() + ThrottleWheelStep;
                    if (throttle > 1.0f)
                        throttle = 1.0f;
                    PlayerControls.SetThrottle(throttle);
                }
                return true;

            case UserCommand.ManeuverTrail:
            case UserCommand.ManeuverEvade:
            case UserCommand.ManeuverDock:
            case UserCommand.ManeuverGoto:
            case UserCommand.ManeuverFace:
            case UserCommand.ManeuverDrasticEvade:
            case UserCommand.ManeuverFormation:
            case UserCommand.ManeuverStrafe:
            case UserCommand.ManeuverFreeFlight:
                for (int buttonIndex = 0; buttonIndex < 4; buttonIndex++)
                {
                    if (Buttons[buttonIndex] != null && Maneuvers[buttonIndex].KeyEvent == @event)
                    {
                        ChooseManeuver(Maneuvers[buttonIndex]);
                        break;
                    }
                }
                return true;

            default:
                return false;
        }
    }

    public override void UpdateDisabled()
    {
        if (Mouse.IsEnabled() && Space.GetPlayer() != null && !Letterbox.IsOn())
            SetHidden(false);
        base.UpdateDisabled();
    }

    public override void Update()
    {
        if (ThrottleRate != 0.0f)
        {
            float throttle = PlayerControls.GetThrottle() + (float)(FrameTiming.GetDelta() * ThrottleRate);
            if (throttle > 1.0f)
                throttle = 1.0f;
            if (throttle < 0.0f)
                throttle = 0.0f;
            PlayerControls.SetThrottle(throttle);
        }
        if (Mouse.IsEnabled() && ClientConfig.IsOptionOn(ConfigOption.Interface) && ClientConfig.IsOptionOn(ConfigOption.Hud) &&
            Space.GetPlayer() != null && !Letterbox.IsOn())
            UpdateButtons();
        else
            SetHidden(true);
        base.Update();
    }

    public override void Draw()
    {
        if (Space.IsLoading())
            return;

        if (PerformanceOptions.FindCallback("autohide_maneuver_bar")!.Applied > 0.999)
        {
            if (!FrameSize.Hit(AreaTransform(Frame), WindowManager.GetMousePosition()) &&
                !TabSize.Hit(AreaTransform(Tab), WindowManager.GetMousePosition()))
                return;
        }
        base.Draw();
    }

    public void UpdateButtons()
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
            return;
        BehaviorManager behavior = Ship.Cast(player)!.GetBehaviorInterface()!;
        int current = behavior.CurrentBehavior;

        int[] order = new int[] { 0, 2, 1, 3 };
        int shown = 0;
        foreach (int buttonIndex in order)
        {
            ButtonControl? button = Buttons[buttonIndex];
            if (button == null)
                continue;
            Maneuver maneuver = Maneuvers[buttonIndex];
            bool offered = (maneuver.Behavior != BehaviorTypes.None && maneuver.Behavior != BehaviorTypes.DrasticEvade) ||
                current == maneuver.Behavior;
            bool allowed = behavior.ExternalPlayerEvaluate(maneuver.Behavior) != EvaluateResult.Refused ||
                (maneuver.Behavior == BehaviorTypes.Dock && IsLaneDisrupted()) || current == maneuver.Behavior;
            shown++;
            button.Show();
            if (offered && allowed)
            {
                button.SetCustomColor(InterfaceColors.Gray, false);
                bool lit = maneuver.Behavior == current;
                button.SetSelected(lit);
                if ((lit || (!NeuroNet.IsUnavailable() && button.HitTest(WindowManager.GetMousePosition()))) &&
                    maneuver.LitIconName.Length != 0)
                {
                    button.SetModel(maneuver.LitIconName, null);
                    button.Icon = maneuver.LitIcon;
                }
                else
                {
                    button.SetModel(maneuver.IconName, null);
                    button.Icon = maneuver.Icon;
                }
            }
            else
            {
                button.SetModel(maneuver.LitIconName, null);
                button.Icon = maneuver.LitIcon;
                button.SetCustomColor(InterfaceColors.Gray, true);
            }
        }

        SetFrameModel(shown);
        float x = (shown & 1) != 0 ? 0.0f : 0.02f;
        x -= shown / 2 * 0.04f;
        foreach (ButtonControl? button in Buttons)
        {
            if (button != null && button.Visible)
            {
                Vector offset = new Vector(x, 0.1777f, 0.5f);
                button.SetModelOffset(offset);
                x += 0.04f;
            }
        }
        ShowTab(current);
    }

    public void ShowTab(int current)
    {
        if (current != BehaviorTypes.FreeFlight && current != BehaviorTypes.Goto && current != BehaviorTypes.Trail &&
            current != BehaviorTypes.Evade && current != BehaviorTypes.Dock)
        {
            Tab!.Hide();
            CruiseButton!.Hide();
            return;
        }

        Tab!.Show();
        int index = 0;
        if (current == BehaviorTypes.Goto)
            index = 1;
        else if (current == BehaviorTypes.Dock)
            index = 2;
        Vector offset = new Vector(0.0f, 0.0f, 0.0f);
        if (Buttons[index] != null)
        {
            offset = Buttons[index]!.Offset;
        }
        if (TabModel != 1)
        {
            TabModel = 1;
            Tab.SetModel(s_tabModel, null);
            TabSize.Set(Tab.Object);
        }
        offset.X *= 2.0f;
        offset.Y = 0.2938f;
        offset.Z = -1.0f;
        Tab.SetModelOffset(offset);

        CruiseButton!.Show();
        if (current != BehaviorTypes.Goto && current != BehaviorTypes.FreeFlight && current != BehaviorTypes.Dock)
            offset.X -= 0.032f;
        offset.Y = 0.297f;
        offset.Z = 0.0f;
        CruiseButton.SetModelOffset(offset);
        CruiseButton.SetSelected(PlayerControls.IsCruiseEngaged());
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked && Space.GetPlayer() != null)
        {
            for (int buttonIndex = 0; buttonIndex < 4; buttonIndex++)
            {
                if (Buttons[buttonIndex] == sender)
                {
                    ChooseManeuver(Maneuvers[buttonIndex]);
                    break;
                }
            }
        }
        return false;
    }

    public bool StartManeuver(int maneuver, bool formationRequestAnswered)
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship == null)
            return false;
        BehaviorManager behavior = ship.GetBehaviorInterface()!;
        bool result = false;
        DirectiveInfo directive = new DirectiveInfo();
        directive.Behavior = maneuver;
        directive.FireWeapons = 0;
        directive.Kind = 1;

        switch (maneuver)
        {
            case BehaviorTypes.None:
            case BehaviorTypes.FreeFlight:
            {
                DirectiveInfo cancel = new DirectiveInfo();
                cancel.FireWeapons = 0;
                cancel.Kind = 1;
                cancel.Behavior = BehaviorTypes.FreeFlight;
                result = behavior.SetCurrentDirective(cancel, null);
                PlayerControls.ResetDirection();
                break;
            }

            case BehaviorTypes.Trail:
            {
                SpaceObject? target = ship.GetTarget();
                if (target == null)
                    return false;
                ShipAi.TrailDirective operation = new ShipAi.TrailDirective();
                operation.Target = target.GetId();
                operation.Distance = TrailDistance;
                result = behavior.SetCurrentDirective(directive, operation);
                break;
            }

            case BehaviorTypes.Strafe:
            {
                SpaceObject? target = ship.GetTarget();
                if (target == null)
                    return false;
                ShipAi.StrafeDirective operation = new ShipAi.StrafeDirective();
                operation.Target = target.GetId();
                result = behavior.SetCurrentDirective(directive, operation);
                break;
            }

            case BehaviorTypes.Face:
            {
                ShipAi.FaceDirective operation = new ShipAi.FaceDirective();
                SpaceObject? target = ship.GetTarget();
                if (target != null)
                {
                    operation.Target = target.GetId();
                    operation.FaceType = 1;
                }
                else
                {
                    operation.FaceType = 2;
                    operation.Position = ship.GetOrientation().GetK() * -FaceAhead + ship.GetPosition();
                    operation.Target = 0;
                }
                operation.EngineKill = true;
                result = behavior.SetCurrentDirective(directive, operation);
                break;
            }

            case BehaviorTypes.Goto:
            {
                ShipAi.GotoDirective operation = new ShipAi.GotoDirective();
                operation.KeepMoving = false;
                SpaceObject? target = ship.GetTarget();
                if (target != null)
                {
                    operation.GotoType = 0;
                    operation.Target = target.GetId();
                    float radius = 0.0f;
                    Vector center = default;
                    target.GetPhysicalRadius(ref radius, ref center);
                    ObjectType type = ObjectType.None;
                    float factor = 1.0f;
                    target.QueryObjectType(ref type);
                    if ((type & (ObjectType.Fighter | ObjectType.Freighter)) != 0)
                        factor = 5.0f;
                    else if ((type & (ObjectType.Gunboat | ObjectType.Transport)) != 0)
                        factor = 2.0f;
                    else if ((type & (ObjectType.Cruiser | ObjectType.Capital | ObjectType.Mining)) != 0)
                        factor = 1.0f;
                    else if ((type & (ObjectType.Moon | ObjectType.Planet | ObjectType.Sun | ObjectType.BlackHole)) != 0)
                        factor = 0.5f;
                    else if ((type & ObjectType.Solars) != 0)
                        factor = 1.0f;
                    operation.Range = factor * radius;
                    if (operation.Range < 100.0f)
                        operation.Range = 100.0f;
                    if (type == ObjectType.Waypoint)
                        operation.Range = 100.0f;
                    else if (type == ObjectType.TradelaneRing)
                        operation.Range = 750.0f;
                }
                else
                {
                    operation.GotoType = 1;
                    operation.Position = ship.GetOrientation().GetK() * -GotoAhead + ship.GetPosition();
                    operation.Range = 500.0f;
                }
                result = behavior.SetCurrentDirective(directive, operation);
                if (target == null)
                    PlayerControls.ResetDirection();
                break;
            }

            case BehaviorTypes.Formation:
            {
                if (formationRequestAnswered)
                {
                    ShipAi.FormationDirective operation = new ShipAi.FormationDirective();
                    behavior.SetCurrentDirective(directive, operation);
                    break;
                }
                if (FormationRequestState == 1)
                    break;
                FormationTarget.CopyFrom(ship.GetTarget());
                if (FormationTarget.Get() != null)
                {
                    SpaceObject? leader = null;
                    FormationTarget.Get()!.GetFormationLeader(ref leader);
                    if (leader != null)
                        FormationTarget.CopyFrom(leader);
                    FormationRequestState = 1;
                    if (behavior.CurrentBehavior == BehaviorTypes.Dock)
                    {
                        directive.Kind = 0;
                        behavior.SetCurrentDirective(directive, null);
                    }
                    uint leaderId = FormationTarget.Get()!.GetId();
                    const uint RequestParameter = 0;
                    ItemState.Target.Get()!.RequestEvent(RequestFormation, leaderId, RequestParameter, false, this);
                }
                return true;
            }

            case BehaviorTypes.Dock:
            {
                SpaceObject? target = ship.GetTarget();
                if (target == null)
                    return false;
                ShipAi.DockDirective operation = new ShipAi.DockDirective();
                operation.Target = target.GetId();
                result = behavior.SetCurrentDirective(directive, operation);
                break;
            }

            case BehaviorTypes.Cruise:
            case BehaviorTypes.Loot:
                result = behavior.SetCurrentDirective(directive, null);
                break;
        }

        SpaceObject? shipTarget = ship.GetTarget();
        if (shipTarget != null)
        {
            SetManeuverRequest request = new SetManeuverRequest();
            request.Target = ItemState.Target.Get()!.GetId();
            request.Ship = shipTarget.GetId();
            request.Maneuver = (uint)maneuver;
            ClientMain.Server!.SetManeuver(Player.ClientId, request);
        }
        return result;
    }

    public virtual bool Response(uint type, uint response, uint argument)
    {
        if (type == RequestFormation)
        {
            if (response == 0)
            {
                FormationRequestState = 2;
                StartManeuver(BehaviorTypes.Formation, true);
            }
            else if (response == unchecked((uint)-1))
                FormationRequestState = 2;
            else
            {
                FormationRequestState = 3;
                StartManeuver(BehaviorTypes.None, false);
            }
        }
        return false;
    }

    public void ChooseManeuver(Maneuver maneuver)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null || NeuroNet.IsUnavailable())
            return;

        if (maneuver.Behavior == BehaviorTypes.None)
        {
            StartManeuver(BehaviorTypes.None, false);
            Messaging.Say(NicknameId.Create("cancelled"));
            return;
        }

        BehaviorManager behavior = Ship.Cast(player)!.GetBehaviorInterface()!;
        int current = behavior.CurrentBehavior;
        if (current == maneuver.Behavior)
        {
            if (current != BehaviorTypes.None && current != BehaviorTypes.FreeFlight)
                StartManeuver(maneuver.Behavior, false);
            return;
        }

        if (behavior.ExternalPlayerEvaluate(maneuver.Behavior) != EvaluateResult.Refused)
        {
            Messaging.SayByName(maneuver.Nickname);
            StartManeuver(maneuver.Behavior, false);
            if (maneuver.Behavior == BehaviorTypes.Trail)
            {
                TrailDistance = TrailDistanceStart;
            }
        }
        else if (maneuver.Behavior == BehaviorTypes.Dock && IsLaneDisrupted())
            Messaging.Say(NicknameId.Create("nnvoice_trade_lane_disrupted"));
    }

    public void SetFrameModel(int count)
    {
        if (count == -1)
        {
            count = 0;
            BehaviorManager? behavior = ExistingPlayerBehavior();
            if (behavior == null)
                return;
            foreach (Maneuver maneuver in Maneuvers)
            {
                if (maneuver.Behavior != BehaviorTypes.None &&
                    behavior.ExternalPlayerEvaluate(maneuver.Behavior) != EvaluateResult.Refused)
                    count++;
            }
        }
        if (FrameButtonCount == count)
            return;
        FrameButtonCount = count;
        if (count > 9)
            FrameButtonCount = 9;

        if (FrameButtonCount > 0)
            Frame!.SetModel(s_frameModels[FrameButtonCount - 1], null);
        FrameSize.Set(Frame!.Object);
        FrameSize.Y *= 2.5f;
        Size = new WindowSize(0.174f, 0.036f, 0.0f);
        FrameSize.X *= 1.1f;
        MouseAreaOffset = new Vector(0.002f, 0.351f, 0.0f);
    }

    public bool IsLaneDisrupted()
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship == null)
            return false;
        SpaceObject? target = ship.GetTarget();
        if (target == null)
            return false;
        ObjectType type = ObjectType.None;
        if (target.QueryObjectType(ref type) != 0 || (type & ObjectType.TradelaneRing) == 0)
            return false;
        EquippedObject? @object = EquippedObject.Cast(target.GetCommonObject());
        if (@object == null)
            return false;
        HudObjectInfo.GetShieldPoints(@object, out _, out float strength, out _);
        return !(strength > 0.0f);
    }

    public override bool HitTest(in Vector mouse)
    {
        if (base.HitTest(mouse))
            return true;
        return TabSize.Hit(AreaTransform(Tab), mouse);
    }

    public void EndMouseSteering()
    {
    }

    public static HudManeuvers? Instance;

    internal const float TrailDistanceMin = 20.0f;
    internal const float TrailDistanceMax = 2000.0f;
    internal const float TrailDistanceStep = 20.0f;
    internal const float TrailDistanceStart = 100.0f;

    internal const float ThrottleWheelStep = 0.2f;

    internal const float GotoAhead = 100000.0f;

    internal const float FaceAhead = 10000.0f;

    internal const uint RequestFormation = 1;

    internal static readonly Vector[] s_buttonPositions = new Vector[]
    {
        new Vector(0.0f, 0.231f, 0.3f),
        new Vector(-0.12f, 0.231f, 0.015f),
        new Vector(-0.07f, 0.231f, 0.015f),
        new Vector(-0.03f, 0.231f, 0.015f)
    };
    internal static readonly string? s_tabModel = "Interface\\Baseside\\CITY_maneuvertab1.cmp";
    internal static readonly NameValue[] s_maneuverKeys = new NameValue[]
    {
        new() { Name = "Dock", Value = UserCommand.ManeuverDock },
        new() { Name = "Goto", Value = UserCommand.ManeuverGoto },
        new() { Name = "Formation", Value = UserCommand.ManeuverFormation },
        new() { Name = "FreeFlight", Value = UserCommand.ManeuverFreeFlight }
    };

    internal static readonly string?[] s_frameModels = new string?[] { "Interface\\HUD\\HUD_maneuverbox2.cmp", "Interface\\HUD\\HUD_maneuverbox3.cmp", "Interface\\HUD\\HUD_maneuverbox4.cmp", "Interface\\HUD\\HUD_maneuverbox5.cmp", "Interface\\HUD\\HUD_maneuverbox6.cmp", "Interface\\HUD\\HUD_maneuverbox7.cmp", "Interface\\HUD\\HUD_maneuverbox8.cmp", "Interface\\HUD\\HUD_maneuverbox9.cmp", "Interface\\HUD\\HUD_maneuverbox9.cmp" };

    internal static readonly int[] s_maneuverEvents = new int[]
    {
        UserCommand.ManeuverTrail, UserCommand.ManeuverEvade, UserCommand.ManeuverDock, UserCommand.ManeuverGoto, UserCommand.ManeuverFace,
        UserCommand.ManeuverEngineKill, UserCommand.ManeuverBrakeReverse, UserCommand.ManeuverDrasticEvade, UserCommand.ManeuverFormation,
        UserCommand.ManeuverStrafe, UserCommand.ManeuverFreeFlight, UserCommand.Cruise, UserCommand.ManeuverTrailCloser,
        UserCommand.ManeuverTrailFarther, UserCommand.ManeuverCorkscrewEvade, UserCommand.ManeuverSlideEvade,
        UserCommand.ManeuverSlideEvadeRight, UserCommand.ManeuverSlideEvadeLeft, UserCommand.ManeuverSlideEvadeUp,
        UserCommand.ManeuverSlideEvadeDown, UserCommand.IncreaseThrottle, UserCommand.DecreaseThrottle, UserCommand.Wheel, UserCommand.Cancel
    };

    internal static BehaviorManager? ExistingPlayerBehavior()
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        return ship != null ? ship.GetBehaviorInterface() : null;
    }

    internal static Transform AreaTransform(StaticControl? control)
    {
        Transform transform = Transform.Identity;
        if (control!.Object.IsValid())
            transform = EngineHost.Engine.GetTransform(control.Object.Instance);
        else
            transform.Translation = control.GetPosition();
        transform.Translation += control.MouseAreaOffset;
        return transform;
    }

    internal static int StrafeDirection(int @event)
    {
        switch (@event)
        {
            case UserCommand.ManeuverSlideEvadeLeft:
                return 1;
            case UserCommand.ManeuverSlideEvadeRight:
                return 2;
            case UserCommand.ManeuverSlideEvadeUp:
                return 3;
            case UserCommand.ManeuverSlideEvadeDown:
                return 4;
            default:
                return 0;
        }
    }

    internal static bool IsSlideKey(int @event)
    {
        return StrafeDirection(@event) != 0;
    }
}
