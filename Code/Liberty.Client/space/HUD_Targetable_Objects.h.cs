
namespace Liberty.Client;

public partial class TargetablePlace
{
    public TargetablePlace()
    {
        flags = 0;
        position = new Vector(0.0f, 0.0f, 0.0f);
        worldPosition = new Vector(0.0f, 0.0f, 0.0f);
        id = 0;
        radius = 0.0f;
        underMouse = false;
        depth = 0.0f;
        listed = false;
        shown = false;
        playerShip = false;
        valid = true;
        objective = false;
        waypoint = false;
    }

    public uint flags;
    public Vector position;
    public Vector worldPosition;
    public uint id;
    public float radius;
    public bool underMouse;
    public float depth;
    public bool listed;
    public bool shown;
    public bool playerShip;
    public bool valid;
    public bool objective;
    public bool waypoint;
}

public partial class LeadMark
{
    public LeadMark(IObjRW? @object, in Vector lead, in Vector screen)
    {
        this.@object.CopyFrom(@object);
        this.lead = lead;
        this.screen = screen;
    }

    public Watcher<IObjRW> @object = new();
    public Vector lead;
    public Vector screen;

    protected virtual void Destruct()
    {
        @object.Delete();
    }

    public void Delete() => Destruct();
}

public partial class HUD_Targetable_Objects : WinControl, HUDItem, Event.Handler
{
    public CEScanner? scanner;
    public ScanList? list;
    public StdVector<TargetablePlace> places = new(() => new TargetablePlace());
    public TargetablePlace waypointPlace = new();
    public TargetablePlace objectivePlace = new();
    public int hoverIndex;
    public float hoverSize;
    public PickResult pick = new();
    public CSimple? pickedObject;
    public TextControl? rangeText;
    public WinControl? missileAlarm;
    public WinControl? trailingIndicator;
    public WinControl? radiationAlarm;
    public StaticControl? lagIndicator;
    public float alarmTime;
    public float alarmPeriod;
    public bool alarmOn;
    public float trailTime;
    public float trailPeriod;
    public bool trailOff;
    public float radiationTime;
    public bool radiationOn;
    public float lagTime;
    public bool lagOff;
    public ushort targetSubObj;
    public uint targetID;
    public bool alarmSaid;
    public Object3D targetArrowModel = new();
    public Object3D targetArrowHatModel = new();
    public Object3D targetArrowPlayerModel = new();
    public Object3D targetHealthModel = new();
    public Object3D targetShieldsModel = new();
    public Object3D targetArrowQuotesModel = new();
    public Object3D nonSelectedArrowModel = new();
    public Object3D nonSelectedArrowHatModel = new();
    public Object3D nonSelectedArrowQuotesModel = new();
    public Object3D nonSelectedPlayerArrowModel = new();
    public Object3D lootArrowModel = new();
    public float[] arrowHullBar = new float[4];
    public float[] arrowShieldBar = new float[4];
    public Object3D reticleModel = new();
    public Object3D reticleQuotesModel = new();
    public Object3D reticleArrowsModel = new();
    public Object3D reticleHealthModel = new();
    public Object3D reticleShieldsModel = new();
    public Object3D waypointReticleModel = new();
    public Object3D selectedWaypointModel = new();
    public Object3D nonSelectedWaypointModel = new();
    public float waypointReticleWidth;
    public float waypointReticleHeight;
    public float[] reticleBox = new float[4];
    public float[] reticleHullBar = new float[4];
    public float[] reticleShieldBar = new float[4];
    public ButtonIcon? currentTargetCorner;
    public ButtonIcon? currentTargetArrow;
    public ButtonIcon? currentTargetArrowOutline;
    public ButtonIcon? currentTargetArrowHat;
    public ButtonIcon? currentTargetHat;
    public ButtonIcon? waypointTarget;
    public ButtonIcon? waypointArrow;
    public ButtonIcon? lootArrow;
    public ButtonIcon? nsTargetArrow;
    public ButtonIcon? nsTargetHat;
    public ButtonIcon? playerArrow;
    public ButtonIcon? nsArrowBackground;
    public ButtonIcon? lootArrowBackground;
    public ButtonIcon? waypointArrowBackground;
    public ButtonIcon? playerArrowBackground;
    public TextBlock waypointLabel = new();
    public TextBlock objectiveLabel = new();
    public uint nameObject;
    public int nameUnits;
    public int nameVisited;
    public float nameTime;
    public TextBlock nameLabel = new();
    public TextBlock playerNameLabel = new();
    public int rank;
    public TextBlock rankLabel = new();
    public IFont? smallFont;
    public IFont? playerNameFont;
    public StdMap<uint, TextBlock> playerLabels = new(() => new TextBlock());
    public StdList<LeadMark> leadMarks = new();
    public Vector aim;
    public bool aimAtMark;
    public int aimAttitude;
    public uint lastTargetID;
    public float zoomTime;
    public bool clickTaken;

    public HUDItem_State HUDItem_state { get; } = new();
}

public static partial class Globals
{
    public static HUD_Targetable_Objects? targetableObjects;
}
