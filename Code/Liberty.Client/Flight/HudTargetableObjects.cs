using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Game.Common.Ai;
using Liberty.Graphics;

namespace Liberty.Client.Flight;

public class HudTargetableObjects : WindowControl, IHudItem, Event.IHandler
{
    public ScannerEquip? Scanner;
    [AllowNull]
    public ScanList ScannerList { get => field ?? throw new InvalidOperationException("No scanner has listed objects."); set; }
    private static ClientGameObject RequiredPlayerShip => Space.GetPlayer() ?? throw new InvalidOperationException("The player has no ship.");
    public readonly List<TargetablePlace> Places = [];
    public readonly TargetablePlace WaypointPlace = new();
    public readonly TargetablePlace ObjectivePlace = new();
    public int HoverIndex;
    public float HoverSize;
    public PickResult Pick = new();
    public SimpleObject? PickedObject;
    public TextControl RangeText;
    public WindowControl MissileAlarm;
    public WindowControl TrailingIndicator;
    public WindowControl RadiationAlarm;
    public StaticControl LagIndicator;
    public float AlarmTime;
    public float AlarmPeriod;
    public bool AlarmOff;
    public float TrailTime;
    public float TrailPeriod;
    public bool TrailOff;
    public float RadiationTime;
    public bool RadiationOff;
    public float LagTime;
    public bool LagOff;
    public ushort ClickTargetSubObject;
    public ObjectId ClickTargetId;
    public bool AlarmSaid;
    public readonly Object3D TargetArrowModel = new();
    public readonly Object3D TargetArrowHatModel = new();
    public readonly Object3D TargetArrowPlayerModel = new();
    public readonly Object3D TargetHealthModel = new();
    public readonly Object3D TargetShieldsModel = new();
    public readonly Object3D TargetArrowQuotesModel = new();
    public readonly Object3D NonSelectedArrowModel = new();
    public readonly Object3D NonSelectedArrowHatModel = new();
    public readonly Object3D NonSelectedArrowQuotesModel = new();
    public readonly Object3D NonSelectedPlayerArrowModel = new();
    public readonly Object3D LootArrowModel = new();
    public readonly float[] ArrowHullBar = new float[4];
    public readonly float[] ArrowShieldBar = new float[4];
    public readonly Object3D ReticleModel = new();
    public readonly Object3D ReticleQuotesModel = new();
    public readonly Object3D ReticleArrowsModel = new();
    public readonly Object3D ReticleHealthModel = new();
    public readonly Object3D ReticleShieldsModel = new();
    public readonly Object3D WaypointReticleModel = new();
    public readonly Object3D SelectedWaypointModel = new();
    public readonly Object3D NonSelectedWaypointModel = new();
    public float WaypointReticleWidth;
    public readonly float[] ReticleBox = new float[4];
    public readonly float[] ReticleHullBar = new float[4];
    public readonly float[] ReticleShieldBar = new float[4];
    public ButtonIcon? CurrentTargetCorner;
    public ButtonIcon? CurrentTargetArrow;
    public ButtonIcon? CurrentTargetArrowOutline;
    public ButtonIcon? CurrentTargetArrowHat;
    public ButtonIcon? CurrentTargetHat;
    public ButtonIcon? WaypointTarget;
    public ButtonIcon? WaypointArrow;
    public ButtonIcon? LootArrow;
    public ButtonIcon? NonSelectedTargetArrow;
    public ButtonIcon? NonSelectedTargetHat;
    public ButtonIcon? PlayerArrow;
    public ButtonIcon? NonSelectedArrowBackground;
    public ButtonIcon? LootArrowBackground;
    public ButtonIcon? WaypointArrowBackground;
    public ButtonIcon? PlayerArrowBackground;
    public readonly TextBlock WaypointLabel = new();
    public readonly TextBlock ObjectiveLabel = new();
    public ObjectId NameObjectId;
    public int NameUnits;
    public int NameVisited;
    public float NameTime;
    public readonly TextBlock NameLabel = new();
    public readonly TextBlock PlayerNameLabel = new();
    public int Rank;
    public readonly TextBlock RankLabel = new();
    public IFont? SmallFont;
    public IFont? PlayerNameFont;
    public SortedDictionary<ObjectId, TextBlock> PlayerLabels = [];
    public readonly List<LeadMark> LeadMarks = [];
    public Vector Aim;
    public bool AimAtMark;
    public Standing AimStanding;
    public ObjectId LastTargetId;
    public float ZoomTime;
    public bool ClickTaken;

    public HudItemState ItemState { get; } = new();

    internal const StringId IdsRangeText = (StringId)0x453;
    internal const StringId IdsMissileAlert = (StringId)0x4D0;
    internal const StringId IdsTrailAlert = (StringId)0x616;
    internal const StringId IdsRadiationAlert = (StringId)0x617;

    internal const float MarkMinSize = 10.0f;
    internal const float MarkMaxSize = 100.0f;
    internal const float PickRadii = 45.0f;
    internal const float LabelWidth = 0.171f;
    internal const float ArrowDepth = -1.3f;
    internal const float EdgeArrowReach = 0.945f;
    internal const float ObjectArrowReachX = 0.89f;
    internal const float ObjectArrowReachY = 0.855f;
    internal const float ArrowMouseSize = 0.02733f;
    internal const float ObjectArrowMouseSize = 0.03f;
    internal const float ZoomDuration = 0.3f;
    internal const float AlarmMinPeriod = 0.1f;
    internal const float TrailHalfPeriod = 0.5f;
    internal const float TrailDistance = 500.0f;
    internal const float RadiationPeriod = 0.7f;
    internal const float LagPeriod = 1.0f;
    internal const float LeadMarkUnit = (float)(1.0f / 640.0f);
    internal const float LeadReachTarget = 0.003f;
    internal const float LeadReach = 0.002f;
    internal const float LeadReachExact = 0.001f;
    internal const float HostilePickSlack = 0.003f;
    internal static readonly Rgba s_arrowBackColor = new(0x0C, 0x3E, 0x7A, 0xFF);
    internal static ObjectId s_hoverObjectId;
    internal static TargetablePlace? s_hoverPlace;

    internal static bool ClampToScreen(ref Vector screen)
    {
        float right = (float)(DisplayManager.ScreenWidth - 1);
        float bottom = (float)(DisplayManager.ScreenHeight - 1);
        bool clamped = false;
        if (screen.X < 0.0f)
        {
            screen.X = 0.0f;
            clamped = true;
        }
        else if (screen.X > right)
        {
            screen.X = right;
            clamped = true;
        }
        if (screen.Y < 0.0f)
        {
            screen.Y = 0.0f;
            clamped = true;
        }
        else if (screen.Y > bottom)
        {
            screen.Y = bottom;
            clamped = true;
        }
        return !clamped;
    }

    internal static float SurfaceDistance(SimpleObject @object, ClientGameObject player)
    {
        Vector center = default;
        float radius = @object.GetPhysicalRadius(ref center);
        return MathF.Abs((center - player.GetPosition()).Magnitude() - radius);
    }

    internal static SimpleObject? ParentOf(SimpleObject? @object) =>
        ParentSolar(@object) is { } parent ? Solar.Cast(parent.Link.CommonObject) : @object;

    internal static ClientGameObject? ParentSolar(GameObject? @object) =>
        @object is Solar solar && !solar.GetParentNickname().IsEmpty() ? ObjectDatabase.FindById(new ObjectId(solar.GetParentNickname().GetId()), ObjectKind.Solar) : null;

    internal static void SetUpLabel(TextBlock block, IFont? font, float width, string? text)
    {
        block.SetFont(font);
        block.SetSize(width, -1.0f);
        block.SetText(text);
    }

    internal static void DrawLabel(TextControl control, TextBlock? block, in Vector position)
    {
        TextBlock? old = control.Block;
        control.SetBlock(block);
        control.MoveTo(position);
        control.Draw();
        control.SetBlock(old);
    }

    internal static Rgba MarkColor(SpaceObject @object)
    {
        Rgba color = InterfaceColors.LightBlue;
        ObjectType type = ObjectType.None;
        if (@object.QueryObjectType(ref type) == ObjectResult.Ok)
        {
            if (type == ObjectType.Waypoint)
            {
                color = InterfaceColors.Waypoint;
            }
            else if (type == ObjectType.Loot)
            {
                color = InterfaceColors.White;
            }
            else if (type is ObjectType.Guided or ObjectType.Mine)
            {
                color = InterfaceColors.Red;
            }
            else
            {
                ClientGameObject? player = Space.GetPlayer();
                if (player != null && player.Kind == ObjectKind.Ship)
                {
                    color = NeuroNet.GetObjectColor(player, (ClientGameObject?)@object);
                }
            }
        }
        return color;
    }

    public class Bars
    {
        public Bars(SpaceObject @object)
        {
            if (SimpleObject.Cast(@object.GetCommonObject()) is not { } simple)
            {
                return;
            }
            Solar? solar = Solar.Cast(simple);
            HasHullBar = (solar == null || solar.archetype == null || solar.SolarArchetype().Destructible) &&
                simple.Type is not (ObjectType.Moon or ObjectType.Planet);
            Health = simple.GetRelativeHealth();
            if (EquippedObject.Cast(simple) is { } equipped)
            {
                HudObjectInfo.GetShieldPoints(equipped, out float capacity, out float strength, out HasShieldBar);
                if (capacity > 0.0f)
                {
                    ShieldRatio = strength / capacity;
                }
            }
        }

        public void Draw(ReadOnlySpan<float> hullBar, ReadOnlySpan<float> shieldBar, bool flat)
        {
            void Vertex(float x, float y)
            {
                if (flat)
                {
                    OpenGl.Vertex3f(x, 0.0f, y);
                }
                else
                {
                    OpenGl.Vertex3f(x, y, 0.0f);
                }
            }
            void Quad(ReadOnlySpan<float> rect, float share)
            {
                Vertex(rect[0], rect[1]);
                Vertex(rect[0] + share * rect[2], rect[1]);
                Vertex(rect[0] + share * rect[2], rect[3]);
                Vertex(rect[0], rect[3]);
            }

            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.Color4ub(0, 0, 0, 0xFF);
            if (HasHullBar)
            {
                Quad(hullBar, 1.0f);
            }
            if (HasShieldBar)
            {
                Quad(shieldBar, 1.0f);
            }
            if (HasHullBar && Health > 0.0f)
            {
                OpenGl.Color4ub(InterfaceColors.Red.R, InterfaceColors.Red.G, InterfaceColors.Red.B, 0xFF);
                Quad(hullBar, Health);
            }
            if (HasShieldBar && ShieldRatio > 0.0f)
            {
                OpenGl.Color4ub(InterfaceColors.Blue.R, InterfaceColors.Blue.G, InterfaceColors.Blue.B, 0xFF);
                Quad(shieldBar, ShieldRatio);
            }
            OpenGl.End();
            if (HasHullBar)
            {
                OpenGl.Begin(PrimitiveMode.LineLoop);
                OpenGl.Color4ub((byte)(InterfaceColors.Red.R * 3 / 4), (byte)(InterfaceColors.Red.G * 3 / 4), (byte)(InterfaceColors.Red.B * 3 / 4), 0xFF);
                Quad(hullBar, 1.0f);
                OpenGl.End();
            }
            if (HasShieldBar)
            {
                OpenGl.Begin(PrimitiveMode.LineLoop);
                OpenGl.Color4ub((byte)(InterfaceColors.Blue.R * 3 / 4), (byte)(InterfaceColors.Blue.G * 3 / 4), (byte)(InterfaceColors.Blue.B * 3 / 4), 0xFF);
                Quad(shieldBar, 1.0f);
                OpenGl.End();
            }
        }

        public bool HasHullBar;
        public bool HasShieldBar;
        public float Health;
        public float ShieldRatio;
    }

    internal static void DrawChevron(in Vector position, float x, float half, float inward, float rise, uint argb, uint rgb)
    {
        Vector top = position + new Vector(x, half, 0.0f);
        Vector bottom = position + new Vector(x, -half, 0.0f);
        WireControls.AddScreenLine(bottom, top, argb, rgb, 2.0f);
        WireControls.AddScreenLine(bottom, bottom + new Vector(inward, rise, 0.0f), argb, rgb, 2.0f);
        WireControls.AddScreenLine(top, top + new Vector(inward, -rise, 0.0f), argb, rgb, 2.0f);
    }

    internal static Vector EdgePoint(in Vector local, float depth, float reachX, float reachY)
    {
        Vector edge = default;
        if (MathF.Abs(local.X) > MathF.Abs(local.Y) * WindowManager.Camera.AspectRatio)
        {
            float x = MathF.Tan(WindowManager.Camera.HalfFovX * (MathConstants.Pi / 180.0f)) * -depth * reachX;
            edge.X = local.X > 0.0f ? x : -x;
            edge.Y = local.Y / local.X * edge.X;
        }
        else
        {
            float y = MathF.Tan(WindowManager.Camera.HalfFovY * (MathConstants.Pi / 180.0f)) * -depth * reachY;
            edge.Y = local.Y > 0.0f ? y : -y;
            edge.X = edge.Y / (local.Y / local.X);
        }
        edge.Z = depth;
        return edge;
    }

    internal static bool IsMouseOn(in Vector position, float depth, float size)
    {
        Vector screen = default;
        if (!WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, position))
        {
            return false;
        }
        Vector mouse = new Vector((float)Mouse.Position.X, (float)Mouse.Position.Y, screen.Z);
        return (screen - mouse).Magnitude() <= -size / depth * WindowManager.Camera.PixelsPerUnitX;
    }

    internal static ref readonly Transform CameraTransform(IRenderCamera camera) => ref ((EngineCamera)camera).Transform;

    internal static void AddLeadMark(List<LeadMark> marks, Ship ship, SpaceObject? @object)
    {
        Vector lead = default;
        Vector screen = default;
        if (ship.GetTargetLeadFirePosition(@object, ref lead) &&
            ((EngineCamera)Require(EngineCamera.Current)).VectorToScreen(ref screen, lead))
        {
            marks.Add(new LeadMark(@object, lead, screen));
        }
    }

    public static void HideIndicatorsInLetterbox()
    {
        if (Current != null && Letterbox.IsOn())
        {
            Current.HideIndicators();
        }
    }

    public static HudTargetableObjects? Current;
    public static HudTargetableObjects Required => Current ?? throw new InvalidOperationException("There is no list of targets.");

    public HudTargetableObjects()
    {
        Current = this;
        Setup(null, null);
        Name = "Targetable_Objects";
        Type = "Targetable_Objects";
        WaypointPlace.Waypoint = true;
        WaypointPlace.Type = ObjectType.Waypoint;
        ObjectivePlace.Objective = true;
        ObjectivePlace.Type = ObjectType.Waypoint;
        HoverIndex = -1;
        HoverSize = 0.0f;
        Scanner = null;
        ScannerList = null;
        PickedObject = null;
        AlarmTime = AlarmMinPeriod;
        AlarmPeriod = AlarmMinPeriod;
        AlarmOff = true;
        TrailTime = TrailHalfPeriod;
        TrailPeriod = TrailHalfPeriod;
        TrailOff = true;
        RadiationTime = RadiationPeriod;
        RadiationOff = true;
        LagTime = LagPeriod;
        LagOff = false;
        ClickTargetSubObject = SubObjectIds.None;
        ClickTargetId = ObjectId.None;
        AlarmSaid = false;

        RangeText = CreateText("ReticleRangeText", "HudSmall", new Vector(0.003f, 0.0f, 0.0f), null, LabelWidth, 0.03f,
            IdsRangeText, TextAlignment.Center, StringId.None, false);
        RangeText.Hide();
        RangeText.SetCustomColor(InterfaceColors.White, true);

        Vector alertSize = new Vector(0.018f, 0.018f, 0.0f);
        Vector noStart = new Vector(0.0f, 0.0f, 0.0f);
        MissileAlarm = CreateStatic("MissileAlert", "Interface\\hud\\HUD_missilealert.3db", new Vector(0.126f, 0.213f, -0.6f),
            null, alertSize, false, false, false, true, false, false, 0);
        TrailingIndicator = CreateStatic("TrailAlert", "Interface\\hud\\HUD_trailalert.3db",
            new Vector(-0.126f, 0.213f, -0.6f), null, alertSize, false, false, false, true, false, false, 0);
        RadiationAlarm = CreateStatic("RadiationAlert", "Interface\\hud\\HUD_radiationalert.3db",
            new Vector(0.126f, 0.177f, -0.6f), null, alertSize, false, false, false, true, false, false, 0);
        LagIndicator = CreateStatic("LagAlert", "Interface\\multiplayer\\MULTI_lag.3db", new Vector(-0.126f, 0.177f, -0.6f),
            null, alertSize, false, false, false, true, false, false, 0);
        (WindowControl window, StringId toolTip)[] alerts =
        {
            (MissileAlarm, IdsMissileAlert),
            (TrailingIndicator, IdsTrailAlert),
            (RadiationAlarm, IdsRadiationAlert),
            (LagIndicator, StringId.None),
        };
        foreach (var alert in alerts)
        {
            ((StaticControl)alert.window).SetColors(InterfaceColors.Red, InterfaceColors.Red);
            if (alert.toolTip != StringId.None)
            {
                alert.window.SetToolTip(alert.toolTip);
            }
            alert.window.Hide();
        }

        TargetArrowModel.Load("interface\\hud\\hud_targetarrow.3db", null, true);
        TargetArrowHatModel.Load("interface\\hud\\hud_targetarrowhat.3db", null, true);
        TargetArrowPlayerModel.Load("interface\\hud\\hud_targetarrowplayer.3db", null, true);
        TargetHealthModel.Load("interface\\hud\\hud_targethealth.3db", null, true);
        TargetShieldsModel.Load("interface\\hud\\hud_targetshields.3db", null, true);
        TargetArrowQuotesModel.Load("interface\\hud\\hud_targetarrowquotes.3db", null, true);
        NonSelectedArrowModel.Load("interface\\hud\\hud_nonselectedarrow.3db", null, true);
        NonSelectedArrowHatModel.Load("interface\\hud\\hud_nonselectedarrowhat.3db", null, true);
        NonSelectedPlayerArrowModel.Load("interface\\hud\\hud_nonselectedplayerarrow.3db", null, true);
        LootArrowModel.Load("interface\\hud\\hud_lootarrow.3db", null, true);
        NonSelectedArrowQuotesModel.Load("interface\\hud\\hud_nonselectedarrowquotes.3db", null, true);
        Span<float> box = stackalloc float[6];
        TargetHealthModel.GetBoundingBox(box);
        ArrowHullBar[0] = box[1];
        ArrowHullBar[1] = box[5];
        ArrowHullBar[2] = box[0] - box[1];
        ArrowHullBar[3] = box[4];
        TargetShieldsModel.GetBoundingBox(box);
        ArrowShieldBar[0] = box[1];
        ArrowShieldBar[1] = box[5];
        ArrowShieldBar[2] = box[0] - box[1];
        ArrowShieldBar[3] = box[4];

        ReticleModel.Load("interface\\hud\\hud_reticle.3db", null, true);
        ReticleQuotesModel.Load("interface\\hud\\hud_reticle_quotes.3db", null, true);
        ReticleArrowsModel.Load("interface\\hud\\hud_reticle_arrows.3db", null, true);
        ReticleHealthModel.Load("interface\\hud\\hud_reticle_health.3db", null, true);
        ReticleShieldsModel.Load("interface\\hud\\hud_reticle_shields.3db", null, true);
        WaypointReticleModel.Load("interface\\hud\\hud_waypointreticle.3db", null, true);
        SelectedWaypointModel.Load("interface\\hud\\hud_selectedwaypoint.3db", null, true);
        NonSelectedWaypointModel.Load("interface\\hud\\hud_nonselectedwaypoint.3db", null, true);
        WaypointReticleModel.GetBoundingBox(box);
        WaypointReticleWidth = box[0] - box[1];
        ReticleModel.GetBoundingBox(box);
        ReticleBox[0] = box[1];
        ReticleBox[1] = box[3];
        ReticleBox[2] = box[0] - box[1];
        ReticleBox[3] = box[2] - box[3];
        ReticleHealthModel.GetBoundingBox(box);
        ReticleHullBar[0] = box[1];
        ReticleHullBar[1] = box[3];
        ReticleHullBar[2] = box[0] - box[1];
        ReticleHullBar[3] = box[2];
        ReticleShieldsModel.GetBoundingBox(box);
        ReticleShieldBar[0] = box[1];
        ReticleShieldBar[1] = box[3];
        ReticleShieldBar[2] = box[0] - box[1];
        ReticleShieldBar[3] = box[2];

        CurrentTargetCorner = ButtonIcons.Find("CurrentTargetCorner");
        CurrentTargetHat = ButtonIcons.Find("CurrentTargetHat");
        WaypointTarget = ButtonIcons.Find("WaypointTarget");
        WaypointArrow = ButtonIcons.Find("WaypointArrow");
        LootArrow = ButtonIcons.Find("LootArrow");
        NonSelectedTargetArrow = ButtonIcons.Find("NSTargetArrow");
        NonSelectedTargetHat = ButtonIcons.Find("NSTargetHat");
        PlayerArrow = ButtonIcons.Find("PlayerArrow");
        CurrentTargetArrow = ButtonIcons.Find("CurrentTargetArrow");
        CurrentTargetArrowOutline = ButtonIcons.Find("CurrentTargetArrowOutline");
        CurrentTargetArrowHat = ButtonIcons.Find("CurrentTargetArrowHat");
        NonSelectedArrowBackground = ButtonIcons.Find("NSArrowBackground");
        LootArrowBackground = ButtonIcons.Find("LootArrowBackground");
        WaypointArrowBackground = ButtonIcons.Find("WaypointArrowBackground");
        PlayerArrowBackground = ButtonIcons.Find("PlayerArrowBackground");
        SmallFont = Font.FindFont("HudSmall");
        PlayerNameFont = Font.FindFont("PlayerName");

        string buffer = ResourceStrings.Load(ResourceStrings.IdsWaypoint, 128);
        if (buffer.Length == 0)
        {
            buffer = "";
        }
        SetUpLabel(WaypointLabel, SmallFont, WaypointReticleWidth * 2.0f, buffer);
        buffer = ResourceStrings.Load(HudContactList.IdsMissionWaypoint, 128);
        if (buffer.Length == 0)
        {
            buffer = "";
        }
        SetUpLabel(ObjectiveLabel, SmallFont, WaypointReticleWidth * 2.0f, buffer);

        NameObjectId = ObjectId.None;
        NameUnits = -1;
        NameVisited = -1;
        Rank = -1;
        NameTime = 0.0f;
        Aim = new Vector(0.0f, 0.0f, 0.0f);
        AimAtMark = false;
        AimStanding = Standing.Neutral;
        LastTargetId = ObjectId.None;
        ZoomTime = 0.0f;
        ClickTaken = false;
    }

    public override void Delete()
    {
        Current = null;
        foreach (var mark in LeadMarks)
        {
            mark.Delete();
        }
        LeadMarks.Clear();
        foreach (TextBlock label in PlayerLabels.Values.Reverse())
        {
            label.Delete();
        }
        PlayerLabels.Clear();
        RankLabel.Delete();
        PlayerNameLabel.Delete();
        NameLabel.Delete();
        ObjectiveLabel.Delete();
        WaypointLabel.Delete();
        NonSelectedWaypointModel.Delete();
        SelectedWaypointModel.Delete();
        WaypointReticleModel.Delete();
        ReticleShieldsModel.Delete();
        ReticleHealthModel.Delete();
        ReticleArrowsModel.Delete();
        ReticleQuotesModel.Delete();
        ReticleModel.Delete();
        LootArrowModel.Delete();
        NonSelectedPlayerArrowModel.Delete();
        NonSelectedArrowQuotesModel.Delete();
        NonSelectedArrowHatModel.Delete();
        NonSelectedArrowModel.Delete();
        TargetArrowQuotesModel.Delete();
        TargetShieldsModel.Delete();
        TargetHealthModel.Delete();
        TargetArrowPlayerModel.Delete();
        TargetArrowHatModel.Delete();
        TargetArrowModel.Delete();
        Event.IHandler.Destruct(this);
        base.Delete();
        ItemState.Delete();
    }

    public virtual void SetTarget(SpaceObject? @object)
    {
        ItemState.Target.CopyFrom(@object);
        Scanner = null;
        if (ItemState.Target.Get() != null)
        {
            Ship ship = (Ship)ItemState.RequiredTarget.RequiredCommonObject;
            Scanner = ScannerEquip.Cast(ship.EquipManager.FindFirst(EquipType.Scanner));
        }
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        MoveTo(Transform.Translation);
        if (!base.Setup(parent, setup))
        {
            return false;
        }
        ((Event.IHandler)this).Add(UserCommand.Button0);
        return true;
    }

    public void HideIndicators()
    {
        MissileAlarm.Hide();
        TrailingIndicator.Hide();
        RadiationAlarm.Hide();
        LagIndicator.Hide();
    }

    public virtual void Render(float delta)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.Hud) || !Mouse.IsEnabled || Space.GetPlayer() is not { } player)
        {
            HideIndicators();
            return;
        }

        s_hoverPlace = null;
        Pick = PickResult.PickScreen(EngineCamera.Current, (float)Mouse.Position.X,
            (float)Mouse.Position.Y, player.Link.CommonObject, true);
        foreach (var mark in LeadMarks)
        {
            mark.Delete();
        }
        LeadMarks.Clear();
        MakePlaces();
        DrawListed();
        DrawPlaces();
        GatherLeadMarks();
        Ship? ship = Ship.Cast(player.Link.CommonObject);
        if (ship != null && !ship.IsUsingTradelane() && !ship.IsCruiseActive())
        {
            DrawLeadMarks();
        }
        UpdateAim();
        UpdateMissileAlarm();
        UpdateTrailingIndicator();
        UpdateRadiation();
        UpdateLagIndicator();

        float range = HudContactList.DefaultScannerRange;
        if (Scanner != null)
        {
            range = Scanner.GetRadarRange();
        }
        bool limited = false;
        float reach = 1.0e30f;
        if (range < HudContactList.DefaultScannerRange)
        {
            reach = range;
            limited = true;
        }

        Window3D? over = WindowManager.MouseOver;
        Standing standing = Standing.Neutral;
        bool cross = true;
        if (over == null)
        {
            if (HoverIndex < 0)
            {
                if (PickedObject != null)
                {
                    if (ObjectDatabase.Find(PickedObject, ObjectKind.Any) is { } @object)
                    {
                        standing = NeuroNet.GetStanding(ClientShip.Cast(player), @object);
                        cross = false;
                    }
                    if (limited && SurfaceDistance(PickedObject, player) > reach)
                    {
                        cross = true;
                    }
                    EquippedObject? pickedEquipped = EquippedObject.Cast(PickedObject);
                    if (pickedEquipped != null && pickedEquipped.IsCloaked())
                    {
                        cross = true;
                    }
                }
            }
            else
            {
                ClientGameObject? @object = (ClientGameObject?)ScannerList.Objects[HoverIndex].Get();
                if (@object != null)
                {
                    @object = ParentSolar(@object.Link.CommonObject) ?? @object;
                    standing = NeuroNet.GetStanding(ClientShip.Cast(player), @object);
                    EquippedObject? hoveredEquipped = EquippedObject.Cast(@object.Link.CommonObject);
                    if (hoveredEquipped == null || !hoveredEquipped.IsCloaked())
                    {
                        cross = false;
                    }
                }
            }
        }
        if (cross && over != null)
        {
            Mouse.SetCursor("Arrow", false);
        }
        else
        {
            if (cross)
            {
                if (!AimAtMark)
                {
                    Mouse.SetCursor("Cross", false);
                }
            }
            else if (standing == Standing.Hostile)
            {
                Mouse.SetCursor("hostile", false);
            }
            else if (standing == Standing.Neutral)
            {
                Mouse.SetCursor("neutral", false);
            }
            else if (standing == Standing.Friendly)
            {
                Mouse.SetCursor("friendly", false);
            }
            if (AimAtMark)
            {
                if (AimStanding == Standing.Hostile)
                {
                    Mouse.SetCursor("fire", false);
                }
                else if (AimStanding == Standing.Neutral)
                {
                    Mouse.SetCursor("fire_neutral", false);
                }
                else if (AimStanding == Standing.Friendly)
                {
                    Mouse.SetCursor("fire_friendly", false);
                }
            }
        }

        if (Liberty.Client.Screens.ToolTip.IsRequested() || over != null || NeuroNet.IsUnavailable() || !Hud.IsShown() || Hud.IsMouseSteering())
        {
            return;
        }
        using ToolTipInfo tip = new();
        if (HoverIndex < 0)
        {
            if (PickedObject == null)
            {
                return;
            }
            if (limited && SurfaceDistance(PickedObject, player) > reach)
            {
                return;
            }
            EquippedObject? pickedEquipped = EquippedObject.Cast(PickedObject);
            if (pickedEquipped != null && pickedEquipped.IsCloaked())
            {
                return;
            }
            if (HudObjectInfo.IsUnvisitedSolar(PickedObject))
            {
                tip.TextId = HudObjectInfo.GetTypeName(PickedObject);
                if (tip.TextId != StringId.None)
                {
                    tip.Id = (int)~PickedObject.GetId().Value;
                    Liberty.Client.Screens.ToolTip.RequestTip(tip);
                }
            }
            else if (HudObjectText.Get(PickedObject, tip.Text, PickedObject.GetOwnerPlayer() != ClientId.None ? ObjectTextLines.Details : ObjectTextLines.Both, true))
            {
                tip.Id = (int)PickedObject.GetId().Value;
                tip.TextId = ObjectNames.GetNameResourceId(PickedObject);
                Liberty.Client.Screens.ToolTip.RequestTip(tip);
            }
            return;
        }
        if ((ClientGameObject?)ScannerList.Objects[HoverIndex].Get() is not { } hoveredObject)
        {
            return;
        }
        if (SimpleObject.Cast(hoveredObject.Link.CommonObject) is not { } simple)
        {
            return;
        }
        simple = ParentOf(simple);
        if (simple == null)
        {
            return;
        }
        EquippedObject? tipEquipped = EquippedObject.Cast(simple);
        if (tipEquipped != null && tipEquipped.IsCloaked())
        {
            return;
        }
        if (HudObjectInfo.IsUnvisitedSolar(simple))
        {
            tip.TextId = HudObjectInfo.GetTypeName(simple);
            if (tip.TextId != StringId.None)
            {
                tip.Id = (int)simple.GetId().Value;
                Liberty.Client.Screens.ToolTip.RequestTip(tip);
            }
        }
        else if (HudObjectText.Get(simple, tip.Text, simple.GetOwnerPlayer() != ClientId.None ? ObjectTextLines.Details : ObjectTextLines.Both, true))
        {
            tip.Id = (int)simple.GetId().Value;
            tip.TextId = ObjectNames.GetNameResourceId(simple);
            Liberty.Client.Screens.ToolTip.RequestTip(tip);
        }
    }

    public bool GetScreenPlace(in Vector position, float radius, ref Vector screen, ref float size, ref float distance)
    {
        IRenderCamera camera = Require(EngineCamera.Current);
        Vector view = camera.InverseTransform.RotateTranslate(position);
        bool onScreen = false;
        if (-view.Z >= camera.ZNear && ((EngineCamera)camera).VectorToScreen(ref screen, position))
        {
            onScreen = ClampToScreen(ref screen);
            screen.Z = 0.0f;
        }
        distance = (RequiredPlayerShip.GetPosition() - position).Magnitude();
        if (onScreen)
        {
            float radii = distance / radius * 10.0f;
            float scale = radii < 100.0f ? 10.0f * radii + 2000.0f : 3000.0f;
            size = scale / radii;
            if (size < MarkMinSize)
            {
                size = MarkMinSize;
            }
            else if (size > MarkMaxSize)
            {
                size = MarkMaxSize;
            }
        }
        return onScreen;
    }

    public void MakePlaces()
    {
        ScannerList = Require(Scanner).ScanList;
        Places.Clear();
        ClientGameObject? player = Space.GetPlayer();
        Ship? ship = player != null ? Ship.Cast(player.Link.CommonObject) : null;

        WaypointPlace.OnScreen = false;
        WaypointPlace.InSystem = false;
        WaypointPlace.Id = ObjectId.None;
        if (Player.WaypointCount > 0)
        {
            PlayerWaypoint? waypoint = Player.GetWaypoint(0);
            if (waypoint != null && waypoint.SystemId == Player.System)
            {
                Vector position = waypoint.Position;
                float radius = 40.0f;
                if (waypoint.ObjectId != ObjectId.None)
                {
                    if (ObjectDatabase.FindById(waypoint.ObjectId, ObjectKind.Any) is { } @object)
                    {
                        WaypointPlace.Id = waypoint.ObjectId;
                        radius = @object.RequiredCommonObject.Radius;
                        position = @object.RequiredCommonObject.Transform.Translation;
                    }
                }
                WaypointPlace.InSystem = true;
                WaypointPlace.WorldPosition = position;
                WaypointPlace.OnScreen = GetScreenPlace(position, radius, ref WaypointPlace.Position, ref WaypointPlace.Radius,
                    ref WaypointPlace.Distance);
                if (WaypointPlace.Radius < 30.0f)
                {
                    WaypointPlace.Radius = 30.0f;
                }
            }
        }

        ObjectivePlace.OnScreen = false;
        ObjectivePlace.InSystem = false;
        ObjectivePlace.Id = ObjectId.None;
        if (Player.GetObjectiveCount() > 0)
        {
            MissionObjective? objective = Player.GetObjective(0);
            Vector position = default;
            SystemId system = SystemId.None;
            if (objective != null && objective.GetLocation(ref position, ref system) && system == Player.System)
            {
                ObjectivePlace.InSystem = true;
                ObjectivePlace.WorldPosition = position;
                ClientGameObject? @object = objective.GetObject();
                ObjectivePlace.Id = @object != null ? @object.GetId() : ObjectId.None;
                ObjectivePlace.OnScreen = GetScreenPlace(position, 40.0f, ref ObjectivePlace.Position, ref ObjectivePlace.Radius,
                    ref ObjectivePlace.Distance);
                if (ObjectivePlace.Radius < 30.0f)
                {
                    ObjectivePlace.Radius = 30.0f;
                }
            }
        }

        float bestDistance = 0.0f;
        HoverSize = 1e8f;
        HoverIndex = -1;
        PickedObject = null;
        for (int entryIndex = 0; entryIndex < ScannerList.Count; entryIndex++)
        {
            TargetablePlace place = new();
            Places.Add(place);
            if (ScannerList.Objects[entryIndex].Get() is not { } @object)
            {
                continue;
            }
            if (ship == null)
            {
                continue;
            }

            place.WorldPosition = @object.GetPosition();
            place.Objective = ObjectivePlace.InSystem && @object.GetId() == ObjectivePlace.Id;
            place.Waypoint = WaypointPlace.InSystem && @object.GetId() == WaypointPlace.Id;
            place.Id = @object.GetId();
            ObjectType type = ObjectType.None;
            if (@object.QueryObjectType(ref type) != ObjectResult.Ok)
            {
                continue;
            }
            Ship? other = Ship.Cast(@object.GetCommonObject());
            if (other != null && other.IsPlayer())
            {
                place.PlayerShip = true;
            }
            if (type is ObjectType.Asteroid or ObjectType.NonTargetable)
            {
                continue;
            }
            ObjectKind kind = ObjectKind.Any;
            if (type.IsShip)
            {
                kind = ObjectKind.Ship;
            }
            else if (type.IsSolar)
            {
                kind = ObjectKind.Solar;
            }
            else if (type == ObjectType.Loot)
            {
                kind = ObjectKind.Loot;
            }
            if (kind != ObjectKind.Any)
            {
                if ((ClientSimple?)ObjectDatabase.Find(@object, kind) is { } databaseObject)
                {
                    place.Listed = databaseObject.Listed;
                }
            }

            Vector position = @object.GetCenterOfMass();
            float radius = @object.RequiredCommonObject.HierarchyRadius();
            Vector screen = default;
            float size = 0.0f;
            float distance = 0.0f;
            place.Type = type;
            if (GetScreenPlace(position, radius, ref screen, ref size, ref distance))
            {
                place.Position = screen;
                place.Radius = size;
                place.Distance = distance;
                place.OnScreen = true;
                if (Mouse.Position.X >= screen.X - size && Mouse.Position.X <= screen.X + size &&
                    Mouse.Position.Y >= screen.Y - size && Mouse.Position.Y <= screen.Y + size)
                {
                    if (size == HoverSize && distance > bestDistance)
                    {
                        continue;
                    }
                    HoverIndex = entryIndex;
                    bestDistance = distance;
                    HoverSize = size;
                }
            }
            else
            {
                place.OnScreen = false;
                place.Distance = distance;
            }
        }

        if (HoverIndex >= 0)
        {
            Places[HoverIndex].UnderMouse = true;
            return;
        }

        if (player == null || ship == null)
        {
            return;
        }
        SimpleObject? simple = SimpleObject.Cast(Pick.Object);
        if (simple == null || simple.Type is ObjectType.Asteroid or ObjectType.NonTargetable)
        {
            return;
        }
        Vector center = default;
        float pickRadius = simple.GetPhysicalRadius(ref center);
        float pickDistance = (center - player.GetPosition()).Magnitude();
        if (!(pickDistance / pickRadius < PickRadii))
        {
            return;
        }
        simple = ParentOf(simple);
        if (simple == null)
        {
            return;
        }
        PickedObject = simple;
        ObjectId id = simple.GetId();
        for (int entryIndex = 0; entryIndex < ScannerList.Count; entryIndex++)
        {
            SpaceObject? listedObject = ScannerList.Objects[entryIndex].Get();
            if (listedObject != null && listedObject.GetId() == id)
            {
                HoverIndex = entryIndex;
                Places[entryIndex].UnderMouse = true;
                return;
            }
        }
    }

    public void DrawListed()
    {
        ClientGameObject? player = Space.GetPlayer();
        if (Scanner == null || player == null)
        {
            return;
        }
        if (Ship.Cast(player.Link.CommonObject) is not { } ship)
        {
            return;
        }
        SpaceObject? target = ship.GetTarget();
        ObjectId targetId = target != null ? target.GetId() : ObjectId.None;

        OpenGl.Disable(GlCapability.Lighting);
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.Fog);
        EngineLight.DisableAll();
        RenderHost.Pipeline.States.Ambient = 0xFFFFFFFFu;
        RenderHost.Pipeline.States.CullMode = CullMode.None;
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);

        for (int entryIndex = 0; entryIndex < ScannerList.Count; entryIndex++)
        {
            if (ScannerList.Objects[entryIndex].Get() is not { } @object)
            {
                continue;
            }
            TargetablePlace place = Places[entryIndex];
            if (place.Type == ObjectType.None || @object.GetId() == targetId || place.Objective)
            {
                continue;
            }

            Rgba color = InterfaceColors.LightBlue;
            ObjectType flags = place.Type;
            bool hostile = false;
            if (player.Kind == ObjectKind.Ship)
            {
                color = NeuroNet.GetObjectColor(player, (ClientGameObject?)@object);
                if (NeuroNet.GetStanding(player, (ClientGameObject?)@object) == Standing.Hostile)
                {
                    hostile = true;
                }
            }
            if (flags == ObjectType.Loot)
            {
                color = InterfaceColors.White;
            }
            if (place.UnderMouse)
            {
                if (!NeuroNet.IsUnavailable())
                {
                    color = InterfaceColors.Blink(color);
                }
            }
            else
            {
                if (HudReceiver.IsSpeaker(@object.GetId()))
                {
                    color = InterfaceColors.Yellow;
                }
                float alpha = 1.25f - place.Distance * 0.0004f;
                if (flags == ObjectType.Loot)
                {
                    alpha *= 0.5f;
                }
                if (alpha < 0.0f)
                {
                    alpha = 0.0f;
                }
                else if (alpha > 1.0f)
                {
                    alpha = 1.0f;
                }
                color.A = (byte)FloatToInt(color.A * alpha);
            }
            if (flags.IsShip || flags == ObjectType.Loot || place.Objective || place.Listed)
            {
                DrawMark(place, color, hostile, place.Listed);
            }

            if (!place.OnScreen)
            {
                continue;
            }
            if (flags.IsShip)
            {
                if (!hostile)
                {
                    continue;
                }
            }
            else if (flags == ObjectType.Guided)
            {
                SpaceObject? itsTarget = null;
                @object.GetTarget(ref itsTarget);
                if (itsTarget == null || itsTarget.GetId() != player.GetId())
                {
                    continue;
                }
            }
            else if (flags != ObjectType.Mine)
            {
                continue;
            }
            AddLeadMark(LeadMarks, ship, @object);
        }
    }

    public void DrawMark(TargetablePlace place, in Rgba color, bool hostile, bool listed)
    {
        float radius = place.Radius;
        if (radius == 0.0f)
        {
            return;
        }
        Vector position = place.Position;
        Vector[] corners =
        {
            new Vector(-radius, -radius, 0.0f) + position,
            new Vector(radius, -radius, 0.0f) + position,
            new Vector(radius, radius, 0.0f) + position,
            new Vector(-radius, radius, 0.0f) + position,
        };
        uint argb = Rgba.ToArgb(color);
        uint rgb = argb & 0x00FFFFFF;

        float armShare = 0.2f - (radius - MarkMinSize) * 0.15f / (MarkMaxSize - MarkMinSize);
        Vector Along(in Vector from, in Vector toward) => (toward - from) * armShare + from;
        if (hostile)
        {
            Vector leftStart = Along(corners[0], corners[3]);
            WireControls.AddScreenLine(Along(corners[0], corners[1]), leftStart, argb, rgb, 2.0f);
            Vector rightEnd = Along(corners[2], corners[1]);
            WireControls.AddScreenLine(Along(corners[2], corners[3]), rightEnd, argb, rgb, 2.0f);
            rightEnd.Y += 1.0f;
            Vector rightStart = Along(corners[1], corners[2]);
            WireControls.AddScreenLine(Along(corners[1], corners[0]), rightStart, argb, rgb, 2.0f);
            Vector leftEnd = Along(corners[3], corners[0]);
            WireControls.AddScreenLine(leftEnd, Along(corners[3], corners[2]), argb, rgb, 2.0f);
            leftEnd.Y += 1.0f;
            if (listed)
            {
                WireControls.AddScreenLine(leftStart, leftEnd, argb, rgb, 2.0f);
                WireControls.AddScreenLine(rightStart, rightEnd, argb, rgb, 2.0f);
            }
        }
        else
        {
            void Bracket(int corner, int first, int second)
            {
                WireControls.AddScreenLine(Along(corners[corner], corners[first]), corners[corner], argb, rgb, 2.0f);
                WireControls.AddScreenLine(corners[corner], Along(corners[corner], corners[second]), argb, rgb, 2.0f);
            }
            Bracket(0, 1, 3);
            Bracket(2, 3, 1);
            Bracket(1, 0, 2);
            Bracket(3, 0, 2);
        }

        float half = armShare * radius;
        float width = half + half;
        if (place.PlayerShip)
        {
            if (listed)
            {
                argb = (uint)(((color.A & 0xff) << 24) | ((0 & 0xff) << 16) | ((0 & 0xff) << 8) | (0xFF & 0xff));
                rgb = (uint)(((0 & 0xff) << 24) | ((0 & 0xff) << 16) | ((0 & 0xff) << 8) | (0xFF & 0xff));
            }
            float height = width * 0.25f;
            DrawChevron(position, -radius, half, width, height, argb, rgb);
            DrawChevron(position, radius, half, -width, height, argb, rgb);
        }
        else if (listed)
        {
            DrawChevron(position, -radius, half, width, half, argb, rgb);
            DrawChevron(position, radius, half, -width, half, argb, rgb);
        }
    }

    public void DrawDiamond(TargetablePlace place, in Rgba color)
    {
        float radius = place.Radius;
        ref readonly Vector position = ref place.Position;
        Span<Vector> points = stackalloc Vector[4]
        {
            position + new Vector(0.0f, radius, 0.0f),
            position + new Vector(radius, 0.0f, 0.0f),
            position + new Vector(0.0f, -radius, 0.0f),
            position + new Vector(-radius, 0.0f, 0.0f),
        };
        uint argb = Rgba.ToArgb(color);
        uint rgb = argb & 0x00FFFFFF;
        for (int pointIndex = 0; pointIndex < 4; pointIndex++)
        {
            WireControls.AddScreenLine(points[pointIndex], points[(pointIndex + 1) % 4], argb, rgb, 2.0f);
        }
    }

    public void DrawPlaces()
    {
        RangeText.Show();
        s_hoverObjectId = ObjectId.None;
        OpenGl.SetCamera(WindowManager.Camera);
        ClientGameObject? player = Space.GetPlayer();
        if (Scanner != null && player != null)
        {
            if (Ship.Cast(player.Link.CommonObject) is not { } ship)
            {
                return;
            }

            bool waypointTarget = false;
            bool objectiveTarget = false;
            bool targetAtMarkedPlace = false;
            bool targetListed = false;
            SpaceObject? target = ship.GetTarget();
            ObjectId targetId = ObjectId.None;
            if (target != null)
            {
                targetId = target.GetId();
                if (LastTargetId != targetId)
                {
                    ZoomTime = 0.0f;
                    LastTargetId = targetId;
                }
                if (WaypointPlace.InSystem && target.GetPosition() == WaypointPlace.WorldPosition)
                {
                    waypointTarget = targetListed = targetAtMarkedPlace = true;
                }
                if (ObjectivePlace.InSystem && target.GetPosition() == ObjectivePlace.WorldPosition)
                {
                    objectiveTarget = targetListed = targetAtMarkedPlace = true;
                }
            }
            else
            {
                LastTargetId = ObjectId.None;
            }

            if (!waypointTarget && WaypointPlace.InSystem)
            {
                if (WaypointPlace.OnScreen)
                {
                    DrawDiamond(WaypointPlace, InterfaceColors.Waypoint);
                    Vector position = WindowManager.Camera.ScreenToView(WaypointPlace.Position.X,
                        WaypointPlace.Position.Y - WaypointPlace.Radius * 1.1f);
                    position *= -1.0f / position.Z;
                    DrawLabel(RangeText, WaypointLabel, position);
                }
                else
                {
                    DrawEdgeArrow(WaypointPlace);
                }
            }
            if (!objectiveTarget && ObjectivePlace.InSystem)
            {
                if (ObjectivePlace.OnScreen)
                {
                    DrawDiamond(ObjectivePlace, InterfaceColors.Waypoint);
                    Vector position = WindowManager.Camera.ScreenToView(ObjectivePlace.Position.X,
                        ObjectivePlace.Position.Y - ObjectivePlace.Radius * 1.1f);
                    position *= -1.0f / position.Z;
                    DrawLabel(RangeText, ObjectiveLabel, position);
                }
                else
                {
                    DrawEdgeArrow(ObjectivePlace);
                }
            }

            SortedDictionary<ObjectId, TextBlock> labels = [];
            for (int entryIndex = 0; entryIndex < ScannerList.Count; entryIndex++)
            {
                SpaceObject? @object = ScannerList.Objects[entryIndex].Get();
                TargetablePlace place = Places[entryIndex];
                if (@object == null)
                {
                    continue;
                }
                bool isTarget = @object.GetId() == targetId;
                if (isTarget)
                {
                    targetListed = true;
                }
                if (!place.OnScreen)
                {
                    DrawObjectArrow(@object, place, isTarget);
                    continue;
                }
                if (isTarget)
                {
                    if (!targetAtMarkedPlace)
                    {
                        DrawTargetPlace(@object, place);
                    }
                    continue;
                }
                if (!place.PlayerShip || !(place.Distance < 3000.0f))
                {
                    continue;
                }
                Vector position = WindowManager.Camera.ScreenToView(place.Position.X, place.Position.Y - place.Radius - 2.0f);
                position *= -1.0f / position.Z;
                if (Ship.Cast(@object.GetCommonObject()) is not { } other)
                {
                    continue;
                }

                if (!PlayerLabels.Remove(other.GetId(), out TextBlock? label))
                {
                    label = new TextBlock();
                    StringId shortName = StringId.None;
                    ReputationGroupId affiliation = default;
                    if (Reputation.Vibe.GetAffiliation(other.GetVibe(), ref affiliation, false))
                    {
                        shortName = Reputation.GetShortName(affiliation);
                    }
                    string name = "";
                    if (HudObjectText.IsShownFaction(shortName))
                    {
                        HudObjectText.AppendFaction(ref name, shortName);
                    }
                    name = name + other.GetPilotName();
                    SetUpLabel(label, PlayerNameFont, LabelWidth, name);
                }
                labels.Add(other.GetId(), label);
                DrawLabel(RangeText, label, position);
            }
            foreach (TextBlock stale in PlayerLabels.Values)
            {
                stale.Delete();
            }
            PlayerLabels = labels;

            if (!targetListed || targetAtMarkedPlace)
            {
                target = ship.GetTarget();
                if (target != null)
                {
                    TargetablePlace place = new();
                    target.QueryObjectType(ref place.Type);
                    place.WorldPosition = target.GetPosition();
                    if (place.Type.IsSolar || place.Type.IsShip || place.Type == ObjectType.Loot)
                    {
                        if ((ObjectDatabase.Find(target, ObjectKind.Any) as ClientSimple) is { } simple)
                        {
                            place.Listed = simple.Listed;
                        }
                    }
                    Ship? other = Ship.Cast(target.GetCommonObject());
                    if (other != null && other.IsPlayer())
                    {
                        place.PlayerShip = true;
                    }
                    Vector position = target.GetCenterOfMass();
                    float radius = target.RequiredCommonObject.HierarchyRadius();
                    Vector screen = default;
                    float size = 0.0f;
                    float distance = 0.0f;
                    bool shown = GetScreenPlace(position, radius, ref screen, ref size, ref distance);
                    if (shown)
                    {
                        place.Position = screen;
                        place.Radius = size;
                    }
                    place.Distance = distance;
                    place.Objective = ObjectivePlace.InSystem && target.GetPosition() == ObjectivePlace.WorldPosition;
                    place.Waypoint = WaypointPlace.InSystem && target.GetPosition() == WaypointPlace.WorldPosition;
                    if (shown)
                    {
                        DrawTargetPlace(target, place);
                    }
                    else
                    {
                        DrawObjectArrow(target, place, true);
                    }
                }
            }
        }
        RangeText.Hide();
    }

    public void DrawDistance(float closing, int distance, in Vector position)
    {
        int range = distance;
        if (closing > 0.0f)
        {
            range = FloatToInt(distance - closing);
            if (range < 0)
            {
                range = 0;
            }
        }
        string text;
        if (range <= 2000)
        {
            text = $"{range} M";
        }
        else
        {
            int thousands = range / 1000;
            text = $"{thousands}.{(range - thousands * 1000) / 100} K";
        }
        RangeText.SetTextAscii(text);
        RangeText.MoveTo(position);
        RangeText.Draw();
    }

    public void DrawTargetPlace(SpaceObject @object, TargetablePlace place)
    {
        ObjectType flags = place.Type;
        if (flags.IsShip)
        {
            if (Ship.Cast(@object.GetCommonObject()) is not { } targetShip)
            {
                return;
            }
            ReputationGroupId affiliation = default;
            if (!Reputation.Vibe.GetAffiliation(targetShip.GetVibe(), ref affiliation, false))
            {
                return;
            }
        }
        bool marked = false;
        if (HudContactList.IsWaypointOrObjective(@object.GetId()))
        {
            flags = ObjectType.Waypoint;
            marked = true;
        }
        ClientGameObject? player = Space.GetPlayer();
        bool speaking = HudReceiver.IsSpeaker(@object.GetId());
        bool hats = place.Listed || place.Objective;

        Vector corner = new Vector(0.08f, 0.05f, 0.0f);
        Vector offset = new Vector(0.091f, 0.0f, 0.0f);
        float scale = 1.0f - (1.0f - place.Radius / MarkMaxSize) * 0.25f;
        if (ZoomTime < ZoomDuration)
        {
            if (ZoomTime == 0.0f)
            {
                InterfaceSound.PlayOrRestart(InterfaceSoundId.TargetExpandBrackets);
            }
            ZoomTime += (float)FrameTiming.GetDelta();
            float zoom = ZoomTime / ZoomDuration;
            if (zoom < 1.0f)
            {
                if (scale > 0.25f)
                {
                    scale = (scale - 0.25f) * zoom + 0.25f;
                }
                corner *= zoom;
                offset *= zoom;
            }
        }

        Vector position = WindowManager.Camera.ScreenToView(place.Position.X, place.Position.Y);
        position *= -1.0f / position.Z;
        Transform transform = Transform.Identity;
        transform.Orientation.Scale(scale);
        transform.Translation = position;

        bool waypoint = flags == ObjectType.Waypoint;
        Rgba color = waypoint || place.Objective ? InterfaceColors.Waypoint : MarkColor(@object);
        if (speaking)
        {
            color = InterfaceColors.Yellow;
        }

        if (!waypoint && CurrentTargetCorner != null)
        {
            Vector mirrored = new Vector(-corner.X, corner.Y, corner.Z);
            float size = scale * 0.04f;
            ButtonIcons.Draw(CurrentTargetCorner, corner + position, color, size, 1, 0.0f);
            ButtonIcons.Draw(CurrentTargetCorner, position - corner, color, size, 2, 0.0f);
            ButtonIcons.Draw(CurrentTargetCorner, mirrored + position, color, size, 0, 0.0f);
            ButtonIcons.Draw(CurrentTargetCorner, position - mirrored, color, size, 3, 0.0f);
        }
        else if (waypoint && WaypointTarget != null)
        {
            float size = scale * 0.25f;
            float fade = ((position.X * position.X + position.Y * position.Y) * 4.0f - 0.01f) / 0.29f;
            if (fade > 1.0f)
            {
                fade = 1.0f;
            }
            else if (fade < 0.0f)
            {
                fade = 0.0f;
            }
            Rgba faded = color;
            faded.A = (byte)FloatToInt(fade * 255.0f + (1.0f - fade) * 150.0f);
            ButtonIcons.Draw(WaypointTarget, position, faded, size, 0, 0.0f);
        }
        if (hats && !waypoint)
        {
            ButtonIcons.Draw(CurrentTargetHat, position - offset, color, 0.04f, 0, 0.0f);
            ButtonIcons.Draw(CurrentTargetHat, position + offset, color, 0.04f, 1, 0.0f);
        }

        Bars bars = new(@object);
        if (waypoint)
        {
            transform.Translation += new Vector(0.003f, -0.04f, 0.0f);
        }
        OpenGl.WorldTransform(null, transform * WindowManager.Camera.Transform);
        bars.Draw(ReticleHullBar, ReticleShieldBar, false);

        float height = ReticleBox[3];
        if (place.Type == ObjectType.Waypoint)
        {
            Vector waypointRangePosition = position;
            waypointRangePosition.Y = scale * (height * 0.4f) + position.Y;
            DrawDistance(0.0f, FloatToInt(place.Distance), waypointRangePosition);
            Vector label = position;
            label.Y = scale * (height * 0.8f) + position.Y;
            DrawLabel(RangeText, place.Waypoint ? WaypointLabel : ObjectiveLabel, label);
            return;
        }

        Vector rangePosition = position;
        rangePosition.Y = height * 0.4f * scale + position.Y;
        float closing = 0.0f;
        if (@object.GetCommonObject() != null)
        {
            closing = @object.RequiredCommonObject.HierarchyRadius();
        }
        DrawDistance(closing, FloatToInt(place.Distance), rangePosition);

        Ship? ship = Ship.Cast(@object.GetCommonObject());
        SimpleObject? simple = SimpleObject.Cast(@object.GetCommonObject());
        bool isPlayer = ship != null && ship.OwnerPlayer != ClientId.None;
        if (simple != null)
        {
            int units = 1;
            if (Loot.Cast(simple) is { } loot)
            {
                units = (int)loot.Units;
            }
            int visited = HudObjectInfo.IsUnvisitedSolar(simple) ? 0 : 1;
            bool ring = simple.Type == ObjectType.TradelaneRing;
            bool gate = simple.Type == ObjectType.JumpGate;
            if (NameObjectId != simple.GetId() || NameUnits != units || visited != NameVisited)
            {
                EquippedObject? equipped = EquippedObject.Cast(simple);
                bool based = equipped != null && equipped.IsBase();
                WString name = new();
                if (HudObjectText.Get(simple, name, ship != null || based || ring || gate ? ObjectTextLines.Details : ObjectTextLines.Name, false))
                {
                    string text = "";
                    if (ship == null)
                    {
                        if (visited == 0)
                        {
                            string buffer = ResourceStrings.Load(HudObjectInfo.GetTypeName(simple), 128);
                            if (buffer.Length == 0)
                            {
                                buffer = "";
                            }
                            text = buffer;
                        }
                        else
                        {
                            text = text + name.Value;
                        }
                    }
                    else
                    {
                        ReputationGroupId affiliation = default;
                        if (Reputation.Vibe.GetAffiliation(ship.GetVibe(), ref affiliation, false))
                        {
                            StringId shortName = Reputation.GetShortName(affiliation);
                            if (HudObjectText.IsShownFaction(shortName))
                            {
                                HudObjectText.AppendFaction(ref text, shortName);
                            }
                        }
                        text = text + name.Value;
                    }
                    NameObjectId = simple.GetId();
                    NameUnits = units;
                    NameVisited = visited;
                    NameTime = 0.0f;
                    if (isPlayer)
                    {
                        SetUpLabel(PlayerNameLabel, PlayerNameFont, LabelWidth, text);
                    }
                    else
                    {
                        SetUpLabel(NameLabel, SmallFont, LabelWidth, text);
                    }
                }
                else
                {
                    NameUnits = -1;
                    NameVisited = -1;
                    NameObjectId = ObjectId.None;
                    NameTime = 0.0f;
                    (isPlayer ? PlayerNameLabel : NameLabel).Clear();
                }
            }
            if (ring)
            {
                NameTime += (float)FrameTiming.GetDelta();
                if (NameTime > 10.0f)
                {
                    NameObjectId = ObjectId.None;
                }
            }
            Vector named = position;
            named.Y = height * 0.55f * scale + position.Y;
            if (marked)
            {
                named.Y += 0.03f;
            }
            DrawLabel(RangeText, isPlayer ? PlayerNameLabel : NameLabel, named);
            if (place.Objective)
            {
                named = position;
                named.Y = (marked ? height : height * 0.7f) * scale + position.Y;
                DrawLabel(RangeText, ObjectiveLabel, named);
            }
        }
        if (ship != null)
        {
            int toughness = @object.GetToughness();
            if (toughness != Rank)
            {
                string buffer = "";
                if (toughness >= 0 && toughness < 10000)
                {
                    buffer = $"{toughness}";
                    Rank = toughness;
                }
                SetUpLabel(RankLabel, SmallFont, LabelWidth, buffer);
            }
            Vector ranked = position;
            ranked.Y = height * 0.34f * scale + position.Y;
            ranked.X = ReticleBox[2] * 0.37f * scale + ranked.X;
            DrawLabel(RangeText, RankLabel, ranked);
        }
        if (!place.Type.IsSolar)
        {
            AddLeadMark(LeadMarks, (Ship)RequiredPlayerShip.RequiredCommonObject, @object);
        }
    }

    public void DrawEdgeArrow(TargetablePlace place)
    {
        IRenderCamera camera = Require(EngineCamera.Current);
        Vector local = CameraTransform(camera).InverseRotateTranslate(place.WorldPosition);
        Vector edge = EdgePoint(local, ArrowDepth, EdgeArrowReach, EdgeArrowReach);
        if (WaypointArrow != null && WaypointArrowBackground != null)
        {
            ButtonIcons.Draw(WaypointArrowBackground, edge, s_arrowBackColor, 0.06f, 0, 0.0f);
            ButtonIcons.Draw(WaypointArrow, edge, InterfaceColors.Waypoint, 0.06f, 0, 0.0f);
        }
        if (IsMouseOn(edge, ArrowDepth, ArrowMouseSize))
        {
            s_hoverPlace = place;
            s_hoverObjectId = ObjectId.None;
        }
    }

    public void DrawObjectArrow(SpaceObject @object, TargetablePlace place, bool selected)
    {
        if (place.Type.IsShip)
        {
            if (Ship.Cast(@object.GetCommonObject()) is not { } ship)
            {
                return;
            }
            ReputationGroupId affiliation = default;
            if (!Reputation.Vibe.GetAffiliation(ship.GetVibe(), ref affiliation, false))
            {
                return;
            }
        }

        ObjectType flags = place.Type;
        bool playerShip = place.PlayerShip;
        bool loot = flags == ObjectType.Loot;
        bool speaking = HudReceiver.IsSpeaker(@object.GetId());
        bool listedOrObjective = place.Listed || place.Objective;
        bool waypoint = flags == ObjectType.Waypoint;
        float attitude = 0.0f;
        if (Space.GetPlayer() != null)
        {
            @object.GetAttitudeTowards(ref attitude, Space.GetPlayer());
        }

        if (!selected)
        {
            if (!listedOrObjective && !playerShip && !(attitude <= Reputation.HostileReputation))
            {
                return;
            }
            if (flags is ObjectType.Planet or ObjectType.DockingRing or ObjectType.JumpGate || place.Objective || place.Waypoint)
            {
                return;
            }
        }
        else
        {
            if (HudContactList.IsWaypointOrObjective(@object.GetId()))
            {
                waypoint = true;
            }
            ZoomTime = 0.0f;
        }

        float fade = 1.0f;
        if (!selected)
        {
            float from = loot ? 500.0f : 1500.0f;
            if (place.Distance > from)
            {
                fade = 1.0f - (place.Distance - from) * 0.001f;
            }
        }
        if (fade < 0.0f)
        {
            fade = 0.0f;
        }
        if (fade > 1.0f)
        {
            fade = 1.0f;
        }
        byte alpha = (byte)FloatToInt(fade * 255.0f);
        Rgba dark = s_arrowBackColor;
        dark.A = alpha;
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
        EngineLight.DisableAll();
        Rgba color = waypoint ? InterfaceColors.Waypoint : MarkColor(@object);
        if (speaking)
        {
            color = InterfaceColors.Yellow;
        }
        color.A = alpha;

        IRenderCamera camera = Require(EngineCamera.Current);
        Vector local = CameraTransform(camera).InverseRotateTranslate(@object.GetCenterOfMass());
        Transform arrow = default;
        Matrix3 rotate = OrientationMatrices.FromYawPitchRoll(new Vector(0.0f, 0.0f, 180.0f));
        Matrix3 orientation = OrientationMatrices.Look(new Vector(local.X, local.Y, 0.0f)) * rotate;
        arrow.Orientation = orientation;
        arrow.Translation = EdgePoint(local, ArrowDepth, ObjectArrowReachX, ObjectArrowReachY);
        float heading = 0.0f;
        if (!waypoint)
        {
            Vector zAxis = orientation.GetK();
            heading = SpaceMath.HeadingAngle(zAxis.X, zAxis.Y);
        }
        float angle = heading + MathConstants.Pi - MathConstants.Pi / 4.0f;

        if (!selected)
        {
            if (loot)
            {
                if (LootArrow != null && LootArrowBackground != null)
                {
                    ButtonIcons.Draw(LootArrowBackground, arrow.Translation, dark, 0.05f, 0, angle);
                    ButtonIcons.Draw(LootArrow, arrow.Translation, color, 0.05f, 0, angle);
                }
            }
            else if (!waypoint && !playerShip)
            {
                if (NonSelectedTargetArrow != null && NonSelectedArrowBackground != null)
                {
                    ButtonIcons.Draw(NonSelectedArrowBackground, arrow.Translation, dark, 0.05f, 0, angle);
                    ButtonIcons.Draw(NonSelectedTargetArrow, arrow.Translation, color, 0.05f, 0, angle);
                }
            }
            if (playerShip && PlayerArrow != null && PlayerArrowBackground != null)
            {
                ButtonIcons.Draw(PlayerArrowBackground, arrow.Translation, dark, 0.05f, 0, angle);
                ButtonIcons.Draw(PlayerArrow, arrow.Translation, color, 0.05f, 0, angle);
            }
        }

        if (!waypoint && !selected)
        {
            if (listedOrObjective && NonSelectedTargetHat != null)
            {
                ButtonIcons.Draw(NonSelectedTargetHat, arrow.Translation, color, 0.05f, 0, angle);
            }
        }
        else if (waypoint)
        {
            if (WaypointArrow != null && WaypointArrowBackground != null)
            {
                float size = selected ? 0.1f : 0.05f;
                ButtonIcons.Draw(WaypointArrowBackground, arrow.Translation, dark, size, 0, 0.0f);
                ButtonIcons.Draw(WaypointArrow, arrow.Translation, color, size, 0, 0.0f);
                if (IsMouseOn(arrow.Translation, ArrowDepth, ArrowMouseSize))
                {
                    s_hoverPlace = place;
                    s_hoverObjectId = ObjectId.None;
                }
            }
        }
        else
        {
            if (CurrentTargetArrow != null && CurrentTargetArrowOutline != null && PlayerArrow != null && CurrentTargetArrowHat != null)
            {
                if (listedOrObjective)
                {
                    ButtonIcons.Draw(CurrentTargetArrowHat, arrow.Translation, color, 0.1f, 0, angle);
                }
                if (playerShip)
                {
                    ButtonIcons.Draw(PlayerArrowBackground, arrow.Translation, dark, 0.1f, 0, angle);
                    ButtonIcons.Draw(PlayerArrow, arrow.Translation, color, 0.1f, 0, angle);
                }
                else
                {
                    ButtonIcons.Draw(CurrentTargetArrow, arrow.Translation, dark, 0.1f, 0, angle);
                    ButtonIcons.Draw(CurrentTargetArrowOutline, arrow.Translation, color, 0.1f, 0, angle);
                }
            }
            Bars bars = new(@object);
            OpenGl.WorldTransform(null, arrow * WindowManager.Camera.Transform);
            bars.Draw(ArrowHullBar, ArrowShieldBar, true);
            return;
        }

        if (!selected && IsMouseOn(arrow.Translation, ArrowDepth, ObjectArrowMouseSize))
        {
            s_hoverObjectId = place.Id;
            s_hoverPlace = null;
        }
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (NeuroNet.IsUnavailable() || WindowManager.MouseOver != null || @event != UserCommand.Button0)
        {
            return false;
        }
        if (Hud.IsMouseSteering() && !Hud.IsHidden())
        {
            return false;
        }
        if (KeyMap.State.Down)
        {
            ClickTaken = ChooseClickTarget(true);
            return false;
        }
        if (KeyMap.State.DoubleClick)
        {
            return false;
        }
        if (ClickTargetId == ObjectId.None && !ClickTaken)
        {
            ChooseClickTarget(false);
        }
        ClickTaken = false;
        if (ClickTargetId == ObjectId.None)
        {
            return false;
        }
        Hud.TargetObject(ClickTargetId, ClickTargetSubObject);
        return true;
    }

    public bool ChooseClickTarget(bool test)
    {
        ClickTargetSubObject = SubObjectIds.None;
        ClickTargetId = ObjectId.None;
        if (Space.GetPlayer() is not { } player)
        {
            return false;
        }
        GameObject? playerObject = player.Link.CommonObject;
        if (playerObject is not Ship)
        {
            return false;
        }

        if (s_hoverObjectId != ObjectId.None)
        {
            ClickTargetId = s_hoverObjectId;
            ClickTargetSubObject = SubObjectIds.None;
            return true;
        }

        if (s_hoverPlace == WaypointPlace || (s_hoverPlace != null && s_hoverPlace.Waypoint))
        {
            if (test)
            {
                return false;
            }
            HudContactList.ShowWaypoint(0);
            return true;
        }
        if (s_hoverPlace == ObjectivePlace || (s_hoverPlace != null && s_hoverPlace.Objective))
        {
            if (test)
            {
                return false;
            }
            HudContactList.ShowObjective(0);
            return true;
        }

        MakePlaces();
        static bool IsUnderMouse(TargetablePlace place) =>
            place.OnScreen && Mouse.Position.X >= place.Position.X - place.Radius &&
                Mouse.Position.X <= place.Position.X + place.Radius && Mouse.Position.Y >= place.Position.Y - place.Radius &&
                Mouse.Position.Y <= place.Position.Y + place.Radius;
        TargetablePlace? place = null;
        if (IsUnderMouse(WaypointPlace))
        {
            place = WaypointPlace;
        }
        else if (IsUnderMouse(ObjectivePlace))
        {
            place = ObjectivePlace;
        }
        if (place != null && (HoverIndex < 0 || HoverSize > place.Radius))
        {
            if (!test)
            {
                if (place == WaypointPlace)
                {
                    HudContactList.ShowWaypoint(0);
                }
                else
                {
                    HudContactList.ShowObjective(0);
                }
            }
            return !test;
        }

        if (HoverIndex >= 0 && ScannerList.Objects[HoverIndex].Get() is { } @object)
        {
            ClickTargetId = @object.GetId();
            ClickTargetSubObject = SubObjectIds.None;
            if (ParentSolar(@object.GetCommonObject()) is { } parent)
            {
                ClickTargetId = parent.GetId();
            }
        }
        else
        {
            float nearest = float.MaxValue;
            IRenderCamera camera = Require(EngineCamera.Current);
            PickResult picked = PickResult.PickScreen(camera, (float)Mouse.Position.X,
                (float)Mouse.Position.Y, playerObject, true);
            GetPickTarget(picked, ref ClickTargetId, ref ClickTargetSubObject);
            if (ClickTargetId != ObjectId.None)
            {
                nearest = picked.Distance * picked.Distance;
            }
            else
            {
                if (FindRingUnderMouse() is { } ring)
                {
                    ClickTargetId = ring.GetId();
                    nearest = (ring.GetPosition() - camera.Position).MagnitudeSquared();
                }
            }
            ClientGameObject? hostile = FindHostileUnderMouse();
            if (hostile != null && (hostile.GetPosition() - camera.Position).MagnitudeSquared() < nearest)
            {
                ClickTargetId = hostile.GetId();
                Log.Warning("Used Hostile Pick Assistance!");
            }
        }
        return ClickTargetId != ObjectId.None;
    }

    public void GetPickTarget(PickResult pick, ref ObjectId id, ref ushort subObject)
    {
        id = ObjectId.None;
        subObject = SubObjectIds.None;
        ClientGameObject? player = Space.GetPlayer();
        if ((player != null ? Ship.Cast(player.Link.CommonObject) : null) is not { } ship)
        {
            return;
        }
        if (SimpleObject.Cast(pick.Object) is not { } simple)
        {
            return;
        }

        float range = HudContactList.DefaultScannerRange;
        bool outOfRange = false;
        if (Scanner != null)
        {
            range = Scanner.GetRadarRange();
        }
        if (range < HudContactList.DefaultScannerRange)
        {
            Vector center = default;
            float radius = simple.GetPhysicalRadius(ref center);
            float distance = (center - ship.GetPosition()).Magnitude();
            if (MathF.Abs(distance - radius) > range)
            {
                outOfRange = true;
            }
        }
        if (!outOfRange && simple.Type is not (ObjectType.Asteroid or ObjectType.NonTargetable))
        {
            if (simple.Type.IsPlanetary)
            {
                id = simple.GetId();
            }
            else
            {
                Vector center = default;
                float radius = simple.GetPhysicalRadius(ref center);
                if ((center - ship.GetPosition()).Magnitude() / radius < PickRadii)
                {
                    id = simple.GetId();
                }
            }
        }

        EquippedObject? equipped = EquippedObject.Cast(pick.Object);
        if (equipped == null || outOfRange)
        {
            return;
        }
        if (ParentSolar(equipped) is { } parent)
        {
            id = parent.GetId();
            return;
        }
        subObject = equipped.InstanceToSubObjectId(pick.Instance);
        if (subObject == SubObjectIds.Root)
        {
            subObject = SubObjectIds.None;
        }
    }

    public ClientGameObject? FindRingUnderMouse()
    {
        ClientGameObject? found = null;
        float nearest = 1e20f;
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Solar); @object != null; @object = @object.Next)
        {
            SimpleObject? simple = SimpleObject.Cast(@object.Link.CommonObject);
            if (simple == null || simple.Type != ObjectType.TradelaneRing)
            {
                continue;
            }
            Vector position = @object.GetCenterOfMass();
            float radius = @object.RequiredCommonObject.HierarchyRadius();
            Vector screen = default;
            float size = 0.0f;
            float distance = 0.0f;
            if (GetScreenPlace(position, radius, ref screen, ref size, ref distance))
            {
                size += size;
                if (Mouse.Position.X >= screen.X - size && Mouse.Position.X <= screen.X + size &&
                    Mouse.Position.Y >= screen.Y - size && Mouse.Position.Y <= screen.Y + size && distance < nearest)
                {
                    found = @object;
                    nearest = distance;
                }
            }
        }
        if (nearest < 11000.0f)
        {
            return found;
        }
        return null;
    }

    public ClientGameObject? FindHostileUnderMouse()
    {
        if (Space.GetPlayer() is not { } player)
        {
            return null;
        }

        ClientGameObject? found = null;
        float nearest = float.MaxValue;
        float halfWidth = DisplayManager.ScreenWidth * 0.5f;
        float halfHeight = DisplayManager.ScreenHeight * 0.5f;
        float mouseX = (Mouse.Position.X - halfWidth) / DisplayManager.ScreenWidth;
        float mouseY = (Mouse.Position.Y - halfHeight) / DisplayManager.ScreenHeight;
        for (int entryIndex = 0; entryIndex < ScannerList.Count; entryIndex++)
        {
            if ((ClientGameObject?)ScannerList.Objects[entryIndex].Get() is not { } @object)
            {
                continue;
            }
            TargetablePlace place = Places[entryIndex];
            if (place.OnScreen && place.Type == ObjectType.Fighter && NeuroNet.GetStanding(player, @object) == Standing.Hostile)
            {
                float offsetX = mouseX - (place.Position.X - halfWidth) / DisplayManager.ScreenWidth;
                float offsetY = mouseY - (place.Position.Y - halfHeight) / DisplayManager.ScreenHeight;
                float radius = place.Radius / DisplayManager.ScreenWidth;
                if (offsetX * offsetX + offsetY * offsetY < radius * radius + HostilePickSlack && place.Distance < nearest)
                {
                    found = @object;
                    nearest = place.Distance;
                }
            }
        }
        return found;
    }

    public void GatherLeadMarks()
    {
        if (Space.GetPlayer() is not { } player)
        {
            return;
        }
        IRenderCamera camera = Require(EngineCamera.Current);
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.DynamicAsteroid); @object != null; @object = @object.Next)
        {
            if (@object.IsVanished())
            {
                continue;
            }
            if (!PhysicsSystem.GetCollisionState(@object.RequiredCommonObject))
            {
                continue;
            }
            Vector screen = new Vector(0.0f, 0.0f, 0.0f);
            if (!((EngineCamera)camera).VectorToScreen(ref screen, @object.GetPosition()))
            {
                continue;
            }
            if (!ClampToScreen(ref screen))
            {
                continue;
            }
            AddLeadMark(LeadMarks, (Ship)RequiredPlayerShip.RequiredCommonObject, @object);
        }
    }

    public void DrawLeadMarks()
    {
        ClientGameObject player = RequiredPlayerShip;
        SpaceObject? target = null;
        player.GetTarget(ref target);
        uint argb = Rgba.ToArgb(InterfaceColors.Red);
        uint rgb = argb & 0x00FFFFFF;
        foreach (var mark in LeadMarks)
        {
            if (mark.Object.Get() is not { } @object)
            {
                continue;
            }
            ObjectType type = ObjectType.None;
            @object.QueryObjectType(ref type);
            float size = 0.0f;
            if (@object == target)
            {
                size = DisplayManager.ScreenWidth * LeadMarkUnit * 6.0f;
            }
            else if ((type.IsShip && type != ObjectType.Capital) || type is ObjectType.Guided or ObjectType.Mine)
            {
                size = DisplayManager.ScreenWidth * LeadMarkUnit * 2.0f;
            }
            if (size != 0.0f)
            {
                ref readonly Vector screen = ref mark.ScreenPosition;
                WireControls.AddScreenLine(new Vector(screen.X - size, screen.Y, 0.0f), new Vector(screen.X + size, screen.Y, 0.0f), argb, rgb,
                    2.0f);
                WireControls.AddScreenLine(new Vector(screen.X, screen.Y - size, 0.0f), new Vector(screen.X, screen.Y + size, 0.0f), argb, rgb,
                    2.0f);
            }
        }
    }

    public void UpdateAim()
    {
        if (Space.GetPlayer() is not { } player)
        {
            return;
        }
        AimStanding = Standing.Neutral;
        ObjectId targetId = ObjectId.None;
        SpaceObject? target = null;
        player.GetTarget(ref target);
        if (target != null)
        {
            targetId = target.GetId();
        }

        bool stopAt = false;
        SimpleObject? simple = Pick.Object != null ? SimpleObject.Cast(Pick.Object) : null;
        if (simple != null && simple.GetVelocity().MagnitudeSquared() < 25.0f &&
            (simple.Type.IsSolar || simple.Type.IsShip || simple.Type == ObjectType.Loot))
        {
            stopAt = true;
            if (ObjectDatabase.Find(simple, ObjectKind.Any) is { } @object)
            {
                AimStanding = NeuroNet.GetStanding(player, @object);
            }
        }

        IRenderCamera camera = Require(EngineCamera.Current);
        LeadMark? found = null;
        float nearest = float.MaxValue;
        float range = stopAt ? Pick.Distance * Pick.Distance : float.MaxValue;
        Standing standing = Standing.Neutral;
        float halfWidth = DisplayManager.ScreenWidth * 0.5f;
        float halfHeight = DisplayManager.ScreenHeight * 0.5f;
        float mouseX = (Mouse.Position.X - halfWidth) / DisplayManager.ScreenWidth;
        float mouseY = (Mouse.Position.Y - halfHeight) / DisplayManager.ScreenHeight;
        foreach (var mark in LeadMarks)
        {
            float reach = mark.RequiredObject.GetId() == targetId ? LeadReachTarget : LeadReach;
            float offsetX = mouseX - (mark.ScreenPosition.X - halfWidth) / DisplayManager.ScreenWidth;
            float offsetY = mouseY - (mark.ScreenPosition.Y - halfHeight) / DisplayManager.ScreenHeight;
            float mouseDistance = offsetX * offsetX + offsetY * offsetY;
            if (mouseDistance < reach)
            {
                float distance = (mark.Lead - camera.Position).MagnitudeSquared();
                if (distance < range)
                {
                    range = distance;
                    nearest = mouseDistance;
                    found = mark;
                    standing = NeuroNet.GetStanding(player, (ClientGameObject?)mark.Object.Get());
                }
            }
        }

        AimAtMark = found != null;
        Vector ray = default;
        if (found != null)
        {
            AimStanding = standing;
            if ((ClientConfig.GetOption(ConfigOption.Player) <= 0 || ClientConfig.GetOption(ConfigOption.AutoAim) != 5) &&
                nearest < LeadReachExact)
            {
                Aim = found.Lead;
                return;
            }
            camera.ScreenToPoint(ref ray, (float)Mouse.Position.X, (float)Mouse.Position.Y);
            ray.Normalize();
            Aim = ray * (found.Lead - camera.Position).Magnitude() + camera.Position;
        }
        else
        {
            camera.ScreenToPoint(ref ray, (float)Mouse.Position.X, (float)Mouse.Position.Y);
            ray.Normalize();
            float gunRange = 0.0f;
            if (!((Ship)RequiredPlayerShip.RequiredCommonObject).GetFarthestActiveGunRange(ref gunRange))
            {
                gunRange = 1e10f;
            }
            if (stopAt && Pick.Distance < gunRange)
            {
                Aim = ray * Pick.Distance + camera.Position;
            }
            else
            {
                Aim = ray * gunRange + camera.Position;
            }
        }
    }

    public void UpdateTrailingIndicator()
    {
        TrailTime += (float)FrameTiming.GetDelta();
        if (TrailTime < TrailHalfPeriod)
        {
            return;
        }
        if (TrailTime >= TrailPeriod)
        {
            TrailTime = 0.0f;
            TrailPeriod = TrailHalfPeriod;
            TrailOff = !TrailOff;
        }
        bool trailed = false;
        ClientGameObject? player = Space.GetPlayer();
        if ((player != null ? Ship.Cast(player.Link.CommonObject) : null) is { } ship)
        {
            BehaviorManager? behavior = ship.GetBehaviorInterface();
            if (behavior != null && behavior.GetClosestTrailingShip() < TrailDistance)
            {
                trailed = true;
            }
        }
        TrailingIndicator.SetShown(trailed && !TrailOff);
    }

    private static readonly uint s_incomingTorpedoLineId = NicknameId.Create("incoming_torpedo");

    private static readonly uint s_incomingMissileLineId = NicknameId.Create("incoming_missile");

    public void UpdateMissileAlarm()
    {
        AlarmTime += (float)FrameTiming.GetDelta();
        if (AlarmTime < AlarmMinPeriod)
        {
            return;
        }
        bool blink = false;
        if (AlarmTime >= AlarmPeriod)
        {
            AlarmTime = 0.0f;
            AlarmOff = !AlarmOff;
            blink = true;
        }
        float nearest = 1.0e12f;
        bool incoming = false;
        if (Space.GetPlayer() is { } player)
        {
            for (int entryIndex = 0; entryIndex < ScannerList.Count; entryIndex++)
            {
                ClientGameObject? @object = (ClientGameObject?)ScannerList.Objects[entryIndex].Get();
                if (@object == null || Places[entryIndex].Type != ObjectType.Guided)
                {
                    continue;
                }
                SpaceObject? target = null;
                if (@object.GetTarget(ref target) != ObjectResult.Ok || target == null || target.GetId() != player.GetId())
                {
                    continue;
                }
                float distance = (player.GetPosition() - @object.GetPosition()).MagnitudeSquared();
                if (distance < nearest)
                {
                    nearest = distance;
                    incoming = true;
                    if (!AlarmSaid)
                    {
                        AlarmSaid = true;
                        Archetype.Munition? munition =
                            (Archetype.Munition?)@object.RequiredCommonObject.GetArchetype();
                        if (munition != null && munition.HardpointType == HardpointType.Torpedo)
                        {
                            Messaging.Say(s_incomingTorpedoLineId);
                        }
                        else
                        {
                            Messaging.Say(s_incomingMissileLineId);
                        }
                    }
                }
            }
        }
        MissileAlarm.SetShown(incoming && !AlarmOff);
        AlarmSaid = incoming;
        if (!incoming)
        {
            AlarmPeriod = AlarmMinPeriod;
            return;
        }
        if (blink)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.IncomingMissile);
        }
        AlarmPeriod = MathF.Sqrt(nearest) * 0.001f;
        if (AlarmPeriod < AlarmMinPeriod)
        {
            AlarmPeriod = AlarmMinPeriod;
        }
    }

    public void UpdateRadiation()
    {
        RadiationTime += (float)FrameTiming.GetDelta();
        if (RadiationTime < RadiationPeriod)
        {
            return;
        }
        RadiationTime -= RadiationPeriod;
        RadiationOff = !RadiationOff;
        RadiationAlarm.SetShown(HudWarnings.InRadiation() && !RadiationOff);
    }

    public void UpdateLagIndicator()
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }
        LagTime += (float)FrameTiming.GetDelta();
        if (LagTime < LagPeriod)
        {
            return;
        }
        LagTime -= LagPeriod;
        uint ping = ClientMain.HasServer && ClientMain.Server is RemoteServer.RemoteGameServer remote ? remote.PingDelay : 0;
        bool lag = ping > 600;
        if (ping > 1200)
        {
            LagOff = !LagOff;
            LagIndicator.SetColors(InterfaceColors.Red, InterfaceColors.Red);
        }
        else
        {
            LagOff = false;
            LagIndicator.SetColors(InterfaceColors.Yellow, InterfaceColors.Yellow);
        }
        LagIndicator.SetShown(lag && !LagOff);
    }
}
