using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using Liberty.Game.Server.Space;

namespace Liberty.Client.Flight;

public class HudManeuvers : WindowControl, IHudItem, Event.IHandler, IRequestCallback
{
    public ButtonControl?[] Buttons = new ButtonControl?[ButtonCount];

    public List<Maneuver> Maneuvers = [];

    public FormationRequestState FormationRequestState;

    public Watcher<SpaceObject> FormationTarget = new();

    public float TrailDistance;

    public int FrameButtonCount;

    public StaticControl Frame;

    public StaticControl Tab;

    public int TabModel;

    public ButtonControl CruiseButton;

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
            maneuver.Nickname = ini.GetValueString(0);
            maneuver.ToolTipId = (StringId)FloatToInt(ini.GetValueFloat(1));
            maneuver.IconName = ini.GetValueString(3);
            UserCommand key = UserCommand.None;
            NameValue<UserCommand>.Find(s_maneuverKeys, maneuver.Nickname, ref key);
            maneuver.KeyEvent = key;
            maneuver.Behavior = BehaviorTypes.GetBehaviorId(maneuver.Nickname);
            maneuver.LitIconName = ini.GetValueString(4);
            maneuver.Icon = ButtonIcons.Find(maneuver.IconName);
            maneuver.LitIcon = ButtonIcons.Find(maneuver.LitIconName);
            Maneuvers.Add(maneuver);
        }
        Setup(null, null);
        Name = "HUD_Maneuvers";
        Type = "HUD_Maneuvers";
        FormationRequestState = FormationRequestState.None;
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

    [MemberNotNull(nameof(Frame), nameof(Tab), nameof(CruiseButton))]
    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Frame = CreateStatic("ManeuverFrame", "Interface\\HUD\\HUD_maneuverbox9.cmp", new Vector(0.0f, 0.176f, -0.5f), null,
            new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        FrameButtonCount = MaxFrameButtons;
        FrameSize.Set(Frame.Object);

        for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
        {
            Buttons[buttonIndex] = null;
            if (buttonIndex >= Maneuvers.Count)
                continue;
            string name = $"ManeuverButton{buttonIndex}";
            Maneuver maneuver = Maneuvers[buttonIndex];
            ButtonControl button = CreateButtonControl(name, maneuver.IconName, null, "ui_select_item", null,
                s_buttonPositions[buttonIndex], null, new Vector(0.014f, 0.014f, 0.0f), false, false, maneuver.ToolTipId, StringId.None,
                maneuver.KeyEvent);
            Buttons[buttonIndex] = button;
            button.HomePosition = s_buttonPositions[buttonIndex];
            button.Hide();
        }

        Tab = CreateStatic("ManeuverTab", s_tabModel, new Vector(0.0f, 0.292f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false,
            false, false, true, false, false, 0);
        Tab.Hide();
        TabSize.Set(Tab.Object);

        CruiseButton = CreateButtonControl("ManeuverCruiseButton", "interface\\HUD\\hud_mnvrwarp.3db", null,
            "ui_select_item", null, new Vector(0.0f, 0.297f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, false,
            IdsCruise, StringId.None, UserCommand.Cruise);
        CruiseButton.Hide();

        foreach (UserCommand @event in s_maneuverEvents)
            ((Event.IHandler)this).Add(@event);

        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        return base.Setup(parent, setup);
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (@event == UserCommand.ManeuverBrakeReverse && !KeyMap.GetState().Down)
        {
            PlayerControls.SetBrakeReverse(false);
            return true;
        }

        if (NeuroNet.IsUnavailable() || Letterbox.IsOn())
        {
            if (IsSlideKey(@event) && !KeyMap.GetState().Down)
            {
                PlayerControls.StrafeBurst(StrafeDirection.None);
                return true;
            }
            return false;
        }

        BehaviorManager? behavior = ExistingPlayerBehavior();
        if (behavior == null)
            return false;
        BehaviorType current = behavior.CurrentBehavior;

        switch (@event)
        {
            case UserCommand.ManeuverTrailCloser:
                if (current == BehaviorType.Trail)
                {
                    TrailDistance -= TrailDistanceStep;
                    if (TrailDistance < TrailDistanceMin)
                        TrailDistance = TrailDistanceMin;
                    PlayerControls.SetDirection(0.0f, 0.0f, TrailDistance);
                }
                return true;

            case UserCommand.ManeuverTrailFarther:
                if (current == BehaviorType.Trail)
                {
                    TrailDistance += TrailDistanceStep;
                    if (TrailDistance > TrailDistanceMax)
                        TrailDistance = TrailDistanceMax;
                    PlayerControls.SetDirection(0.0f, 0.0f, TrailDistance);
                }
                return true;

            case UserCommand.ManeuverCorkscrewEvade:
                StartManeuver(BehaviorType.Evade, false);
                return true;

            case UserCommand.ManeuverSlideEvadeLeft:
            case UserCommand.ManeuverSlideEvadeRight:
            case UserCommand.ManeuverSlideEvadeUp:
            case UserCommand.ManeuverSlideEvadeDown:
                if (KeyMap.GetState().Down)
                    PlayerControls.StrafeBurst(StrafeKeyDirection(@event));
                else if (KeyMap.IsCommandKeyDown(UserCommand.ManeuverSlideEvadeLeft))
                    PlayerControls.StrafeBurst(StrafeKeyDirection(UserCommand.ManeuverSlideEvadeLeft));
                else if (KeyMap.IsCommandKeyDown(UserCommand.ManeuverSlideEvadeRight))
                    PlayerControls.StrafeBurst(StrafeKeyDirection(UserCommand.ManeuverSlideEvadeRight));
                else if (KeyMap.IsCommandKeyDown(UserCommand.ManeuverSlideEvadeUp))
                    PlayerControls.StrafeBurst(StrafeKeyDirection(UserCommand.ManeuverSlideEvadeUp));
                else if (KeyMap.IsCommandKeyDown(UserCommand.ManeuverSlideEvadeDown))
                    PlayerControls.StrafeBurst(StrafeKeyDirection(UserCommand.ManeuverSlideEvadeDown));
                else
                    PlayerControls.StrafeBurst(StrafeDirection.None);
                return true;

            case UserCommand.Cruise:
                PlayerControls.SetCruise(!PlayerControls.IsCruiseEngaged());
                return true;

            case UserCommand.Cancel:
            {
                if (NeuroNet.IsWindowOpen())
                    return false;

                if (!HudStatus.Required.RearView && HudStatus.Required.TurretView)
                {
                    KeyMap.SendEvent(UserCommand.AutoTurret, false);
                    return true;
                }

                Ship? ship = Ship.Cast(Space.GetPlayer());
                if (ship != null && !ship.IsLaunching())
                {
                    BehaviorType running = ship.RequiredBehaviorInterface.CurrentBehavior;
                    bool canceled = false;
                    if (running != BehaviorType.None && running != BehaviorType.FreeFlight)
                    {
                        if (!StartManeuver(BehaviorType.FreeFlight, false))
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
                PlayerControls.SetBrakeReverse(KeyMap.GetState().Down);
                return true;

            case UserCommand.IncreaseThrottle:
                ThrottleRate = KeyMap.GetState().Down ? 1.0f : 0.0f;
                return true;

            case UserCommand.DecreaseThrottle:
                if (PlayerControls.IsCruiseEngaged())
                    PlayerControls.SetCruise(false);
                ThrottleRate = KeyMap.GetState().Down ? -1.0f : 0.0f;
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
                for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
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

        if (PerformanceOptions.RequireCallback("autohide_maneuver_bar").Applied > 0.999)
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
        BehaviorManager behavior = ((Ship)player.RequiredCommonObject).RequiredBehaviorInterface;
        BehaviorType current = behavior.CurrentBehavior;

        int[] order = new int[] { 0, 2, 1, 3 };
        int shown = 0;
        foreach (int buttonIndex in order)
        {
            ButtonControl? button = Buttons[buttonIndex];
            if (button == null)
                continue;
            Maneuver maneuver = Maneuvers[buttonIndex];
            bool offered = (maneuver.Behavior != BehaviorType.None && maneuver.Behavior != BehaviorType.DrasticEvade) ||
                current == maneuver.Behavior;
            bool allowed = behavior.ExternalPlayerEvaluate(maneuver.Behavior) != EvaluateResult.Refused ||
                (maneuver.Behavior == BehaviorType.Dock && IsLaneDisrupted()) || current == maneuver.Behavior;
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

    public void ShowTab(BehaviorType current)
    {
        if (current != BehaviorType.FreeFlight && current != BehaviorType.Goto && current != BehaviorType.Trail &&
            current != BehaviorType.Evade && current != BehaviorType.Dock)
        {
            Tab.Hide();
            CruiseButton.Hide();
            return;
        }

        Tab.Show();
        int index = 0;
        if (current == BehaviorType.Goto)
            index = 1;
        else if (current == BehaviorType.Dock)
            index = 2;
        Vector offset = new Vector(0.0f, 0.0f, 0.0f);
        if (Buttons[index] is { } under)
        {
            offset = under.Offset;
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

        CruiseButton.Show();
        if (current != BehaviorType.Goto && current != BehaviorType.FreeFlight && current != BehaviorType.Dock)
            offset.X -= 0.032f;
        offset.Y = 0.297f;
        offset.Z = 0.0f;
        CruiseButton.SetModelOffset(offset);
        CruiseButton.SetSelected(PlayerControls.IsCruiseEngaged());
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked && Space.GetPlayer() != null)
        {
            for (int buttonIndex = 0; buttonIndex < ButtonCount; buttonIndex++)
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

    public bool StartManeuver(BehaviorType maneuver, bool formationRequestAnswered)
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship == null)
            return false;
        BehaviorManager behavior = ship.RequiredBehaviorInterface;
        bool result = false;
        DirectiveInfo directive = new DirectiveInfo();
        directive.Behavior = maneuver;
        directive.FireWeapons = ShipAi.DirectivePriority.HoldFire;
        directive.Kind = DirectiveInfoKind.Behavior;

        switch (maneuver)
        {
            case BehaviorType.None:
            case BehaviorType.FreeFlight:
            {
                DirectiveInfo cancel = new DirectiveInfo();
                cancel.FireWeapons = ShipAi.DirectivePriority.HoldFire;
                cancel.Kind = DirectiveInfoKind.Behavior;
                cancel.Behavior = BehaviorType.FreeFlight;
                result = behavior.SetCurrentDirective(cancel, null);
                PlayerControls.ResetDirection();
                break;
            }

            case BehaviorType.Trail:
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

            case BehaviorType.Strafe:
            {
                SpaceObject? target = ship.GetTarget();
                if (target == null)
                    return false;
                ShipAi.StrafeDirective operation = new ShipAi.StrafeDirective();
                operation.Target = target.GetId();
                result = behavior.SetCurrentDirective(directive, operation);
                break;
            }

            case BehaviorType.Face:
            {
                ShipAi.FaceDirective operation = new ShipAi.FaceDirective();
                SpaceObject? target = ship.GetTarget();
                if (target != null)
                {
                    operation.Target = target.GetId();
                    operation.FaceType = FaceType.Object;
                }
                else
                {
                    operation.FaceType = FaceType.Position;
                    operation.Position = ship.GetOrientation().GetK() * -FaceAhead + ship.GetPosition();
                    operation.Target = ObjectId.None;
                }
                operation.EngineKill = true;
                result = behavior.SetCurrentDirective(directive, operation);
                break;
            }

            case BehaviorType.Goto:
            {
                ShipAi.GotoDirective operation = new ShipAi.GotoDirective();
                operation.KeepMoving = false;
                SpaceObject? target = ship.GetTarget();
                if (target != null)
                {
                    operation.GotoType = GotoType.Object;
                    operation.Target = target.GetId();
                    float radius = 0.0f;
                    Vector center = default;
                    target.GetPhysicalRadius(ref radius, ref center);
                    ObjectType type = ObjectType.None;
                    float factor = 1.0f;
                    target.QueryObjectType(ref type);
                    if (type.IsFighterOrFreighter)
                        factor = 5.0f;
                    else if (type is ObjectType.Gunboat or ObjectType.Transport)
                        factor = 2.0f;
                    else if (type is ObjectType.Cruiser or ObjectType.Capital or ObjectType.Mining)
                        factor = 1.0f;
                    else if (type is ObjectType.Moon or ObjectType.Planet or ObjectType.Sun or ObjectType.BlackHole)
                        factor = 0.5f;
                    else if (type.IsSolar)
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
                    operation.GotoType = GotoType.Position;
                    operation.Position = ship.GetOrientation().GetK() * -GotoAhead + ship.GetPosition();
                    operation.Range = 500.0f;
                }
                result = behavior.SetCurrentDirective(directive, operation);
                if (target == null)
                    PlayerControls.ResetDirection();
                break;
            }

            case BehaviorType.Formation:
            {
                if (formationRequestAnswered)
                {
                    ShipAi.FormationDirective operation = new ShipAi.FormationDirective();
                    behavior.SetCurrentDirective(directive, operation);
                    break;
                }
                if (FormationRequestState == FormationRequestState.Waiting)
                    break;
                FormationTarget.CopyFrom(ship.GetTarget());
                if (FormationTarget.Get() != null)
                {
                    SpaceObject? leader = null;
                    Require(FormationTarget.Get()).GetFormationLeader(ref leader);
                    if (leader != null)
                        FormationTarget.CopyFrom(leader);
                    FormationRequestState = FormationRequestState.Waiting;
                    if (behavior.CurrentBehavior == BehaviorType.Dock)
                    {
                        directive.Kind = DirectiveInfoKind.None;
                        behavior.SetCurrentDirective(directive, null);
                    }
                    ObjectId leaderId = Require(FormationTarget.Get()).GetId();
                    ItemState.RequiredTarget.RequestEvent(ShipRequest.Formation, leaderId, ObjectId.None, false, this);
                }
                return true;
            }

            case BehaviorType.Dock:
            {
                SpaceObject? target = ship.GetTarget();
                if (target == null)
                    return false;
                ShipAi.DockDirective operation = new ShipAi.DockDirective();
                operation.Target = target.GetId();
                result = behavior.SetCurrentDirective(directive, operation);
                break;
            }

            case BehaviorType.Cruise:
            case BehaviorType.Loot:
                result = behavior.SetCurrentDirective(directive, null);
                break;
        }

        SpaceObject? shipTarget = ship.GetTarget();
        if (shipTarget != null)
        {
            SetManeuverRequest request = new SetManeuverRequest();
            request.Target = ItemState.RequiredTarget.GetId();
            request.Ship = shipTarget.GetId();
            request.Maneuver = maneuver;
            ClientMain.Server.SetManeuver(Player.ClientId, request);
        }
        return result;
    }

    public virtual bool FormationResponse(FormationRequestResult response)
    {
        if (response == FormationRequestResult.Joined)
        {
            FormationRequestState = FormationRequestState.Answered;
            StartManeuver(BehaviorType.Formation, true);
        }
        else if (response == FormationRequestResult.AlreadyMember)
        {
            FormationRequestState = FormationRequestState.Answered;
        }
        else
        {
            FormationRequestState = FormationRequestState.Refused;
            StartManeuver(BehaviorType.None, false);
        }
        return false;
    }

    public void ChooseManeuver(Maneuver maneuver)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null || NeuroNet.IsUnavailable())
            return;

        if (maneuver.Behavior == BehaviorType.None)
        {
            StartManeuver(BehaviorType.None, false);
            Messaging.Say(NicknameId.Create("cancelled"));
            return;
        }

        BehaviorManager behavior = ((Ship)player.RequiredCommonObject).RequiredBehaviorInterface;
        BehaviorType current = behavior.CurrentBehavior;
        if (current == maneuver.Behavior)
        {
            if (current != BehaviorType.None && current != BehaviorType.FreeFlight)
                StartManeuver(maneuver.Behavior, false);
            return;
        }

        if (behavior.ExternalPlayerEvaluate(maneuver.Behavior) != EvaluateResult.Refused)
        {
            Messaging.SayByName(maneuver.Nickname);
            StartManeuver(maneuver.Behavior, false);
            if (maneuver.Behavior == BehaviorType.Trail)
            {
                TrailDistance = TrailDistanceStart;
            }
        }
        else if (maneuver.Behavior == BehaviorType.Dock && IsLaneDisrupted())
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
                if (maneuver.Behavior != BehaviorType.None &&
                    behavior.ExternalPlayerEvaluate(maneuver.Behavior) != EvaluateResult.Refused)
                    count++;
            }
        }
        if (FrameButtonCount == count)
            return;
        FrameButtonCount = count;
        if (count > MaxFrameButtons)
            FrameButtonCount = MaxFrameButtons;

        if (FrameButtonCount > 0)
            Frame.SetModel(s_frameModels[FrameButtonCount - 1], null);
        FrameSize.Set(Frame.Object);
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
        if (target.QueryObjectType(ref type) != ObjectResult.Ok || type != ObjectType.TradelaneRing)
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
    public static HudManeuvers Required => Instance ?? throw new InvalidOperationException("There is no maneuver window.");

    internal const float TrailDistanceMin = 20.0f;
    internal const float TrailDistanceMax = 2000.0f;
    internal const float TrailDistanceStep = 20.0f;
    internal const float TrailDistanceStart = 100.0f;

    internal const float ThrottleWheelStep = 0.2f;

    internal const float GotoAhead = 100000.0f;

    internal const StringId IdsCruise = (StringId)3065;
    internal const int ButtonCount = 4;
    internal const int MaxFrameButtons = 9;
    internal const float FaceAhead = 10000.0f;

    internal static readonly Vector[] s_buttonPositions = new Vector[]
    {
        new Vector(0.0f, 0.231f, 0.3f),
        new Vector(-0.12f, 0.231f, 0.015f),
        new Vector(-0.07f, 0.231f, 0.015f),
        new Vector(-0.03f, 0.231f, 0.015f)
    };
    internal static readonly string s_tabModel = "Interface\\Baseside\\CITY_maneuvertab1.cmp";
    internal static readonly NameValue<UserCommand>[] s_maneuverKeys = new NameValue<UserCommand>[]
    {
        new() { Name = "Dock", Value = UserCommand.ManeuverDock },
        new() { Name = "Goto", Value = UserCommand.ManeuverGoto },
        new() { Name = "Formation", Value = UserCommand.ManeuverFormation },
        new() { Name = "FreeFlight", Value = UserCommand.ManeuverFreeFlight }
    };

    internal static readonly string[] s_frameModels = new string[] { "Interface\\HUD\\HUD_maneuverbox2.cmp", "Interface\\HUD\\HUD_maneuverbox3.cmp", "Interface\\HUD\\HUD_maneuverbox4.cmp", "Interface\\HUD\\HUD_maneuverbox5.cmp", "Interface\\HUD\\HUD_maneuverbox6.cmp", "Interface\\HUD\\HUD_maneuverbox7.cmp", "Interface\\HUD\\HUD_maneuverbox8.cmp", "Interface\\HUD\\HUD_maneuverbox9.cmp", "Interface\\HUD\\HUD_maneuverbox9.cmp" };

    internal static readonly UserCommand[] s_maneuverEvents = new UserCommand[]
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

    internal static Transform AreaTransform(StaticControl control)
    {
        Transform transform = Transform.Identity;
        if (control.Object.IsValid())
            transform = EngineHost.Engine.GetTransform(control.Object.Instance);
        else
            transform.Translation = control.GetPosition();
        transform.Translation += control.MouseAreaOffset;
        return transform;
    }

    internal static StrafeDirection StrafeKeyDirection(UserCommand @event)
    {
        switch (@event)
        {
            case UserCommand.ManeuverSlideEvadeLeft:
                return StrafeDirection.Left;
            case UserCommand.ManeuverSlideEvadeRight:
                return StrafeDirection.Right;
            case UserCommand.ManeuverSlideEvadeUp:
                return StrafeDirection.Up;
            case UserCommand.ManeuverSlideEvadeDown:
                return StrafeDirection.Down;
            default:
                return StrafeDirection.None;
        }
    }

    internal static bool IsSlideKey(UserCommand @event)
    {
        return StrafeKeyDirection(@event) != StrafeDirection.None;
    }
}
