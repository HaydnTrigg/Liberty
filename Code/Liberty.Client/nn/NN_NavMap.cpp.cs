
namespace Liberty.Client;
using static Liberty.Client.NN_NavMap_cpp;

public partial class NeuroNetNavMap : WinControl, Event.Handler, ButtonMover
{
    private Object3D zoomedMap = new();
    private Object3D zoomedMap2 = new();
    private Object3D universeMap = new();
    private Vector labelPlace;
    private Matrix3 mapOrientation;
    private float zoom;
    private StdList<NavMapObject?> objects = new();
    private bool opened;
    private Vector mapCorner;
    private Vector mapSize;
    private Vector rectCorner;
    private Vector rectSize;
    private Vector[] corners = new Vector[4];
    private Vector pan;
    private bool moving;
    private float moveFade;
    private float moveTime;
    private float moveDuration;
    private Vector moveDelta;
    private Vector moveFrom;
    private float moveReach;
    private int nextView;
    private float reachX;
    private float reachZ;
    private uint shownTypes;
    private NavMapObject? playerMarker;
    private NavMapObject?[] waypointMarks = new NavMapObject?[99];
    private NavMapObject?[] objectiveMarks = new NavMapObject?[99];
    private int view;
    private bool dragging;
    private bool dragged;
    private int dragX;
    private int dragY;
    private Universe.ISystem? shownSystem;
    private float markerRadius;
    private float markRadius;
    private WinControl? universeButton;
    private WinControl? labelButton;
    private WinControl? setWaypointButton;
    private WinControl? bestPathButton;
    private WinControl? jumpToSystemButton;
    private WinControl? selectObjectButton;
    private WinControl? shipButton;
    private WinControl? closeButton;
    private StdList<NavMapJump?> jumps = new();
    private bool beamMode;
    private Vector zoomedMapPosition;
    private Vector zoomedMap2Position;
    private bool resourcesLoaded;
    private uint positionBase;
    private Vector basePosition;
    private StdVector<NavMapLane> lanes = new(() => new NavMapLane());
    private StdVector<NavMapRing> rings = new(() => new NavMapRing());
    private StdVector<NavMapLabel> labels = new(() => new NavMapLabel());
    private Universe.ISystem? requestedSystem;
    private bool layoutPending;
    private bool drawn;
    private bool allVisited;
    private ShapeMap shapes = new();
    private bool outlineZones;
    private Object3D groupMarker = new();
    private WinControl? systemTitle;
    private TextControl? debugText;
    private TextControl? noBestPathText;
    private bool fading;
    private WinControl? physicalButton;
    private WinControl? politicalButton;
    private WinControl? zoomInButton;
    private WinControl? zoomOutButton;
    private WinControl? infoButton;
    private WinControl? clearWaypointButton;
    private TextControl? missionTitle;
    private RichTextWin? missionText;
    private WinControl? clearWaypointsButton;
    private WinControl? clearWaypointsText;
    private WinControl? abortButton;
    private WinControl? abortText;
    private Vector popupPoint;
    private Vector popupPlace;
    private float targetU;
    private float targetV;
    private bool popupOpen;
    private Object3D[] digits = Arrays.New<Object3D>(10);
    private WinControl? abortYesButton;
    private WinControl? abortYesText;
    private WinControl? abortNoButton;
    private WinControl? abortNoText;
    private WinControl? popupBridge;
    private WireStaticControl?[] rowFrames = new WireStaticControl?[3];
    private UIScroll? rowScroll;
    private TextControl?[] rowTexts = new TextControl?[3];
    private int rowOver;
    private int rowFirst;
    private WinControl?[] houseLabels = new WinControl?[4];
    private WinControl?[] gridColumns = new WinControl?[8];
    private WinControl?[] gridRows = new WinControl?[8];
    private bool outlineFilter;
    private WinControl? patrolButton;
    private WinControl? missionButton;
    private WinControl? modeTitle;
    private StdVector<uint> objectiveZones = new();
    private Shape?[] batchShapes = new Shape?[9];
    private StdVector<Universe.IZone?> zones = new();
    private int objectiveKey;
    private Vector objectivePosition;
    private uint objectiveSystem;
    private float blinkTime;
    private bool blink;
    private WinControl? rightWindow;
    private WinControl? leftWindow;
    private bool panelsShown;
    private float pulseTime;
    private int unlit;
    private bool showObjectives;
    private Shape? waypathShape;
    private Shape?[] laneShapes = new Shape?[16];
    private WinControl? legendButton;
    private WinControl? basesButton;
    private Object3D legend = new();
    private TextControl?[] legendLabels = new TextControl?[5];
    private WinControl? mineableButton;
    private WinControl?[] reputationButtons = new WinControl?[3];
    private bool markerHeld;
    private float noBestPathTime;
    private float groupRequestTime;
    private int laneFrame;
    private float laneTime;
    private int waypointsListed;
    private EngineCamera camera = new();
    private NavMapVertex[]? laneVertices;
    private ushort[]? laneIndices;
    private int laneVertexCount;
    private int laneIndexCount;
    private uint laneVertexStart;
    private Vector lanePan;
    private float laneZoom;
    private uint laneSystem;
    private int laneCount;
    private NavMapVertex[]? batchVertices;
    private ushort[]? batchIndices;
    private int batchVertexCount;
    private int[] batchMinIndex = new int[16];
    private int[] batchVertexNum = new int[16];
    private int[] batchStart = new int[16];
    private int[] batchIndexCount = new int[16];
    private int[] batchTexture = new int[16];
    private int batchCount;
    private int batchIndexTotal;
    private float batchTime;
    private int batchShown;
    private uint batchVertexStart;
    private Vector batchPan;
    private float batchZoom;
    private uint batchSystem;
    private NavMapColorVertex[]? plainVertices;
    private ushort[]? plainIndices;
    private int plainVertexCount;
    private int plainIndexCount;
    private Vector plainPan;
    private float plainZoom;
    private uint plainSystem;
    private int plainFilter;
    private int plainMode;
    private float plainTime;
    private int plainShown;
    private uint plainVertexStart;
    private TextControl? briefingText;
    private WinControl? continueButton;
    private WinControl? continueText;
    private bool briefing;
    private uint[] hiddenSystems = new uint[4];
    private RichTextWin? infocard;
    private WinControl? closeInfocardButton;
    private WinControl? closeInfocardText;
    private int previousMode;
    private float scale;
    private TextControl?[] listNames = new TextControl?[15];
    private TextControl?[] listSystems = new TextControl?[15];
    private UIScroll? listScroll;
    private TextControl?[] listHeaders = new TextControl?[2];
    private bool byName;
    private StdVector<NavMapEntry> entries = new(() => new NavMapEntry());
    private StdVector<WString> names = new(() => new WString());
    private StdVector<WString> systems = new(() => new WString());
    private bool listBuilt;
    private int listFirst;

    public ButtonMover_State ButtonMover_state { get; } = new();
}

public partial class NeuroNetNavMap
{
    public NeuroNetNavMap()
    {
        labelPlace = new Vector(0.0f, 0.0f, 0.0f);
        zoom = 1.0f;
        opened = false;
        mapCorner = new Vector(-0.234f, -0.234f, 0.0f);
        mapSize = new Vector(0.468f, 0.468f, 0.0f);
        rectCorner = new Vector(0.0f, 0.0f, 0.0f);
        rectSize = new Vector(1.0f, 1.0f, 0.0f);
        pan = new Vector(0.0f, 0.0f, 0.0f);
        moving = false;
        moveFade = 0.0f;
        moveTime = 0.0f;
        moveDuration = 0.0f;
        moveDelta = new Vector(0.0f, 0.0f, 0.0f);
        moveFrom = new Vector(0.0f, 0.0f, 0.0f);
        moveReach = 1.0f;
        nextView = VIEW_UNIVERSE;
        reachX = MAP_REACH;
        reachZ = MAP_REACH;
        shownTypes = (OBJ_SOLARS & ~OBJ_NON_TARGETABLE) | OBJ_CAPITAL | OBJ_ASTEROID;
        playerMarker = null;
        view = VIEW_SYSTEM;
        dragging = false;
        dragged = false;
        dragX = 0;
        dragY = 0;
        shownSystem = null;
        markerRadius = 5000.0f;
        markRadius = 4500.0f;
        beamMode = false;
        zoomedMapPosition = new Vector(0.0f, 0.0f, MAP_DEPTH);
        zoomedMap2Position = new Vector(0.0f, 0.0f, OVERLAY_DEPTH);
        resourcesLoaded = false;
        positionBase = unchecked((uint)(-1));
        requestedSystem = null;
        layoutPending = false;
        drawn = false;
        allVisited = false;
        outlineZones = false;
        fading = false;
        popupPoint = new Vector(0.0f, 0.0f, 0.0f);
        popupPlace = new Vector(0.0f, 0.0f, 0.0f);
        targetU = 0.5f;
        targetV = 0.5f;
        popupOpen = false;
        rowOver = -1;
        rowFirst = 0;
        outlineFilter = false;
        objectiveKey = 0;
        objectiveSystem = 0;
        blinkTime = 0.0f;
        blink = false;
        panelsShown = false;
        pulseTime = 0.0f;
        unlit = -1;
        showObjectives = true;
        markerHeld = false;
        noBestPathTime = 0.0f;
        groupRequestTime = 0.0f;
        laneFrame = 0;
        laneTime = 0.0f;
        waypointsListed = -1;
        laneVertexCount = 0;
        laneIndexCount = 0;
        laneVertexStart = 0;
        lanePan = new Vector(0.0f, 0.0f, 0.0f);
        laneZoom = -1.0f;
        laneSystem = 0;
        laneCount = 0;
        batchVertexCount = 0;
        batchCount = 0;
        batchIndexTotal = 0;
        batchTime = RECOUNT_TIME;
        batchShown = 0;
        batchVertexStart = 0;
        batchPan = new Vector(0.0f, 0.0f, 0.0f);
        batchZoom = -1.0f;
        batchSystem = 0;
        plainVertexCount = 0;
        plainIndexCount = 0;
        plainPan = new Vector(0.0f, 0.0f, 0.0f);
        plainZoom = -1.0f;
        plainSystem = 0;
        plainFilter = -1;
        plainMode = -1;
        plainTime = RECOUNT_TIME;
        plainShown = 0;
        plainVertexStart = 0;
        briefingText = null;
        continueButton = null;
        continueText = null;
        briefing = false;
        previousMode = MODE_PHYSICAL;
        scale = 1.0f;
        byName = true;
        listBuilt = false;
        listFirst = 0;

        mapOrientation = Matrix3.Identity;
        global::System.Array.Clear(waypointMarks);
        global::System.Array.Clear(objectiveMarks);
        bestPathFailed = false;
        navMapObjectivesChanged = false;

        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            Globals.g_pServer!.RequestGroupPositions(clientID);
        }

        laneVertices = new NavMapVertex[LANE_VERTICES];
        laneIndices = new ushort[LANE_INDICES];
        batchVertices = new NavMapVertex[BATCH_VERTICES];
        batchIndices = new ushort[BATCH_INDICES];
        plainVertices = new NavMapColorVertex[PLAIN_VERTICES];
        plainIndices = new ushort[PLAIN_INDICES];

        if (rpVertexBuffer == null)
        {
            rpVertexBuffer = ClientDALib.Pipeline;
        }
        if (rpIndexBuffer == null)
        {
            rpIndexBuffer = ClientDALib.Pipeline;
        }
        if (rpDraw == null)
        {
            rpDraw = ClientDALib.Pipeline;
        }

        hiddenSystems[0] = Universe.get_system_id("St02");
        hiddenSystems[1] = Universe.get_system_id("St03");
        hiddenSystems[2] = Universe.get_system_id("St03b");
        hiddenSystems[3] = Universe.get_system_id("St02c");
    }

    protected override void Destruct()
    {

        zoomedMap.release();
        zoomedMap2.release();
        universeMap.release();
        groupMarker.release();
        legend.release();
        foreach (Object3D digit in digits)
        {
            digit.release();
        }
        delete_objects();
        shapes.unload();

        if (rpVertexBuffer != null)
        {
            if (fieldBuffer != 0)
            {
                rpVertexBuffer.DestroyVertexBuffer(fieldBuffer);
                fieldBuffer = 0;
            }
            if (shapeBuffer != 0)
            {
                rpVertexBuffer.DestroyVertexBuffer(shapeBuffer);
                shapeBuffer = 0;
            }
            if (laneBuffer != 0)
            {
                rpVertexBuffer.DestroyVertexBuffer(laneBuffer);
                laneBuffer = 0;
            }
            rpVertexBuffer = null;
        }
        if (rpIndexBuffer != null)
        {
            rpIndexBuffer = null;
        }
        if (rpDraw != null)
        {
            rpDraw = null;
        }

        for (int i = 0; i < systems.size(); i++)
        {
            systems[i].Delete();
        }
        for (int i = 0; i < names.size(); i++)
        {
            names[i].Delete();
        }
        legend.Delete();
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            digits[i].Delete();
        }
        groupMarker.Delete();
        universeMap.Delete();
        zoomedMap2.Delete();
        zoomedMap.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    private void delete_objects()
    {
        jumps.clear();
        foreach (NavMapObject? @object in objects)
        {
            @object!.Delete();
        }
        objects.clear();
        global::System.Array.Clear(waypointMarks);
        global::System.Array.Clear(objectiveMarks);
    }

    private void refresh_visit(NavMapObject? @object)
    {
        if (@object!.id == 0)
        {
            return;
        }
        byte state = 0;
        Player_GetVisitedState(@object.id, ref state);
        @object.visit |= state;
        @object.shown = (@object.visit & VISITED_SEEN) != 0;
        if (allVisited)
        {
            @object.shown = true;
        }
    }

    private bool is_hidden(Universe.ISystem? system)
    {
        if (system == null)
        {
            return true;
        }
        uint id = system.get_id();
        foreach (uint hidden in hiddenSystems)
        {
            if (hidden == id)
            {
                return true;
            }
        }
        return false;
    }

    private void show_system_title()
    {
        if (is_hidden(shownSystem))
        {
            systemTitle!.handle_message(TEXT_SET_IDS, IDS_HIDDEN_SYSTEM, 0);
            return;
        }
        string text = "";
        LoadResourceString(shownSystem!.get_name(), ref text, neuroNetBufferSize);
        text = text.ToUpperInvariant();
        systemTitle!.handle_message(TEXT_SET_TEXT, text, 0);
    }

    private static float[] setup_rowY = new float[] { 0.181f, 0.046f, -0.089f };

    private static string?[] setup_legendNames = new string?[] { "NavMapHostileLabel", "NavMapFriendlyLabel", "NavMapNeutralLabel", "NavMapPlayerShipLabel", "NavMapMissionWaypointsLabel" };

    private static float[] setup_legendY = new float[] { 0.194f, 0.09f, 0.14f, -0.047f, -0.198f };

    private static uint[] setup_legendIds = new uint[] { 0x553, 0x555, 0x556, 0x557, 0x3AF };

    public override bool setup(Win3D? parent, MsgArg param)
    {
        briefing = MissionBriefing_IsOpeningMap();
        set_model("Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp", null);
        rightWindow = create_static("NavMapRightWindow", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_right.cmp",
            new Vector(0.19f, -0.23f, -0.22f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0,
            0, false, new Vector(0.0f, 0.0f, 0.0f));
        leftWindow = create_static("NavMapLeftWindow", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_left.cmp",
            new Vector(1.045f, -0.23f, -0.22f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0,
            0, false, new Vector(0.0f, 0.0f, 0.0f));
        size = new Vector(0.35f, 0.33f, 0.0f);

        Vector buttonSize = new(0.018f, 0.018f, 0.0f);
        universeButton = create_button_control("NavMapUniverseButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_universebutton.3db", null, "ui_select_item", null,
            new Vector(-0.26f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, 0x219C, 0, 0);
        labelButton = create_button_control("NavMapLabelButton", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_labels.3db",
            null, "ui_select_item", null, new Vector(-0.214f, 0.295f, 0.0f), null, buttonSize, false, false, false,
            false, 0x416, 0, 0);
        closeButton = create_button_control("NavMapCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(0.258f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, (int)IDS_CLOSE, 0,
            0);
        if (briefing)
        {
            closeButton!.hide();
            briefingText = create_text("MissionBriefingText", "MissionObjective", new Vector(-0.76f, 0.47f, 0.0f), null, 1.48f,
                0.06f, 4.0f, 0x627, 1, 0, true);
            continueButton = create_button("NavMapContinueButton", "ui_select_item", new Vector(-0.004f, -0.443f, 0.0f),
                new Vector(0.153f, 0.036f, 0.0f), false, false, 0x326, 0, 0);
            continueText = create_text("NavMapContinueText", "ButtonText", new Vector(-0.76f, -0.418f, 0.0f), null, 1.51f,
                0.03f, 3.0f, 0x48E, 1, 0, true);
            ((Event.Handler)this).add(USER_CANCEL);
        }
        shipButton = create_button_control("NavMapShipButton", "Interface\\neuronet\\inventory\\gotoship.3db", null,
            "ui_select_item", null, new Vector(0.212f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, 0x4DE, 0,
            0);
        systemTitle = create_text("NavMapSystemName", "SubHeader", new Vector(-0.274f, -0.252f, 0.0f), null, 0.549f, 0.06f,
            2.2f, 0, 1, 0, true);
        debugText = create_text("NavMapDebugText", "Normal", new Vector(-0.314f, -0.222f, 0.0f), null, 0.64f, 0.06f, 2.2f,
            0x4D2, 1, 0, true);
        SetTextColor(debugText, colorYellow, true);
        noBestPathText = create_text("NavMapNoBestPathText", "Normal", new Vector(-0.314f, -0.222f, 0.0f), null, 0.64f, 0.06f,
            2.2f, 0x573, 1, 0, true);
        SetTextColor(noBestPathText, colorYellow, true);
        legendButton = create_button_control("NavMapLegendFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legendtoggle.3db", null, "ui_filter_select", null,
            new Vector(0.092f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, 0x54E, 0, 0);
        basesButton = create_button_control("NavMapBaseListFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_knownbases.3db", null, "ui_filter_select", null,
            new Vector(0.138f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, 0x3C7, 0, 0);
        physicalButton = create_button_control("NavMapPhysicalFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_physical.3db", null, "ui_filter_select", null,
            new Vector(-0.092f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, 0x4D3, 0, 0);
        physicalButton!.handle_message(WIN_SET_SELECTED, 1, 0);
        politicalButton = create_button_control("NavMapPoliticalFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_political.3db", null, "ui_filter_select", null,
            new Vector(-0.046f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, 0x4D4, 0, 0);
        patrolButton = create_button_control("NavMapPatrolFilter", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_patrol.3db",
            null, "ui_filter_select", null, new Vector(0.0f, 0.295f, 0.0f), null, buttonSize, false, false, false, false,
            0x521, 0, 0);
        mineableButton = create_button_control("NavMapmineableFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_minablezonefilter.3db", null, "ui_filter_select", null,
            new Vector(0.046f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, 0x54F, 0, 0);
        missionButton = create_button_control("NavMapMissionFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_missions.3db", null, "ui_filter_select", null,
            new Vector(-0.018f, 0.295f, 0.0f), null, buttonSize, false, false, false, false, 0x522, 0, 0);

        reputationButtons[REPUTATION_ALL] = create_button_control("NavMapAllFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_allzonefilter.3db", null, "ui_filter_select", null,
            new Vector(0.161f, 0.246f, 0.0f), null, buttonSize, false, false, false, false, 0x559, 0, 0);
        reputationButtons[REPUTATION_HOSTILE] = create_button_control("NavMapHostileFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_hostilezonefilter.3db", null, "ui_filter_select", null,
            new Vector(0.207f, 0.246f, 0.0f), null, buttonSize, false, false, false, false, 0x55A, 0, 0);
        reputationButtons[REPUTATION_FRIENDLY] = create_button_control("NavMapFriendlyFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_friendlyzonefilter.3db", null, "ui_filter_select", null,
            new Vector(0.253f, 0.246f, 0.0f), null, buttonSize, false, false, false, false, 0x55B, 0, 0);
        SetHidden([reputationButtons[0], reputationButtons[1], reputationButtons[2]], true);

        Vector popupSize = new(0.02f, 0.02f, 0.0f);
        Vector topRight = new(0.25f, 0.298f, 0.0f);
        Vector topLeft = new(-0.68f, 0.228f, 0.0f);
        zoomInButton = create_button_control("NavMapInZoom", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomin.cmp",
            null, "ui_select_item", null, topRight, null, popupSize, false, false, false, false, 0x4D5, 0, 0);
        ScaleModel(zoomInButton, 1.7f);
        zoomOutButton = create_button_control("NavMapOutZoom", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomout.cmp",
            null, "ui_select_item", null, topRight, null, popupSize, false, false, false, false, 0x4D6, 0, 0);
        ScaleModel(zoomOutButton, 1.7f);
        setWaypointButton = create_button_control("NavMapSetWaypointButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_addwaypoint.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, false, false, 0x4D7, 0, 0);
        ScaleModel(setWaypointButton, 1.7f);
        bestPathButton = create_button_control("NavMapBestPathButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_shortestpath.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, false, false, 0x56E, 0, 0);
        ScaleModel(bestPathButton, 1.7f);
        jumpToSystemButton = create_button_control("NavMapJumpGateButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_jumptosystem.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, false, false, 0x571, 0, 0);
        ScaleModel(jumpToSystemButton, 1.7f);
        selectObjectButton = create_button_control("NavMapSelectObjectButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selectorhand.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, false, false, 0x572, 0, 0);
        ScaleModel(selectObjectButton, 1.7f);
        infoButton = create_button_control("NavMapInfo", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_info.cmp", null,
            "ui_select_item", null, topRight, null, popupSize, false, false, false, false, 0x4D9, 0, 0);
        ScaleModel(infoButton, 1.7f);
        clearWaypointButton = create_button_control("NavMapClearWaypointButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_subtractwaypoint.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, false, false, 0x4D8, 0, 0);
        ScaleModel(clearWaypointButton, 1.7f);

        missionText = create_rich_text("NavMapInfoText", 0.27f, 0.33f, new Vector(PANEL_LEFT + 0.93f, -0.06f, 0.0f), true);
        missionText!.visible = false;
        infocard = create_rich_text("NavMapInfoCard", 0.43f, 0.41f, new Vector(0.4f, -0.02f, 0.0f), true);
        infocard!.visible = false;
        missionTitle = create_text("NavMapInfoTitle", "Normal", new Vector(PANEL_LEFT + 0.36f, 0.256f, 0.0f), null, 0.32f,
            0.03f, 2.1f, 0, 1, 0, true);
        clearWaypointsButton = create_button("NavMapClearAllWaypointsButton", "ui_select_item",
            new Vector(PANEL_RIGHT - 0.516f, -0.237f, 0.0f), new Vector(0.146f, 0.026f, 0.0f), false, false, 0x327, 0, 0);
        clearWaypointsText = create_text("NavMapClearAllWaypointsText", "ButtonText",
            new Vector(PANEL_RIGHT - 0.659f, -0.209f, 0.0f), null, 0.288f, 0.03f, 1.9f, 0x219D, 1, 0, true);
        abortButton = create_button("NavMapAbortMissionButton", "ui_select_item", new Vector(PANEL_LEFT + 0.53f, -0.23f, 0.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, false, 0x328, 0, 0);
        abortText = create_text("NavMapAbortMissionText", "ButtonText", new Vector(PANEL_LEFT + 0.397f, -0.206f, 0.0f), null,
            0.266f, 0.03f, 1.9f, 0x4DA, 1, 0, true);
        SetHidden([abortButton, abortText], true);
        abortYesButton = create_button("NavMapAbortYesButton", "ui_select_item", new Vector(PANEL_LEFT + 0.447f, -0.23f, 0.0f),
            new Vector(0.067f, 0.026f, 0.0f), false, false, 0x329, 0, 0);
        abortYesText = create_text("NavMapAbortYesText", "ButtonText", new Vector(PANEL_LEFT + 0.381f, -0.206f, 0.0f), null,
            0.132f, 0.03f, 1.9f, (int)IDS_YES, 1, 0, true);
        abortNoButton = create_button("NavMapAbortNoButton", "ui_select_item", new Vector(PANEL_LEFT + 0.617f, -0.23f, 0.0f),
            new Vector(0.067f, 0.026f, 0.0f), false, false, 0x32A, 0, 0);
        abortNoText = create_text("NavMapAbortNoText", "ButtonText", new Vector(PANEL_LEFT + 0.55f, -0.206f, 0.0f), null,
            0.132f, 0.03f, 1.9f, (int)IDS_NO, 1, 0, true);
        SetHidden([abortYesButton, abortYesText, abortNoButton, abortNoText], true);

        popupBridge = create_static("NavMapOptionBridge", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selector.3db",
            new Vector(0.0f, 0.0f, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0,
            false, new Vector(0.0f, 0.0f, 0.0f));
        popupBridge!.handle_message(WIN_HIDE, 1, 0);

        for (int i = 0; i < 3; i++)
        {
            string name1 = CFormat.Sprintf("NavMapMissionObjective%d", i + 1);
            rowFrames[i] = create_wire_static(name1, new Vector(PANEL_RIGHT - 0.547f, setup_rowY[i], 0.0f), new Vector(0.146f, 0.068f, 0.0f),
                false, false, 0, 0);
        }
        rowScroll = create_scroll("NavMapMissionObjectiveScroll", new Vector(PANEL_RIGHT + 0.3261f, -0.058f, 0.0f), 0.019f,
            0.285f, 0, 5, 3, false);
        for (int i = 0; i < 3; i++)
        {
            string name2 = CFormat.Sprintf("NavMapMissionObjectiveText%d", i + 1);
            rowTexts[i] = create_text(name2, "NewsMission", new Vector(PANEL_RIGHT - 0.686f, ROW_TEXT_Y[i], 0.0f), null, 0.285f,
                0.03f, 1.4f, 0, 0, 0, true);
            rowTexts[i]!.block!.set_wrap(true);
        }

        houseLabels[0] = create_text("NavMapLibertyLabel", "SubHeader", new Vector(-0.055f, -0.09f, 0.0f), null, 0.132f, 0.03f,
            1.9f, 0x4E1, 0, 0, true);
        houseLabels[1] = create_text("NavMapBretoniaLabel", "SubHeader", new Vector(-0.245f, -0.123f, 0.0f), null, 0.132f,
            0.03f, 1.9f, 0x4E2, 0, 0, true);
        houseLabels[2] = create_text("NavMapKusariLabel", "SubHeader", new Vector(0.005f, 0.121f, 0.0f), null, 0.132f, 0.03f,
            1.9f, 0x4E3, 0, 0, true);
        houseLabels[3] = create_text("NavMapRheinlandLabel", "SubHeader", new Vector(0.065f, -0.15f, 0.0f), null, 0.132f,
            0.03f, 1.9f, 0x4E4, 0, 0, true);
        SetHidden([houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3]], true);
        modeTitle = create_text("NavMapFilterTitle", "Normal", new Vector(-0.274f, 0.266f, 0.0f), null, 0.547f, 0.03f, 1.5f, 0,
            1, 0, true);

        string name;
        for (int i = 0; i < 8; i++)
        {
            name = Text.Fit(CFormat.Sprintf("NavMapGridLetter%c", 'A' + i), 255);
            gridColumns[i] = create_text(name, "Normal", new Vector(i * 0.07f - 0.279f, -0.294f, 0.0f), null, 0.08f, 0.03f,
                1.9f, (int)(FmtStrIds.IDS_GRID_LETTERS + (uint)i), 1, 0, true);
        }
        for (int i = 0; i < 8; i++)
        {
            name = Text.Fit(CFormat.Sprintf("NavMapGridNumber%d", i + 1), 255);
            gridRows[i] = create_text(name, "Normal", new Vector(-0.309f, 0.252f - i * 0.07f, 0.0f), null, 0.032f, 0.03f, 1.9f,
                (int)(IDS_GRID_ROW + (uint)i), 1, 0, true);
        }

        for (int i = 0; i < 5; i++)
        {
            legendLabels[i] = create_text(setup_legendNames[i], "Normal", new Vector(-0.159f, setup_legendY[i], 0.0f), null, 0.53f, 0.03f,
                2.2f, (int)setup_legendIds[i], 0, 0, true);
            legendLabels[i]!.handle_message(WIN_HIDE, 1, 0);
            SetTextColor(legendLabels[i], colorLightBlue, true);
        }

        closeInfocardButton = create_button("NavMapCloseInfocardButton", "ui_select_item", new Vector(0.0f, -0.254f, 0.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, false, 0x32B, 0, 0);
        closeInfocardText = create_text("NavMapCloseInfocardText", "ButtonText", new Vector(-0.133f, -0.229f, 0.0f), null,
            0.266f, 0.03f, 1.9f, 0x3A1, 1, 0, true);
        closeInfocardButton!.hide();
        closeInfocardText!.hide();

        for (int i = 0; i < 15; i++)
        {
            float y = 0.171f - i * 0.03f;
            name = Text.Fit(CFormat.Sprintf("NavMapBaseText%d", i), 255);
            listNames[i] = create_text(name, "ItemName", new Vector(-0.259f, y, 0.0f), null, 0.39f, 0.03f, 1.9f, 0, 0, 0, true);
            name = Text.Fit(CFormat.Sprintf("NavMapBaseSystemText%d", i), 255);
            listSystems[i] = create_text(name, "ItemName", new Vector(0.019f, y, 0.0f), null, 0.21f, 0.03f, 1.9f, 0, 0, 0, true);
        }
        listScroll = create_scroll("NavMapBaseListScroll", new Vector(0.829f, -0.058f, 0.0f), 0.019f, 0.406f, 0, 5, 3, false);
        listHeaders[0] = create_text("NavMapBaseTitleText", "SubHeader", new Vector(-0.261f, 0.219f, 0.0f), null, 0.279f,
            0.03f, 1.9f, 0x3CC, 0, 0, true);
        listHeaders[1] = create_text("NavMapSystemTitleText", "SubHeader", new Vector(0.016f, 0.219f, 0.0f), null, 0.219f,
            0.03f, 1.9f, 0x3CD, 0, 0, true);

        update_route_buttons();
        list_rows();
        update_jumps();
        close_popup();
        show_mission();
        list_rows();
        if (Player_GetObjectiveCount() > 0)
        {
            mapMode = MODE_MISSIONS;
        }
        else if (mapMode == MODE_INFOCARD || mapMode == MODE_BASES)
        {
            mapMode = MODE_PHYSICAL;
        }
        labelButton!.handle_message(WIN_SET_SELECTED, labelsShown, 0);
        set_mode(mapMode);
        select_reputation_view(reputationView);
        hide();
        set_offset(new Vector(0.624f, -0.23f, -0.22f));
        move_to(transform.Translation);
        return base.setup(parent, param);
    }

    private void load_resources()
    {
        if (resourcesLoaded)
        {
            return;
        }
        resourcesLoaded = true;

        zoomedMap.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\zoomedmap_liberty.3db", null, true);
        zoomedMap2.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\zoomedmap_liberty.3db", null, true);
        universeMap.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_prettymap.3db", null, true);

        DALib.Engine.SetPosition(zoomedMap.instance, zoomedMapPosition);
        Transform transform = DALib.Engine.GetTransform(zoomedMap.instance);
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                transform.Orientation[row, column] *= 1.5f;
            }
        }
        DALib.Engine.SetTransform(zoomedMap.instance, transform);
        DALib.Engine.UpdateInstance(zoomedMap.instance, 0, 0.0f);

        DALib.Engine.SetPosition(zoomedMap2.instance, zoomedMapPosition);
        DALib.Engine.UpdateInstance(zoomedMap2.instance, 0, 0.0f);

        DALib.Engine.SetPosition(universeMap.instance, zoomedMapPosition);
        transform = DALib.Engine.GetTransform(universeMap.instance);
        transform.Orientation[0, 0] *= 1.175f;
        transform.Orientation[1, 1] *= 1.5f;
        DALib.Engine.SetTransform(universeMap.instance, transform);
        DALib.Engine.UpdateInstance(universeMap.instance, 0, 0.0f);

        shapes.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NavMapTextures.ini", DALib.Data);
        for (int i = 0; i < 9; i++)
        {
            batchShapes[i] = shapes.find_shape(batchShapeNames[i]);
        }
        waypathShape = shapes.find_shape("nav_waypathtexture");
        for (int i = 0; i < 16; i++)
        {
            string name = CFormat.Sprintf("TLRanimated_%.2d", i + 1);
            laneShapes[i] = shapes.find_shape(name);
        }
    }

    private void open()
    {
        if (opened)
        {
            return;
        }
        opened = true;
        load_resources();
        pan = new Vector(0.0f, 0.0f, 0.0f);
        if (view != VIEW_UNIVERSE)
        {
            if (pendingSystem != 0)
            {
                shownSystem = Universe.get_system(pendingSystem);
                pendingSystem = 0;
            }
            else
            {
                shownSystem = Universe.get_system(Player_GetSystem());
            }
            drawn = false;
            layoutPending = true;
            show_system_title();
        }
        else
        {
            add_systems();
        }

        corners[0] = mapCorner;
        corners[1] = mapCorner + new Vector(mapSize.X, 0.0f, 0.0f);
        corners[2] = mapCorner + mapSize;
        corners[3] = mapCorner + new Vector(0.0f, mapSize.Y, 0.0f);
        SetHidden([universeButton, labelButton, physicalButton, politicalButton, patrolButton, missionButton,
            mineableButton, modeTitle, legendButton, basesButton, reputationButtons[0], reputationButtons[1],
            reputationButtons[2]], true);
        update();
    }

    private void add_player_marker()
    {
        Vector position = default;
        float heading = 0.0f;
        get_player_place(ref position, ref heading);
        playerMarker = add_object(NAVOBJ_PLAYER, 0, position, markerRadius, "NNM_SM_INFO_POSITION", (int)IDS_PLAYER_POSITION, 0,
            heading, 0, 0);
        if (playerMarker != null)
        {
            playerMarker.pulse = -1.0f;
            if (view != VIEW_UNIVERSE && shownSystem!.get_id() != Player_GetSystem())
            {
                playerMarker.shown = false;
            }
        }

        for (int i = 0; i < 10; i++)
        {
            string file = CFormat.Sprintf("Interface\\NeuroNet\\NavMap\\NewNavMap\\waypoint%d.3db", i);
            digits[i].load(file, null, true);
            digits[i].set_color(colorYellow);
            Transform transform = DALib.Engine.GetTransform(digits[i].instance);
            transform.Orientation.Scale(0.6f);
            DALib.Engine.SetTransform(digits[i].instance, transform);
        }
    }

    private void add_systems()
    {
        scale = 1.0f;
        reachX = MAP_REACH;
        reachZ = MAP_REACH;
        for (Universe.ISystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            float radius = (float)(CRuntime.rand() * 2000 / 0x8000 + 3000);
            ref readonly Vector grid = ref system.get_position();
            Vector position = default;
            position.X = grid.X * (1.0f / 15.0f) * 200000.0f - 100000.0f;
            position.Y = 0.0f;
            position.Z = grid.Y * (1.0f / 15.0f) * 200000.0f - 100000.0f + 5000.0f;

            NavMapObject? @object = add_object(NAVOBJ_SOLAR, OBJ_SUN, position, radius, "NAV_star", (int)system.get_name(),
                (int)system.get_ids_info(), 0.0f, system.get_id(), system.get_visit());
            if (@object == null)
            {
                continue;
            }
            @object.system = system;
            @object.colorKind = CRuntime.rand() * 7 / 0x8000;
            @object.pulse = (CRuntime.rand() * 900 / 0x8000 + 100) * 0.001f;
            @object.pulseSpeed = (CRuntime.rand() * 100 / 0x8000 + 1) * 0.01f;
            @object.baseRadius = radius;
            refresh_visit(@object);
        }
        update_jumps();
    }

    private void add_system_objects()
    {
        reachX = MAP_REACH;
        reachZ = MAP_REACH;
        lanes.clear();
        rings.clear();
        uint count = shownSystem!.get_object_count();
        if (is_hidden(shownSystem))
        {
            count = 0;
        }
        scale = shownSystem.get_nav_map_scale();

        Universe.ISystem.Object @object = new();
        for (uint i = 0; i < count; i++)
        {
            if (!shownSystem.get_object((int)i, @object))
            {
                continue;
            }
            Archetype.Solar? solar = Archetype.GetSolar(@object.archID);
            if (solar == null)
            {
                continue;
            }

            uint type = solar.type;
            if ((type & OBJ_TRADELANE_RING) != 0)
            {
                NavMapRing ring = new();
                ring.nickname = @object.nickname;
                ring.position = @object.position;
                ring.nextRing = @object.nextRing;
                ring.prevRing = @object.prevRing;
                rings.push_back(ring);
                if (@object.prevRing.Length != 0 && @object.nextRing.Length != 0)
                {
                    type = OBJ_NONE;
                }
            }
            if ((shownTypes & type) == 0 || type == OBJ_ASTEROID)
            {
                continue;
            }

            Archetype_Client.CliSolar cli = (Archetype_Client.CliSolar)solar.cliObj!;
            float angle = CentreAngle(type, @object.position.X, @object.position.Z);
            NavMapObject? mapObject = add_object(NAVOBJ_SOLAR, type, @object.position * scale, solar.solarRadius,
                cli.shapeName, (int)@object.idsName, (int)@object.idsInfo, angle, CreateID(@object.nickname), @object.visit);
            if (mapObject == null)
            {
                continue;
            }
            if ((type & OBJ_SUN) != 0)
            {
                mapObject.model.color.alpha = 0.99f;
            }
            if (@object.gotoSystem != 0)
            {
                mapObject.system = Universe.get_system(@object.gotoSystem);
            }
        }

        build_lanes();
        if (is_hidden(shownSystem))
        {
            zones.clear();
        }
        else
        {
            collect_zones();
        }
        if (!has_visited_system())
        {
            lanes.clear();
        }
    }

    private void build_lanes()
    {
        int count = rings.size();
        for (int i = 0; i < count; i++)
        {
            NavMapRing ring = rings[i];
            if (ring.prevRing.Length != 0 || ring.nextRing.Length == 0)
            {
                continue;
            }
            ring.nickname = "";
            string next = ring.nextRing;
            Vector from = ring.position;
            bool done = false;
            while (!done)
            {
                done = true;
                for (int j = 0; j < count; j++)
                {
                    NavMapRing other = rings[j];
                    if (other.nickname.Length == 0 || CRuntime.StrICmp(next, other.nickname) != 0)
                    {
                        continue;
                    }
                    lanes.push_back(new NavMapLane { start = from * scale, end = other.position * scale });
                    other.nickname = "";
                    from = other.position;
                    if (other.nextRing.Length != 0)
                    {
                        next = other.nextRing;
                        done = false;
                    }
                    break;
                }
            }
        }
        rings.clear();
    }

    private void get_player_place(ref Vector position, ref float heading)
    {
        heading = 0.0f;
        if (view == VIEW_UNIVERSE)
        {
            position = new Vector(0.0f, 0.0f, 0.0f);
            for (Universe.ISystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
            {
                if (system.get_id() == Player_GetSystem())
                {
                    ref readonly Vector grid = ref system.get_position();
                    position.X = grid.X * 13333.333f - 100000.0f;
                    position.Y = 0.0f;
                    position.Z = grid.Y * 13333.333f - 100000.0f + 5000.0f;
                    return;
                }
            }
            return;
        }

        position = Player_GetPosition();
        if (Player_InBase())
        {
            Universe.IBase? @base = Universe.get_base(Player_GetBase());
            if (@base != null)
            {
                position = get_base_position(@base.get_id(), Universe.get_system(Player_GetSystem()));
            }
        }
        else
        {
            ref Matrix3 orientation = ref Player_GetOrientation();
            float x = orientation.M02;
            float z = orientation.M22;
            float length = global::System.MathF.Sqrt(x * x + z * z);
            heading = -HeadingAngle(x / length, z / length) * (180.0f / MathConstants.Pi);
            while (heading < 0.0f)
            {
                heading += 360.0f;
            }
            while (heading >= 360.0f)
            {
                heading -= 360.0f;
            }
        }
        position *= scale;
    }

    private Vector get_base_position(uint @base, Universe.ISystem? system)
    {
        if (positionBase == @base)
        {
            return basePosition;
        }
        if (system != null)
        {
            if (FindDockingObject(system, @base, ref basePosition))
            {
                positionBase = @base;
                return basePosition;
            }
            Vector position = default;
            int solarInfocard = 0;
            if (NN_Help_FindMissionSolar(@base, ref position, ref solarInfocard))
            {
                return position;
            }
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    private NavMapObject? add_object(int kind, uint type, in Vector position, float radius, string? model, int ids, int infocardIds, float angle, uint id, byte visit)
    {
        NavMapObject @object = new();
        @object.kind = kind;
        @object.type = type;
        @object.position = position;
        @object.radius = radius;
        @object.baseRadius = radius;
        @object.angle = angle;
        @object.shown = true;
        @object.ids = ids;
        @object.infocard = infocardIds;
        @object.colorKind = 0;
        @object.waypoint = 0;
        @object.system = null;
        @object.id = id;
        @object.visit = visit;
        if (!LoadSpaceObject(@object, model))
        {
            @object.Delete();
            return null;
        }
        objects.push_back(@object);
        return @object;
    }

    public override bool hit_test(in Vector mouse)
    {
        if (base.hit_test(mouse))
        {
            return true;
        }
        if (!panelsShown)
        {
            return false;
        }
        Transform model = Transform.Identity;
        if (@object.is_valid())
        {
            model = DALib.Engine.GetTransform(@object.instance);
        }
        WinSize box = new(0.19f, 0.28f, 0.0f);
        Transform panel = model;
        panel.Translation += new Vector(0.54f, 0.0f, 0.0f);
        if (box.hit(panel, mouse))
        {
            return true;
        }
        panel = model;
        panel.Translation -= new Vector(0.536f, 0.0f, 0.0f);
        return box.hit(panel, mouse);
    }

    private bool get_mouse_point(ref Vector point)
    {
        float x = (float)MousePosition.X;
        float y = (float)MousePosition.Y;
        float dx = x - rectCorner.X;
        float dy = y - rectCorner.Y;
        if (!(dx >= 0.0f && dy >= 0.0f && dx < rectSize.X && dy < rectSize.Y))
        {
            return false;
        }

        Vector mouse = default;
        camera.ScreenToPoint(ref mouse, x, y);
        float depth = OVERLAY_DEPTH / mouse.Z;
        mouse.X *= depth;
        mouse.Y *= depth;
        if (view == VIEW_SYSTEM || view == VIEW_UNIVERSE)
        {
            point.X = mouse.X / (mapSize.X * 0.5f) * reachX;
            point.Z = -(mouse.Y / (mapSize.Y * 0.5f)) * reachZ;
            point.Y = 0.0f;
            return true;
        }
        if (view == VIEW_ZOOMED)
        {
            float u = mouse.X / (mapSize.X * 0.5f) * 0.5f + 0.5f;
            float v = -1.0f / (mapSize.Y * 0.5f) * mouse.Y * 0.5f + 0.5f;
            Vector shown = mapSize / zoom;
            Vector offset = new(u * shown.X, v * shown.Y, 0.0f);
            offset -= shown * 0.5f;
            offset -= new Vector(pan.X, -pan.Y, 0.0f);
            offset += mapSize * 0.5f;
            point.X = (offset.X / mapSize.X * 2.0f - 1.0f) * reachX;
            point.Z = (offset.Y / mapSize.Y * 2.0f - 1.0f) * reachZ;
            point.Y = 0.0f;
            return true;
        }
        return false;
    }

    private bool get_mouse_fraction(ref float u, ref float v)
    {
        float x = (float)MousePosition.X;
        float y = (float)MousePosition.Y;
        float dx = x - rectCorner.X;
        float dy = y - rectCorner.Y;
        if (!(dx >= 0.0f && dy >= 0.0f && dx < rectSize.X && dy < rectSize.Y))
        {
            return false;
        }

        Vector point = default;
        camera.ScreenToPoint(ref point, x, y);
        float depth = OVERLAY_DEPTH / point.Z;
        point.X *= depth;
        point.Y *= depth;
        u = point.X / (mapSize.X * 0.5f) * 0.5f + 0.5f;
        v = -(point.Y / (mapSize.Y * 0.5f)) * 0.5f + 0.5f;
        return true;
    }

    private bool get_window_point(ref Vector point)
    {
        float dx = MousePosition.X - rectCorner.X;
        float dy = MousePosition.Y - rectCorner.Y;
        if (!(dx >= 0.0f && dy >= 0.0f && dx < rectSize.X && dy < rectSize.Y))
        {
            return false;
        }

        Vector ray = PixelToWorld(interfaceCamera, MousePosition.X, MousePosition.Y);
        ray *= (offset.Z + transform.Translation.Z) / ray.Z;
        ray += new Vector(0.0025f, -0.001f, 0.0f);
        point = ray - get_position();
        point.Z = 0.0f;
        return true;
    }

    public override void move_to(in Vector position)
    {
        base.move_to(position);
        labelPlace = new Vector(position.X + 0.2f, position.Y - 0.25f, position.Z);
    }

    public override void draw()
    {
        WinControl?[] panels =
        [
            rightWindow, leftWindow, missionTitle, missionText, clearWaypointsButton, clearWaypointsText, abortButton,
            abortText, abortYesButton, abortYesText, abortNoButton, abortNoText, rowScroll
        ];
        foreach (WinControl? window in panels)
        {
            if (window != null && window.visible)
            {
                window.draw();
            }
        }
        if (briefing)
        {
            briefingText!.draw();
            continueButton!.draw();
            continueText!.draw();
        }
        for (int i = 0; i < 3; i++)
        {
            if (rowFrames[i] != null && rowFrames[i]!.visible && i != rowOver)
            {
                rowFrames[i]!.draw();
            }
            if (rowTexts[i] != null && rowTexts[i]!.visible)
            {
                rowTexts[i]!.draw();
            }
        }
        for (int i = 0; i < 3; i++)
        {
            if (rowFrames[i] != null && rowFrames[i]!.visible && i == rowOver)
            {
                rowFrames[i]!.draw();
            }
        }
        WireControls_ShareSides(rowFrames, 3);
        if (((ButtonMover)this).IsActive() || (!panelsShown && clearWaypointsButton!.visible))
        {
            NeuroNet_FlushControls();
        }
        draw_model();

        global::System.Span<int> viewport = stackalloc int[4];
        glGetIntegerv(GL_VIEWPORT, viewport);
        int width = FloatToInt(rectSize.X);
        int height = FloatToInt(rectSize.Y);
        int top = FloatToInt(rectCorner.Y);
        int left = FloatToInt(rectCorner.X);
        if (top + height > screenHeight)
        {
            height = screenHeight - top;
        }
        if (left + width > screenWidth)
        {
            width = screenWidth - left;
        }
        if (top < 0)
        {
            top = 0;
        }
        if (left < 0)
        {
            left = 0;
        }
        glViewport(left, screenHeight - top - height, width, height, "Lancer/nn/NN_NavMap.cpp", 2179);
        glCamera(camera);

        if (mapMode != MODE_INFOCARD && mapMode != MODE_BASES && mapMode != MODE_LEGEND)
        {
            if (view == VIEW_UNIVERSE)
            {
                ClientDALib.Renderer!.RenderInstance(camera, universeMap.instance, 1.0f, MAP_RENDER_FLAGS, null, null);
            }
            if (view == VIEW_SYSTEM || (nextView == VIEW_SYSTEM && view != VIEW_UNIVERSE))
            {
                ClientDALib.Renderer!.RenderInstance(camera, zoomedMap.instance, 1.0f, MAP_RENDER_FLAGS, null, null);
            }
            if (view == VIEW_ZOOMED || nextView == VIEW_ZOOMED)
            {
                ClientDALib.Renderer!.RenderInstance(camera, zoomedMap2.instance, 1.0f, MAP_RENDER_FLAGS, null, null);
            }
            if (view == VIEW_UNIVERSE)
            {
                draw_jumps();
            }
            else
            {
                draw_zone_shapes();
                draw_fields();
                draw_lanes();
                draw_zone_outlines();
            }
            draw_routes();
            if (GetConfigOption((int)CONFIG_OBJECTS) != 0)
            {
                draw_objects();
            }
            draw_group();
        }
        else
        {
            Transform saved = DALib.Engine.GetTransform(zoomedMap.instance);
            Transform full = Transform.Identity;
            full.Translation.Z = MAP_DEPTH;
            DALib.Engine.SetTransform(zoomedMap.instance, full);
            DALib.Engine.UpdateInstance(zoomedMap.instance, 0, 0.0f);
            ClientDALib.Renderer!.RenderInstance(camera, zoomedMap.instance, 1.0f, MAP_RENDER_FLAGS, null, null);
            DALib.Engine.SetTransform(zoomedMap.instance, saved);
            DALib.Engine.UpdateInstance(zoomedMap.instance, 0, 0.0f);
            if (mapMode == MODE_LEGEND)
            {
                if (legend.instance == -1)
                {
                    legend.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legend.3db", null, false);
                    DALib.Engine.SetPosition(legend.instance, zoomedMapPosition);
                    Transform scaled = DALib.Engine.GetTransform(legend.instance);
                    scaled.Orientation[0, 0] *= 1.175f;
                    scaled.Orientation[1, 1] *= 1.5f;
                    DALib.Engine.SetTransform(legend.instance, scaled);
                    DALib.Engine.UpdateInstance(legend.instance, 0, 0.0f);
                }
                ClientDALib.Renderer!.RenderInstance(camera, legend.instance, 1.0f, MAP_RENDER_FLAGS, null, null);
            }
        }
        if (fading)
        {
            zoomedMap.set_color(new RGBA(255, 255, 255, (byte)FloatToInt(moveFade * 255.0f)));
            ClientDALib.Renderer!.RenderInstance(camera, zoomedMap.instance, 1.0f, MAP_RENDER_FLAGS, null, null);
            zoomedMap.set_color(new RGBA(255, 255, 255, 255));
        }

        glViewport(viewport[0], viewport[1], viewport[2], viewport[3], "Lancer/nn/NN_NavMap.cpp", 2241);
        glCamera(interfaceCamera);
        if (view != VIEW_UNIVERSE && labelsShown)
        {
            draw_labels();
        }
        if (popupBridge!.visible)
        {
            NeuroNet_FlushControls();
        }
        drawn = true;

        WinControl?[] controls =
        [
            universeButton, labelButton, shipButton, closeButton, debugText, noBestPathText, physicalButton, legendButton,
            basesButton, politicalButton, houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3], patrolButton,
            missionButton, mineableButton, modeTitle, reputationButtons[0], reputationButtons[1], reputationButtons[2],
            zoomInButton, zoomOutButton, infoButton, clearWaypointButton, popupBridge, setWaypointButton, bestPathButton,
            jumpToSystemButton, selectObjectButton, infocard, closeInfocardButton, closeInfocardText
        ];
        foreach (WinControl? window in controls)
        {
            if (window!.visible)
            {
                window.draw();
            }
        }
        foreach (WinControl? label in gridColumns)
        {
            if (label != null && label.visible)
            {
                label.draw();
            }
        }
        foreach (WinControl? label in gridRows)
        {
            if (label != null && label.visible)
            {
                label.draw();
            }
        }

        if (mapMode == MODE_BASES)
        {
            Vector direction = PixelToWorld(interfaceCamera, MousePosition.X, MousePosition.Y);
            direction.Normalize();
            for (int i = 0; i < 15; i++)
            {
                if (listNames[i] == null || !listNames[i]!.visible || listSystems[i] == null || !listSystems[i]!.visible)
                {
                    continue;
                }
                RGBA color = colorLightBlue;
                if (listNames[i]!.hit_test(direction) || listSystems[i]!.hit_test(direction))
                {
                    color = BlinkColor();
                }
                SetTextColor(listNames[i], color, true);
                SetTextColor(listSystems[i], color, true);
                listNames[i]!.draw();
                listSystems[i]!.draw();
            }
            if (listScroll != null && listScroll.visible)
            {
                listScroll.draw();
            }
            for (int i = 0; i < 2; i++)
            {
                if (listHeaders[i] == null || !listHeaders[i]!.visible)
                {
                    continue;
                }
                RGBA color = colorLightBlue;
                if (byName == (i == 0))
                {
                    color = colorYellow;
                }
                else if (listHeaders[i]!.hit_test(direction))
                {
                    color = BlinkColor();
                }
                SetTextColor(listHeaders[i], color, true);
                listHeaders[i]!.draw();
            }
        }
        if (mapMode == MODE_LEGEND)
        {
            foreach (TextControl? label in legendLabels)
            {
                label!.draw();
            }
        }
        else if (mapMode != MODE_INFOCARD && mapMode != MODE_BASES && systemTitle != null && systemTitle.visible)
        {
            systemTitle.draw();
        }
        post_draw();
    }

    private void draw_objects()
    {
        uint target = 0;
        if (!Player_InBase())
        {
            GameObject? player = Space_GetPlayer();
            if (player != null)
            {
                IObjRW? targeted = ((Ship)player).get_cship()!.get_target();
                if (targeted != null)
                {
                    target = targeted.get_id();
                }
            }
        }

        foreach (NavMapObject? @object in objects)
        {
            if (!@object!.shown)
            {
                continue;
            }
            if (!moving)
            {
                if (view == VIEW_SYSTEM)
                {
                    if (@object.radius * scale < SMALLEST_DRAWN)
                    {
                        continue;
                    }
                }
                else if (view == VIEW_ZOOMED)
                {
                    Vector position1 = DALib.Engine.GetPosition(@object.model.instance);
                    float dx = position1.X - pan.X;
                    float dy = position1.Y - pan.Y;
                    if (dy * dy + dx * dx > 0.3f)
                    {
                        continue;
                    }
                }
            }
            if (drawn && blink && @object.kind == NAVOBJ_PLAYER)
            {
                continue;
            }
            if (drawn && blink && @object.kind == NAVOBJ_SOLAR && @object.id == target)
            {
                continue;
            }
            int number = @object.colorKind;
            if (drawn && @object.kind == NAVOBJ_OBJECTIVE && number == -1)
            {
                continue;
            }

            int instance = @object.model.instance;
            if (!drawn || (@object.kind != NAVOBJ_WAYPOINT && @object.kind != NAVOBJ_OBJECTIVE))
            {
                ClientDALib.Renderer!.RenderInstance(camera, instance, 1.0f, OBJECT_RENDER_FLAGS, null, null);
                continue;
            }

            if (number == 0)
            {
                Transform saved = DALib.Engine.GetTransform(instance);
                Transform scaled = saved;
                scaled.Orientation.Scale(0.4f);
                DALib.Engine.SetTransform(instance, scaled);
                DALib.Engine.UpdateInstance(instance, 0, 0.0f);
                ClientDALib.Renderer!.RenderInstance(camera, instance, 1.0f, OBJECT_RENDER_FLAGS, null, null);
                DALib.Engine.SetTransform(instance, saved);
                DALib.Engine.UpdateInstance(instance, 0, 0.0f);
                continue;
            }

            ClientDALib.Renderer!.RenderInstance(camera, instance, 1.0f, OBJECT_RENDER_FLAGS, null, null);
            Vector position = DALib.Engine.GetPosition(instance);
            if (number < 10)
            {
                int digit = digits[number].instance;
                DALib.Engine.SetPosition(digit, position);
                DALib.Engine.UpdateInstance(digit, 0, 0.0f);
                ClientDALib.Renderer!.RenderInstance(camera, digit, 1.0f, OBJECT_RENDER_FLAGS, null, null);
            }
            else
            {
                int tens = digits[number / 10].instance;
                DALib.Engine.SetPosition(tens, new Vector(position.X - DIGIT_OFFSET, position.Y, position.Z));
                DALib.Engine.UpdateInstance(tens, 0, 0.0f);
                ClientDALib.Renderer!.RenderInstance(camera, tens, 1.0f, OBJECT_RENDER_FLAGS, null, null);
                int ones = digits[number % 10].instance;
                DALib.Engine.SetPosition(ones, new Vector(position.X + DIGIT_OFFSET, position.Y, position.Z));
                DALib.Engine.UpdateInstance(ones, 0, 0.0f);
                ClientDALib.Renderer!.RenderInstance(camera, ones, 1.0f, OBJECT_RENDER_FLAGS, null, null);
            }
        }
    }

    public override void update()
    {
        base.update();
        ((ButtonMover)this).Update();
        update_panels();

        bool shown = shownSystem!.get_id() != Player_GetSystem() || view == VIEW_UNIVERSE;
        if (moving)
        {
            shown = false;
        }
        if (shown != shipButton!.visible)
        {
            shipButton.handle_message(WIN_HIDE, !shown, 0);
        }

        if (popupOpen)
        {
            Vector place = default;
            if (get_window_point(ref place))
            {
                place -= popupPlace;
                if (place.X * place.X + place.Y * place.Y > 0.005f)
                {
                    popupOpen = false;
                    close_popup();
                }
            }
        }

        corners[0] = mapCorner;
        corners[1] = mapCorner + new Vector(mapSize.X, 0.0f, 0.0f);
        corners[2] = mapCorner + mapSize;
        corners[3] = mapCorner + new Vector(0.0f, mapSize.Y, 0.0f);

        if (layoutPending && drawn)
        {
            layoutPending = false;
            add_system_objects();
            add_player_marker();
            place_objects();
            if (pendingPlace)
            {
                pendingPlace = false;
                pendingPosition *= scale;
                targetU = (pendingPosition.X + reachX) / (reachX + reachX);
                targetV = (pendingPosition.Z + reachZ) / (reachZ + reachZ);
                begin_pan();
            }
        }

        if (!moving && requestedSystem != null)
        {
            if (requestedSystem == shownSystem && (view == VIEW_ZOOMED || view == VIEW_SYSTEM))
            {
                requestedSystem = null;
            }
            else if (view == VIEW_SYSTEM || view == VIEW_ZOOMED)
            {
                set_mode(MODE_PHYSICAL);
                shownSystem = requestedSystem;
                show_system_title();
                zoom = 1.0f;
                fading = false;
                moving = false;
                to_system_view();
                nextView = view;
            }
            else
            {
                foreach (NavMapObject? @object in objects)
                {
                    if (@object!.system == requestedSystem)
                    {
                        shownSystem = @object.system;
                        begin_fade(VIEW_SYSTEM);
                        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_FADE);
                        break;
                    }
                }
            }
        }

        bool moved = false;
        float dt = (float)Timing_GetDelta();

        if (!ToolTip_IsRequested() && mapMode != MODE_LEGEND && mapMode != MODE_INFOCARD && mapMode != MODE_BASES)
        {
            Vector point = default;
            if (get_mouse_point(ref point))
            {
                NavMapObject? @object = find_object(point, false);
                if (@object != null)
                {
                    using ToolTipInfo tip = new();
                    if (@object.kind == NAVOBJ_OBJECTIVE && @object.text.str != null)
                    {
                        tip.text.assign(@object.text.str);
                        RequestTip(tip);
                    }
                    else
                    {
                        tip.ids = (uint)@object.ids;
                        tip.id = ToolTip_ObjectId(@object);
                        if (tip.ids != 0)
                        {
                            RequestTip(tip);
                        }
                    }
                }
                else if (view != VIEW_UNIVERSE)
                {
                    int reputation = find_group_member(point);
                    if (reputation != -1)
                    {
                        uint affiliation = 0;
                        if (Reputation.Vibe.GetAffiliation(reputation, ref affiliation, false) != 0 ||
                            affiliation == unchecked((uint)(-1)))
                        {
                            FmtStr first = new();
                            FmtStr last = new();
                            string? name = null;
                            if (Reputation.Vibe.GetName(reputation, first, last, ref name) == 0)
                            {
                                using ToolTipInfo tip = new();
                                tip.text.assign(name);
                                tip.id = reputation + 1;
                                RequestTip(tip);
                            }
                        }
                    }
                    else
                    {
                        Universe.IZone? zone = NavMap_FindZone(shownSystem, point / scale, true, false, allVisited);
                        if (zone != null)
                        {
                            using ToolTipInfo tip = new();
                            tip.ids = zone.get_name();
                            tip.id = ToolTip_ObjectId(zone);
                            if (tip.ids != 0)
                            {
                                RequestTip(tip);
                            }
                        }
                    }
                }
            }
        }

        if (dragging)
        {
            if (!moving && (mouseButtons & 1) != 0)
            {
                if (!dragged && global::System.Math.Abs(dragX - MousePosition.X) + global::System.Math.Abs(dragY - MousePosition.Y) > 4)
                {
                    dragged = true;
                }
            }
            else
            {
                dragging = false;
                dragged = false;
            }
            if (dragged)
            {
                int dx = MousePosition.X - dragX;
                int dy = dragY - MousePosition.Y;
                Vector move = new(dx * 2.0f / rectSize.X, dy * 2.0f / rectSize.Y, 0.0f);
                pan += move * (mapSize.X / (zoom + zoom));
                Vector half = mapSize * 0.5f;
                if (pan.X < -half.X)
                {
                    pan.X = -half.X;
                }
                else if (pan.X > half.X)
                {
                    pan.X = half.X;
                }
                if (pan.Y < -half.Y)
                {
                    pan.Y = -half.Y;
                }
                else if (pan.Y > half.Y)
                {
                    pan.Y = half.Y;
                }
                place_zoomed_map(view, 1.0f);
                dragX = MousePosition.X;
                dragY = MousePosition.Y;
                moved = true;
                place_grid_labels();
            }
        }

        Vector at = new(paneOffset.X + corners[0].X, paneOffset.Y + corners[2].Y, -1.25f);
        interfaceCamera.PointToScreen(ref rectCorner.X, ref rectCorner.Y, ref rectCorner.Z, at);
        rectCorner.X = global::System.MathF.Floor(rectCorner.X);
        rectCorner.Y = global::System.MathF.Floor(rectCorner.Y);
        at.X = paneOffset.X + corners[2].X;
        at.Y = paneOffset.Y + corners[0].Y;
        Vector end = default;
        interfaceCamera.PointToScreen(ref end.X, ref end.Y, ref end.Z, at);
        end.X = global::System.MathF.Floor(end.X);
        end.Y = global::System.MathF.Floor(end.Y);
        rectSize = end - rectCorner;
        global::Liberty.Engine.Cameras.ViewPane pane = new(FloatToInt(rectCorner.X), FloatToInt(rectCorner.Y),
            FloatToInt(rectSize.X + rectCorner.X), FloatToInt(rectSize.Y + rectCorner.Y));
        camera.set_clip(interfaceCamera.znear, interfaceCamera.zfar);
        camera.set_fovx(interfaceCamera.fovx);
        camera.set_pane(pane, true);

        if (view != VIEW_UNIVERSE)
        {
            if (playerMarker != null)
            {
                Vector position = default;
                float heading = 0.0f;
                get_player_place(ref position, ref heading);
                if (position.X != playerMarker.position.X || position.Y != playerMarker.position.Y ||
                    position.Z != playerMarker.position.Z || playerMarker.angle != heading)
                {
                    playerMarker.position = position;
                    playerMarker.angle = heading;
                    moved = true;
                }
            }
            if (update_route_marks())
            {
                moved = true;
            }
        }
        else
        {
            update_pulse();
            moved = true;
        }

        blinkTime += (float)Timing_GetDelta();
        while (blinkTime > 1.0f)
        {
            blinkTime -= 1.0f;
            blink = !blink;
        }

        if (moving)
        {
            moveTime += dt;
            if (moveTime >= moveDuration)
            {
                moveTime = moveDuration;
                moving = false;
                if (nextView == VIEW_UNIVERSE)
                {
                    fading = false;
                    if (view == VIEW_UNIVERSE)
                    {
                        set_view_text_color(colorLightBlue, false);
                        show_mission();
                    }
                    else
                    {
                        zoom = 1.0f;
                        to_universe_view();
                        begin_fade(VIEW_UNIVERSE);
                    }
                    return;
                }
                if (nextView == VIEW_SYSTEM && view != VIEW_ZOOMED)
                {
                    fading = false;
                    if (view == VIEW_SYSTEM)
                    {
                        set_view_text_color(colorLightBlue, false);
                        show_mission();
                    }
                    else
                    {
                        to_system_view();
                        show_system_title();
                        begin_fade(VIEW_SYSTEM);
                    }
                    return;
                }
                view = nextView;
                zoomedMap.set_color(new RGBA(255, 255, 255, 255));
                zoomedMap2.set_color(new RGBA(255, 255, 255, 255));
            }

            float t = 1.0f - (global::System.MathF.Cos(moveTime / moveDuration * MathConstants.Pi) + 1.0f) * 0.5f;
            moveFade = t;
            if (fading)
            {
                if (nextView == view)
                {
                    moveFade = 1.0f - t;
                }
                RGBA color = colorLightBlue;
                color.a = (byte)FloatToInt((1.0f - moveFade) * color.a);
                set_view_text_color(color, true);
            }
            else
            {
                pan = moveDelta * t;
                moved = true;
                zoom = reachX / (moveReach + pan.Z);
                pan.Z = 0.0f;
                pan += moveFrom;
                if (nextView != VIEW_UNIVERSE)
                {
                    if (view == VIEW_ZOOMED)
                    {
                        place_zoomed_map(view, 1.0f - t);
                        place_zoomed_map(nextView, t);
                    }
                    else if (view == VIEW_SYSTEM)
                    {
                        place_zoomed_map(nextView, t);
                        place_zoomed_map(view, 1.0f);
                    }
                }
                place_grid_labels();
            }
        }

        if (bestPathFailed)
        {
            bestPathFailed = false;
            noBestPathText!.handle_message(WIN_HIDE, 0, 0);
            noBestPathTime = 8.0f;
        }
        if (noBestPathTime > 0.0f)
        {
            noBestPathTime -= (float)Timing_GetDelta();
            if (noBestPathTime <= 0.0f)
            {
                noBestPathText!.handle_message(WIN_HIDE, 1, 0);
                noBestPathTime = 0.0f;
            }
        }

        groupRequestTime += (float)Timing_GetDelta();
        if (groupRequestTime > 30.0f)
        {
            groupRequestTime -= 30.0f;
            if (!global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                RequestGroupPositions();
            }
        }

        if (moved)
        {
            place_objects();
        }
    }

    private void set_view_text_color(in RGBA color, bool used)
    {
        SetTextColor(systemTitle, color, used);
        foreach (WinControl? label in houseLabels)
        {
            SetTextColor(label, color, used);
        }
        foreach (WinControl? label in gridColumns)
        {
            SetTextColor(label, color, used);
        }
        foreach (WinControl? label in gridRows)
        {
            SetTextColor(label, color, used);
        }
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        WinControl? control = arg1.Ref as WinControl;
        switch (message)
        {
            case SCROLL_CHANGED:
                if (control == rowScroll)
                {
                    rowFirst = arg2.AsInt();
                    list_rows();
                    return 1;
                }
                if (control == listScroll)
                {
                    listFirst = arg2.AsInt();
                    list_entries();
                    return 1;
                }
                goto case WIN_CLICKED;
            case WIN_CLICKED:
                if (((ButtonMover)this).IsActive())
                {
                    return 0;
                }
                return handle_click(control);
            case WIN_MOUSE_ENTER:
            case WIN_MOUSE_LEAVE:
                for (int i = 0; i < 3; i++)
                {
                    if (control == rowFrames[i])
                    {
                        if (message == WIN_MOUSE_ENTER)
                        {
                            rowOver = i;
                        }
                        else if (rowOver == i)
                        {
                            rowOver = -1;
                        }
                        return 0;
                    }
                }
                return 0;
        }
        return 0;
    }

    private int handle_click(WinControl? control)
    {
        if (control == universeButton)
        {
            if (moving)
            {
                return 0;
            }
            begin_fade(VIEW_UNIVERSE);
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_FADE);
            return 0;
        }
        if (control == abortButton)
        {
            show_abort_question();
            return 0;
        }
        if (control == abortYesButton)
        {
            abort_mission();
            return 0;
        }
        if (control == abortNoButton)
        {
            SetHidden([abortYesButton, abortYesText, abortNoButton, abortNoText], true);
            show_mission();
            return 0;
        }
        if (control == closeInfocardButton)
        {
            set_mode(previousMode);
            return 0;
        }
        if (control == labelButton)
        {
            labelsShown = !labelsShown;
            labelButton!.handle_message(WIN_SET_SELECTED, labelsShown, 0);
            return 0;
        }
        if (control == infoButton)
        {
            NavMapObject? @object = find_object(popupPoint, true);
            if (@object != null)
            {
                show_information(@object);
            }
            else
            {
                show_zone_information(popupPoint);
            }
            return 1;
        }
        if (control == setWaypointButton)
        {
            if (Player_HasMissionText())
            {
                return 1;
            }
            NavMapObject? @object = find_object(popupPoint, false);
            if (@object != null && @object.kind != NAVOBJ_WAYPOINT && @object.kind != NAVOBJ_OBJECTIVE)
            {
                popupPoint = @object.position;
            }
            Player_AddWaypoint(popupPoint / scale, shownSystem!.get_id(), 0);
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WAYPOINT);
            close_popup();
            if (showObjectives)
            {
                showObjectives = false;
                rowFirst = 0;
            }
            update_route_buttons();
            list_rows();
            update_jumps();
            return 1;
        }
        if (control == bestPathButton)
        {
            NavMapObject? @object = find_object(popupPoint, false);
            uint target = 0;
            if (@object != null && @object.kind != NAVOBJ_WAYPOINT && @object.kind != NAVOBJ_OBJECTIVE)
            {
                popupPoint = @object.position;
                target = @object.id;
            }
            float shownScale = scale;
            scale = 1.0f;
            Universe.ISystem? system = Universe.get_system(Player_GetSystem());
            if (system != null)
            {
                scale = system.get_nav_map_scale();
            }
            float playerScale = scale;
            Vector position = default;
            float heading = 0.0f;
            get_player_place(ref position, ref heading);
            scale = shownScale;
            Player_ReqBestPath(position * (1.0f / playerScale), popupPoint / scale, target, shownSystem!.get_id());
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WAYPOINT);
            close_popup();
            update_route_buttons();
            list_rows();
            update_jumps();
            return 1;
        }
        if (control == clearWaypointButton)
        {
            NavMapObject? @object = find_object(popupPoint, false);
            if (@object != null && @object.kind == NAVOBJ_WAYPOINT)
            {
                int count = Player_GetWaypointCount();
                for (int i = 0; i < count; i++)
                {
                    if (waypointMarks[i] == @object)
                    {
                        if (i <= rowFirst)
                        {
                            rowFirst = 0;
                        }
                        Player_RemoveWaypoint(i);
                        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WAYPOINT);
                        break;
                    }
                }
            }
            close_popup();
            if (Player_GetWaypointCount() == 0)
            {
                showObjectives = true;
            }
            update_route_buttons();
            list_rows();
            update_jumps();
            return 1;
        }
        if (control == clearWaypointsButton)
        {
            showObjectives = true;
            Player_ClearWaypoints();
            update_route_buttons();
            list_rows();
            update_jumps();
            return 0;
        }
        if (control == closeButton)
        {
            NeuroNet_CloseWindow();
            return 1;
        }
        if (control == continueButton)
        {
            MissionBriefing_SetDone();
            handle_command(WIN_COMMAND_HIDE, 0, 0);
            return 1;
        }
        if (control == shipButton)
        {
            requestedSystem = Universe.get_system(Player_GetSystem());
            return 0;
        }
        if (control == basesButton)
        {
            build_list();
            list_entries();
            set_mode(MODE_BASES);
            return 0;
        }

        StdPair<WinControl?, int>[] modes =
        [
            new(legendButton, MODE_LEGEND), new(physicalButton, MODE_PHYSICAL), new(politicalButton, MODE_POLITICAL),
            new(patrolButton, MODE_PATROL), new(missionButton, MODE_MISSIONS), new(mineableButton, MODE_MINEABLE)
        ];
        foreach (StdPair<WinControl?, int> mode in modes)
        {
            if (control == mode.first)
            {
                set_mode(mode.second);
                return 0;
            }
        }
        for (int i = 0; i < 3; i++)
        {
            if (control == reputationButtons[i])
            {
                select_reputation_view(i);
                return 0;
            }
        }

        if (control == selectObjectButton)
        {
            close_popup();
            if (view != VIEW_SYSTEM && view != VIEW_ZOOMED)
            {
                return 0;
            }
            NavMapObject? @object = find_object(popupPoint, false);
            if (@object == null)
            {
                return 0;
            }
            if (@object.kind == NAVOBJ_WAYPOINT)
            {
                if (@object.colorKind == 1)
                {
                    ContactList_ShowWaypoint(0);
                }
                return 1;
            }
            if (@object.kind == NAVOBJ_OBJECTIVE)
            {
                if (@object.colorKind == 1)
                {
                    ContactList_ShowObjective(0);
                }
                return 1;
            }
            ShipKeyCommand command = new();
            command.@event = USER_SET_TARGET;
            command.subTarget = SUBOBJ_ID_NONE;
            command.target = @object.id;
            Space_KeyCommand(command);
            return 1;
        }
        if (control == jumpToSystemButton)
        {
            close_popup();
            if (view != VIEW_SYSTEM && view != VIEW_ZOOMED)
            {
                return 0;
            }
            NavMapObject? @object = find_object(popupPoint, false);
            if (@object == null)
            {
                return 0;
            }
            if (@object.kind == NAVOBJ_SOLAR && @object.system != null)
            {
                requestedSystem = @object.system;
                return 1;
            }
            if (@object.kind == NAVOBJ_WAYPOINT)
            {
                PlayerWaypoint? waypoint = Player_GetWaypoint(@object.waypoint - 1);
                if (waypoint != null && waypoint.@object != 0)
                {
                    foreach (NavMapObject? other1 in objects)
                    {
                        if (other1!.shown && other1.id == waypoint.@object)
                        {
                            if (other1.system != null)
                            {
                                requestedSystem = other1.system;
                            }
                            return 1;
                        }
                    }
                }
            }
            if (@object.kind != NAVOBJ_OBJECTIVE)
            {
                return 0;
            }
            NavMapObject? other = find_object(popupPoint, true);
            if (other == null || other.kind != NAVOBJ_SOLAR || other.system == null)
            {
                return 0;
            }
            requestedSystem = other.system;
            return 1;
        }
        if (control == zoomInButton || control == zoomOutButton)
        {
            close_popup();
            switch (view)
            {
                case VIEW_UNIVERSE:
                    {
                        NavMapObject? @object = find_object(popupPoint, false);
                        if (@object == null)
                        {
                            return 1;
                        }
                        if (@object.kind == NAVOBJ_SOLAR || @object.kind == NAVOBJ_OTHER)
                        {
                            shownSystem = @object.system;
                            begin_fade(VIEW_SYSTEM);
                            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_FADE);
                        }
                        break;
                    }
                case VIEW_SYSTEM:
                    begin_pan();
                    break;
                case VIEW_ZOOMED:
                    {
                        if (dragged)
                        {
                            return 1;
                        }
                        close_popup();
                        float reach = reachX / zoom;
                        moveFrom = pan;
                        moveReach = reach;
                        moveDelta = -pan;
                        moveDelta.Z = reachX - reach;
                        moving = true;
                        nextView = VIEW_SYSTEM;
                        moveTime = 0.0f;
                        moveDuration = PAN_TIME;
                        ToolTip_Hide();
                        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_ZOOM_OUT);
                        break;
                    }
            }
            return 1;
        }
        if (control == listHeaders[0] || control == listHeaders[1])
        {
            sort_list(control == listHeaders[0]);
            list_entries();
            return 1;
        }
        for (int i = 0; i < 3; i++)
        {
            if (control != rowFrames[i])
            {
                continue;
            }
            if (showObjectives)
            {
                requestedSystem = get_objective_system(rowFirst + i);
                return 1;
            }
            int index = rowFirst + i;
            if (index >= 0 && index < Player_GetWaypointCount())
            {
                requestedSystem = Universe.get_system(Player_GetWaypoint(index)!.system);
            }
            return 1;
        }
        for (int i = 0; i < 15; i++)
        {
            if (control != listNames[i] && control != listSystems[i])
            {
                continue;
            }
            NavMapEntry entry = entries[listFirst + i];
            set_mode(MODE_PHYSICAL);
            shownSystem = Universe.get_system(entry.systemID);
            show_system_title();
            zoom = 1.0f;
            fading = false;
            moving = false;
            to_system_view();
            Vector position = entry.position * scale;
            targetU = (position.X + reachX) / (reachX + reachX);
            targetV = (position.Z + reachZ) / (reachZ + reachZ);
            begin_pan();
            return 1;
        }
        return 0;
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == WIN_COMMAND_SHOW)
        {
            if (parent != null)
            {
                move_to(parent.transform.Translation);
            }
            open();
            moveTime = moveDuration;
            show();
            beamMode = false;
            if (view != VIEW_UNIVERSE)
            {
                universeButton!.handle_message(WIN_HIDE, 0, 0);
                update_mode_buttons(false);
                if (objectiveZones.empty() && mapMode == MODE_MISSIONS)
                {
                    set_mode(MODE_PHYSICAL);
                }
                SetHidden([houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3]], true);
            }
            debugText!.handle_message(WIN_HIDE, !beamMode, 0);
            noBestPathText!.handle_message(WIN_HIDE, 1, 0);
            return false;
        }
        if (command == WIN_COMMAND_HIDE)
        {
            hide();
            Win3D_SetParent(this, null);
            Win3D_Destroy(this);
            return true;
        }
        return false;
    }

    public virtual bool handle(int @event)
    {
        if (@event == USER_CANCEL && briefing)
        {
            MissionBriefing_SetDone();
            handle_command(WIN_COMMAND_HIDE, 0, 0);
            return true;
        }
        return false;
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (@event!.key != KEY_BUTTON0 && @event.key != KEY_BUTTON1)
        {
            return false;
        }
        ToolTip_Hide();
        if (mapMode == MODE_LEGEND || mapMode == MODE_INFOCARD || mapMode == MODE_BASES)
        {
            return true;
        }
        float x = MousePosition.X - rectCorner.X;
        float y = MousePosition.Y - rectCorner.Y;
        if (!(x >= 0.0f && y >= 0.0f && x < rectSize.X && y < rectSize.Y))
        {
            return true;
        }

        if (@event.type == WINEVENT_PRESSED && view == VIEW_ZOOMED)
        {
            dragging = true;
            dragged = false;
            dragX = MousePosition.X;
            dragY = MousePosition.Y;
        }

        if (@event.type == WINEVENT_DOUBLE_CLICKED)
        {
            Vector point = default;
            if (!get_mouse_point(ref point))
            {
                return true;
            }
            NavMapObject? @object = find_object(point, false);
            if (@object != null)
            {
                if (@object.kind == NAVOBJ_SOLAR)
                {
                    show_information(@object);
                }
                return true;
            }
            show_zone_information(point);
            return true;
        }

        if (@event.type == WINEVENT_RELEASED && !dragged)
        {
            if (beamMode && (view == VIEW_SYSTEM || view == VIEW_ZOOMED))
            {
                if (Player_InBase())
                {
                    return true;
                }
                Vector point = default;
                if (!get_mouse_point(ref point))
                {
                    return true;
                }
                GameObject? player = Space_GetPlayer();
                if (player == null)
                {
                    return true;
                }
                CObject.cast(player)!.beam_object(point / scale, player.get_orientation(), false);
                beamMode = false;
                debugText!.handle_message(WIN_HIDE, 1, 0);
                return true;
            }
            click();
        }
        return true;
    }

    private void begin_fade(int next)
    {
        fading = true;
        moving = true;
        nextView = next;
        moveTime = 0.0f;
        moveDuration = FADE_TIME;
    }

    private void begin_pan()
    {
        close_popup();
        Vector half = mapSize * 0.5f;
        moveDelta.X = half.X - targetU * mapSize.X;
        moveDelta.Y = half.Y - (1.0f - targetV) * mapSize.Y;
        moveDelta.Z = 0.0f;
        moveDelta -= pan;
        moveTime = 0.0f;
        moving = true;
        nextView = VIEW_ZOOMED;
        moveDuration = PAN_TIME;
        moveFrom = pan;
        float reach = reachX / zoom;
        moveDelta.Z = reachX / ZOOMED_SCALE - reach;
        moveReach = reach;
        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_ZOOM_IN);
    }

    private void update_mode_buttons(bool hidden)
    {
        SetHidden([labelButton, physicalButton, politicalButton, patrolButton, mineableButton, modeTitle, legendButton,
            basesButton], hidden);
        missionButton!.handle_message(WIN_HIDE, objectiveZones.empty() || hidden, 0);
        bool filter = mapMode == MODE_POLITICAL || mapMode == MODE_PATROL;
        SetHidden([reputationButtons[0], reputationButtons[1], reputationButtons[2]], !filter || hidden);
    }

    private void to_system_view()
    {
        if (mapMode == MODE_INFOCARD)
        {
            set_mode(previousMode);
        }
        view = VIEW_SYSTEM;
        positionBase = unchecked((uint)-1);
        delete_objects();
        add_system_objects();
        add_player_marker();
        universeButton!.handle_message(WIN_HIDE, 0, 0);
        update_mode_buttons(is_hidden(shownSystem));
        SetHidden([houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3]], true);
        pan = new Vector(0.0f, 0.0f, 0.0f);
        place_zoomed_map(view, 1.0f);
        place_objects();
        place_grid_labels();
        foreach (WinControl? label in gridColumns)
        {
            label!.handle_message(WIN_HIDE, 0, 0);
        }
        foreach (WinControl? label in gridRows)
        {
            label!.handle_message(WIN_HIDE, 0, 0);
        }
    }

    private void to_universe_view()
    {
        view = VIEW_UNIVERSE;
        if (mapMode == MODE_LEGEND || mapMode == MODE_BASES)
        {
            set_mode(MODE_PHYSICAL);
        }
        else if (mapMode == MODE_INFOCARD)
        {
            set_mode(previousMode);
        }
        delete_objects();
        add_systems();
        add_player_marker();
        foreach (NavMapObject? @object in objects)
        {
            if (playerMarker != null && @object!.kind == NAVOBJ_SOLAR && @object.system!.get_id() == Player_GetSystem())
            {
                playerMarker.position = @object.position;
                break;
            }
        }
        SetHidden([labelButton, universeButton, physicalButton, politicalButton, patrolButton, missionButton,
            mineableButton, legendButton, basesButton, reputationButtons[0], reputationButtons[1], reputationButtons[2],
            modeTitle], true);
        SetHidden([houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3]], false);
        pan = new Vector(0.0f, 0.0f, 0.0f);
        place_objects();
        foreach (WinControl? label in gridColumns)
        {
            label!.handle_message(WIN_HIDE, 1, 0);
        }
        foreach (WinControl? label in gridRows)
        {
            label!.handle_message(WIN_HIDE, 1, 0);
        }
        systemTitle!.handle_message(TEXT_SET_IDS, IDS_UNIVERSE, 0);
    }

    private void set_mode(int mode)
    {
        int list = mode == MODE_BASES ? 1 : 0;
        for (int i = 0; i < 15; i++)
        {
            listNames[i]!.handle_message(TEXT_SET_CLICKABLE, list, 0);
            listSystems[i]!.handle_message(TEXT_SET_CLICKABLE, list, 0);
        }
        listHeaders[0]!.handle_message(TEXT_SET_CLICKABLE, list, 0);
        listHeaders[1]!.handle_message(TEXT_SET_CLICKABLE, list, 0);

        WinControl?[] modeButtons = new WinControl?[]
        {
            physicalButton, politicalButton, patrolButton, legendButton, basesButton, mineableButton, labelButton
        };
        if (mapMode == MODE_INFOCARD || mapMode == MODE_BASES)
        {
            infocard!.hide();
            closeInfocardButton!.hide();
            closeInfocardText!.hide();
            if (view == VIEW_UNIVERSE)
            {
                SetHidden([houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3]], false);
            }
            else
            {
                foreach (WinControl? button in modeButtons)
                {
                    button!.show();
                }
                if (!objectiveZones.empty())
                {
                    missionButton!.show();
                }
            }
        }

        mapMode = mode;
        physicalButton!.handle_message(WIN_SET_SELECTED, mapMode == MODE_PHYSICAL, 0);
        politicalButton!.handle_message(WIN_SET_SELECTED, mapMode == MODE_POLITICAL, 0);
        patrolButton!.handle_message(WIN_SET_SELECTED, mapMode == MODE_PATROL, 0);
        missionButton!.handle_message(WIN_SET_SELECTED, mapMode == MODE_MISSIONS, 0);
        legendButton!.handle_message(WIN_SET_SELECTED, mapMode == MODE_LEGEND, 0);
        basesButton!.handle_message(WIN_SET_SELECTED, mapMode == MODE_BASES, 0);
        mineableButton!.handle_message(WIN_SET_SELECTED, mapMode == MODE_MINEABLE, 0);
        bool filter = mapMode == MODE_POLITICAL || mapMode == MODE_PATROL;
        SetHidden([reputationButtons[0], reputationButtons[1], reputationButtons[2]], !filter);
        if (mapMode == MODE_INFOCARD)
        {
            foreach (WinControl? button in modeButtons)
            {
                button!.hide();
            }
            missionButton.hide();
        }
        modeTitle!.handle_message(TEXT_SET_IDS, modeTitles[mapMode], 0);
    }

    private void select_reputation_view(int filter)
    {
        reputationView = filter;
        for (int i = 0; i < 3; i++)
        {
            reputationButtons[i]!.handle_message(WIN_SET_SELECTED, reputationView == i, 0);
        }
    }

    private void update_route_buttons()
    {
        bool hide = Player_GetWaypointCount() == 0 || showObjectives;
        SetHidden([clearWaypointsButton, clearWaypointsText], hide);
    }

    private void close_popup()
    {
        SetHidden([zoomInButton, zoomOutButton, infoButton, setWaypointButton, bestPathButton, jumpToSystemButton,
            selectObjectButton, clearWaypointButton, popupBridge], true);
        popupOpen = false;
    }

    private void click()
    {
        if (moving)
        {
            return;
        }
        Vector point = default;
        if (!get_mouse_point(ref point))
        {
            return;
        }
        Vector place = default;
        if (!get_window_point(ref place))
        {
            return;
        }
        float u = 0.0f;
        float v = 0.0f;
        if (!get_mouse_fraction(ref u, ref v))
        {
            return;
        }
        if ((mapMode == MODE_POLITICAL || mapMode == MODE_PATROL) && u > 0.81f && v < -0.0133f)
        {
            return;
        }

        Vector at = place;
        at.X -= 0.038f;
        zoomInButton!.handle_message(WIN_SET_OFFSET, MsgArg.Of(at), 0);
        zoomOutButton!.handle_message(WIN_SET_OFFSET, MsgArg.Of(at), 0);
        jumpToSystemButton!.handle_message(WIN_SET_OFFSET, MsgArg.Of(at), 0);
        at = place;
        at.X += 0.038f;
        setWaypointButton!.handle_message(WIN_SET_OFFSET, MsgArg.Of(at), 0);
        selectObjectButton!.handle_message(WIN_SET_OFFSET, MsgArg.Of(at), 0);
        at = place;
        at.Y += 0.038f;
        infoButton!.handle_message(WIN_SET_OFFSET, MsgArg.Of(at), 0);
        at = place;
        at.Y -= 0.038f;
        clearWaypointButton!.handle_message(WIN_SET_OFFSET, MsgArg.Of(at), 0);
        bestPathButton!.handle_message(WIN_SET_OFFSET, MsgArg.Of(at), 0);

        bool end = false;
        bool waypoint = false;
        bool information = false;
        bool jumpable = false;
        NavMapObject? @object = find_object(point, false);
        if (@object != null)
        {
            if (@object.kind == NAVOBJ_WAYPOINT)
            {
                waypoint = true;
                int count = Player_GetWaypointCount();
                int last = -1;
                int first = 0x7FFFFFFF;
                for (int i = 0; i < count; i++)
                {
                    int number = Player_GetWaypoint(i)!.number;
                    if (number > last)
                    {
                        last = number;
                    }
                    if (number < first)
                    {
                        first = number;
                    }
                }
                if (@object.colorKind == last || @object.colorKind == first)
                {
                    end = true;
                }
                PlayerWaypoint? mark = Player_GetWaypoint(@object.waypoint - 1);
                if (mark != null && mark.@object != 0)
                {
                    foreach (NavMapObject? other in objects)
                    {
                        if (other!.shown && other.id == mark.@object)
                        {
                            if (other.system != null)
                            {
                                jumpable = true;
                            }
                            break;
                        }
                    }
                }
            }
            else if (@object.kind == NAVOBJ_OBJECTIVE)
            {
                NavMapObject? other = find_object(point, true);
                if (other != null && view != VIEW_UNIVERSE && other.system != null)
                {
                    information = true;
                    jumpable = true;
                }
            }
            else if (@object.kind == NAVOBJ_SOLAR || @object.kind == NAVOBJ_OTHER)
            {
                information = true;
                if (view != VIEW_UNIVERSE && @object.system != null)
                {
                    jumpable = true;
                }
            }
            if (@object.kind == NAVOBJ_WAYPOINT || @object.kind == NAVOBJ_OBJECTIVE)
            {
                NavMapObject? other = find_object(point, true);
                if (other != null && other.kind == NAVOBJ_SOLAR)
                {
                    information = true;
                }
            }
        }
        if (view == VIEW_UNIVERSE && !information)
        {
            return;
        }
        bool zone = false;
        if (!information && NavMap_FindZone(shownSystem, point / scale, false, true, allVisited) != null)
        {
            information = true;
            zone = true;
        }

        popupPoint = point;
        popupPlace = place;
        targetU = u;
        targetV = v;
        popupOpen = true;
        popupBridge!.handle_message(WIN_HIDE, 0, 0);
        place += popupBridge.hardpointTransform.Translation;
        popupBridge.handle_message(WIN_SET_OFFSET, MsgArg.Of(place), 0);
        if (view == VIEW_ZOOMED)
        {
            zoomOutButton.handle_message(WIN_HIDE, jumpable, 0);
        }
        else
        {
            zoomInButton.handle_message(WIN_HIDE, jumpable, 0);
        }

        bool full = Player_GetLastWaypointNumber() >= PLAYER_MAX_WAYPOINTS;
        bool selectable = false;
        if (information || end)
        {
            selectable = true;
            if (view == VIEW_UNIVERSE || Player_InBase())
            {
                selectable = false;
            }
            if (shownSystem!.get_id() != Player_GetSystem())
            {
                selectable = false;
            }
            if (view == VIEW_SYSTEM && !end && @object != null && scale * @object.radius < 700.0f)
            {
                selectable = false;
            }
            if (end && @object!.colorKind != 1)
            {
                selectable = false;
            }
        }
        clearWaypointButton.handle_message(WIN_HIDE, !(end && view != VIEW_UNIVERSE), 0);
        infoButton.handle_message(WIN_HIDE, !information, 0);
        bool mission = Player_GetObjectiveCount() > 0 && Player_HasMissionText();
        if (zone)
        {
            selectable = false;
            information = false;
        }
        bool blocked = full || end || view == VIEW_UNIVERSE || waypoint || mission;
        setWaypointButton.handle_message(WIN_HIDE, blocked || information, 0);
        bestPathButton.handle_message(WIN_HIDE, blocked, 0);
        jumpToSystemButton.handle_message(WIN_HIDE, !jumpable, 0);
        selectObjectButton.handle_message(WIN_HIDE, !selectable, 0);
        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_SUBMENU);
    }

    private void show_information(NavMapObject? @object)
    {
        refresh_visit(@object);
        byte visit = 0;
        Player_GetVisitedState(@object!.id, ref visit);
        visit |= @object.visit;
        show_info((uint)@object.ids, (uint)@object.infocard, visit, get_object_base(@object.id));
    }

    private void show_zone_information(in Vector point)
    {
        Universe.IZone? zone = NavMap_FindZone(shownSystem, point / scale, false, true, allVisited);
        if (zone != null)
        {
            show_info(zone.get_name(), zone.get_ids_info(), GetZoneVisit(zone), 0);
        }
    }

    private void show_info(uint title, uint infocardIds, byte visit, uint @base)
    {
        if (title == 0 && infocardIds == 0)
        {
            return;
        }

        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_HEADING_STYLE)));
        string text = "";
        if (title != 0)
        {
            LoadResourceString(title, ref text, neuroNetBufferSize);
            text = text.ToUpperInvariant();
            text = Text.Fit(text + "\n\n", neuroNetBufferSize - 1);
            RichText_Read(text, (uint)text.Length, list, false);
        }
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        text = "";
        if (infocardIds != 0)
        {
            RichText_ReadInfocard(infocardIds, list);
            InfocardMapEntry? entry = null;
            if (InfocardMap_Find((int)infocardIds, ref entry))
            {
                if (@base != 0)
                {
                    bool goods = (visit & VISITED_COMMODITIES) != 0 && entry!.flag2 != 0;
                    bool equipment = (visit & VISITED_EQUIPMENT) != 0 && entry!.flag1 != 0;
                    bool ships = (visit & VISITED_SHIPS) != 0 && entry!.flag3 != 0;
                    NN_Help_AppendBaseTrade(list, @base, goods, equipment, ships);
                }
                if ((visit & VISITED_INFO) != 0 && entry!.infocard != 0)
                {
                    RichText_Read(RICHTEXT_PARAGRAPH, (uint)RICHTEXT_PARAGRAPH.Length, list, false);
                    RichText_ReadInfocard(entry.infocard, list);
                }
            }
        }
        infocard!.show();
        closeInfocardButton!.show();
        closeInfocardText!.show();
        SetRichText(infocard, list);
        previousMode = mapMode;
        set_mode(MODE_INFOCARD);
        SetHidden([houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3]], true);
        close_popup();
        list.Delete();
    }

    private uint get_object_base(uint id)
    {
        Universe.ISystem.Object @object = new();
        uint count = shownSystem!.get_object_count();
        for (uint i = 0; i < count; i++)
        {
            if (shownSystem.get_object((int)i, @object) && CreateID(@object.nickname) == id)
            {
                return @object.baseID;
            }
        }
        return 0;
    }

    private NavMapObject? find_object(in Vector point, bool solarsOnly)
    {
        foreach (NavMapObject? @object in objects)
        {
            if (solarsOnly && (@object!.kind == NAVOBJ_WAYPOINT || @object.kind == NAVOBJ_OBJECTIVE))
            {
                continue;
            }
            if (!@object!.shown)
            {
                continue;
            }
            float dx = point.X - @object.position.X;
            float dz = point.Z - @object.position.Z;
            float distance = dx * dx + dz * dz;
            float reach = @object.radius;
            if ((@object.type & OBJ_SUN) != 0)
            {
                reach *= 1.5f;
            }
            if (@object.kind != NAVOBJ_PLAYER && @object.kind != NAVOBJ_WAYPOINT && @object.kind != NAVOBJ_OBJECTIVE)
            {
                reach *= scale;
            }
            else
            {
                reach = ZoomedReach(reach, zoom);
            }
            reach *= 1.05f;
            if (distance <= reach * reach)
            {
                return @object;
            }
        }
        return null;
    }

    private int find_group_member(in Vector point)
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return -1;
        }
        float reach = ZoomedReach(markerRadius, zoom) * 1.05f;
        float reachSquared = reach * reach;
        foreach (GroupPosition member in groupPositions)
        {
            if (member.system == shownSystem!.get_id() &&
                (point - member.position * scale).MagnitudeSquared() <= reachSquared)
            {
                return member.reputation;
            }
        }
        return -1;
    }

    private void place_objects()
    {
        MapFrame frame = get_frame();
        foreach (NavMapObject? @object in objects)
        {
            if ((@object!.kind == NAVOBJ_SOLAR || @object.kind == NAVOBJ_OTHER) && (shownTypes & @object.type) == 0)
            {
                continue;
            }

            if (@object.kind == NAVOBJ_PLAYER)
            {
                bool held = markerHeld;
                markerHeld = false;
                if (@object.position.X > MAP_REACH)
                {
                    @object.position.X = MAP_REACH;
                    markerHeld = true;
                    @object.angle = 0.0f;
                }
                if (@object.position.X < -MAP_REACH)
                {
                    @object.position.X = -MAP_REACH;
                    markerHeld = true;
                    @object.angle = 180.0f;
                }
                if (@object.position.Z > MAP_REACH)
                {
                    @object.position.Z = MAP_REACH;
                    markerHeld = true;
                    @object.angle = 270.0f;
                }
                if (@object.position.Z < -MAP_REACH)
                {
                    @object.position.Z = -MAP_REACH;
                    markerHeld = true;
                    @object.angle = 90.0f;
                }
                if (held != markerHeld)
                {
                    @object.model.release();
                    LoadSpaceObject(@object, markerHeld ? "NAV_offscreenarrow" : "NNM_SM_INFO_POSITION");
                }
            }
            else
            {
                if (@object.position.X > reachX)
                {
                    @object.position.X = reachX;
                }
                if (@object.position.X < -reachX)
                {
                    @object.position.X = -reachX;
                }
                if (@object.position.Z > reachZ)
                {
                    @object.position.Z = reachZ;
                }
                if (@object.position.Z < -reachZ)
                {
                    @object.position.Z = -reachZ;
                }
            }

            Vector place = to_map(frame, @object.position);
            place.Z = OVERLAY_DEPTH;
            float size = @object.radius;
            if (@object.kind != NAVOBJ_PLAYER && @object.kind != NAVOBJ_WAYPOINT && @object.kind != NAVOBJ_OBJECTIVE)
            {
                size *= scale;
            }
            else
            {
                size = MarkerReach(size, moving && !fading, zoom, reachX, moveReach, moveDelta.Z, moveFade);
            }
            size = size / (reachZ + reachZ) * frame.size.X;
            if ((@object.type & OBJ_SUN) != 0)
            {
                size *= 1.2f;
            }
            size *= 60.0f;
            Transform transform = DALib.Engine.GetTransform(@object.model.instance);
            transform.Orientation.SetZRotation(@object.angle * (MathConstants.Pi / 180.0f));
            transform.Orientation.Scale(size);
            DALib.Engine.SetTransform(@object.model.instance, transform);
            DALib.Engine.SetPosition(@object.model.instance, place);
            DALib.Engine.UpdateInstance(@object.model.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);

            refresh_visit(@object);
        }
    }

    private void place_zoomed_map(int which, float alpha)
    {
        Object3D map = which == VIEW_ZOOMED ? zoomedMap2 : zoomedMap;
        Vector position = which == VIEW_ZOOMED ? zoomedMap2Position : zoomedMapPosition;
        float size = which == VIEW_ZOOMED ? zoom * (1.0f / ZOOMED_SCALE) : zoom * 1.5f;
        Transform transform = DALib.Engine.GetTransform(map.instance);
        transform.Orientation.M00 = size;
        transform.Orientation.M11 = size;
        position += new Vector(pan.X * zoom, pan.Y * zoom, 0.0f);
        transform.Translation = position;
        DALib.Engine.SetTransform(map.instance, transform);
        map.set_color(new RGBA(0xFF, 0xFF, 0xFF, (byte)FloatToInt(alpha * 255.0f)));
    }

    private bool update_route_marks()
    {
        bool changed = false;
        int count = Player_GetWaypointCount();
        for (int i = 0; i < count; i++)
        {
            if (waypointMarks[i] == null)
            {
                NavMapObject? mark1 = add_object(NAVOBJ_WAYPOINT, 0, new Vector(0.0f, 0.0f, 0.0f), markRadius + markRadius,
                    "NAV_waypointdiamond", (int)IDS_WAYPOINT_MARK, 0, 0.0f, 0, 0);
                if (mark1 == null)
                {
                    continue;
                }
                mark1.colorKind = i + 1;
                mark1.waypoint = i + 1;
                mark1.shown = true;
                mark1.model.set_color(waypointColor);
                waypointMarks[i] = mark1;
            }
            NavMapObject? mark = waypointMarks[i];
            PlayerWaypoint? waypoint = Player_GetWaypoint(i);
            if (waypoint == null || waypoint.system != shownSystem!.get_id())
            {
                mark!.shown = false;
                continue;
            }
            int number1 = waypoint.number;
            if (i > 0 && i < count - 1)
            {
                number1 = 0;
            }
            mark!.shown = true;
            mark.waypoint = waypoint.number;
            Vector position = waypoint.pos * scale;
            if (mark.position.X != position.X || mark.position.Y != position.Y || mark.position.Z != position.Z ||
                mark.colorKind != number1)
            {
                mark.position = position;
                mark.colorKind = number1;
                changed = true;
            }
        }
        for (int i = count; i < PLAYER_MAX_WAYPOINTS; i++)
        {
            if (waypointMarks[i] != null)
            {
                waypointMarks[i]!.shown = false;
            }
        }

        bool zonesChanged = false;
        count = global::System.Math.Min(Player_GetObjectiveCount(), PLAYER_MAX_WAYPOINTS);
        int number = 1;
        for (int i = 0; i < count; i++)
        {
            if (objectiveMarks[i] == null)
            {
                NavMapObject? mark1 = add_object(NAVOBJ_OBJECTIVE, 0, new Vector(0.0f, 0.0f, 0.0f), markRadius + markRadius,
                    "NAV_waypointdiamond", (int)IDS_WAYPOINT_MARK, 0, 0.0f, 0, 0);
                if (mark1 == null)
                {
                    continue;
                }
                mark1.shown = false;
                mark1.model.set_color(waypointColor);
                objectiveMarks[i] = mark1;
                zonesChanged = true;
            }
            NavMapObject? mark = objectiveMarks[i];
            MissionObjective? objective = Player_GetObjective(i);
            uint state = objective!.state & OBJECTIVE_STATE;
            if (state == OBJECTIVE_STEP)
            {
                mark!.colorKind = number++;
            }
            else if (state == OBJECTIVE_HIDDEN)
            {
                mark!.colorKind = 0;
            }
            else
            {
                mark!.colorKind = -1;
            }

            Vector position = default;
            uint system = 0;
            bool found = objective.get_location(ref position, ref system);
            if (!found)
            {
                found = get_objective_location(i, ref position, ref system);
            }
            if (!found || system != shownSystem!.get_id())
            {
                mark.shown = false;
                continue;
            }
            mark.shown = true;
            Vector place = position * scale;
            if (mark.position.X != place.X || mark.position.Y != place.Y || mark.position.Z != place.Z)
            {
                mark.position = place;
                changed = true;
                zonesChanged = true;
            }
        }
        for (int i = count; i < PLAYER_MAX_WAYPOINTS; i++)
        {
            if (objectiveMarks[i] != null)
            {
                objectiveMarks[i]!.shown = false;
            }
        }
        if (zonesChanged)
        {
            collect_objective_zones();
        }

        if (Player_GetWaypointCount() == 0 || !Player_HasMissionText())
        {
            if (Player_GetWaypointCount() != 0 && showObjectives)
            {
                showObjectives = false;
                list_rows();
            }
            else if (Player_HasMissionText() && !showObjectives)
            {
                showObjectives = true;
                list_rows();
            }
        }
        if (navMapObjectivesChanged)
        {
            list_rows();
            show_mission();
        }
        if (waypointsListed != Player_GetWaypointCount())
        {
            waypointsListed = Player_GetWaypointCount();
            update_route_buttons();
            list_rows();
            update_jumps();
        }
        return changed;
    }

    private void update_pulse()
    {
        float dt = (float)Timing_GetDelta();
        pulseTime -= dt;
        if (pulseTime <= 0.0f)
        {
            pulseTime += (uint)(CRuntime.rand() * 2000 / 0x8000 + 100) * 0.001f;
            unlit = CRuntime.rand() * objects.size() * 3 / 0x8000;
        }
        int i = 0;
        foreach (NavMapObject? @object in objects)
        {
            if (@object!.shown && @object.kind == NAVOBJ_SOLAR)
            {
                @object.pulse += dt * @object.pulseSpeed;
                while (@object.pulse > 1.0f)
                {
                    @object.pulse -= 1.0f;
                }
                float t = @object.pulse < 0.5f ? @object.pulse : 1.0f - @object.pulse;
                t += t;
                @object.radius = 1000.0f * t + @object.baseRadius;
                int level = FloatToInt(t * 64.0f);
                int alpha = level * 4;
                if (alpha > 255)
                {
                    alpha = 255;
                }
                int value = FloatToInt(level + 191.0f);
                if (unlit != i)
                {
                    alpha = 255;
                }
                @object.set_pulse_color(value, alpha);
            }
            i++;
        }
    }

    private void update_jumps()
    {
        if (view != VIEW_UNIVERSE)
        {
            return;
        }
        jumps.clear();
        foreach (NavMapObject? @object in objects)
        {
            if (!@object!.shown || (@object.type & OBJ_SUN) == 0)
            {
                continue;
            }
            Universe.ISystem? system = @object.system;
            int count = system!.get_connection_count();
            for (int i = 0; i < count; i++)
            {
                Universe.ISystem.Connection connection = new();
                system.get_connection(i, connection);
                byte state = 0;
                Player_GetVisitedState(connection.gate, ref state);
                state |= connection.visit;
                if ((state & VISITED_SEEN) == 0)
                {
                    continue;
                }
                foreach (NavMapObject? to in objects)
                {
                    if (to!.shown && (to.type & OBJ_SUN) != 0 && to.system!.get_id() == connection.@object)
                    {
                        add_jump(@object, to);
                    }
                }
            }
        }
    }

    private bool on_objective_route(NavMapObject? @object)
    {
        if (IsPlayerSystem(@object))
        {
            return true;
        }
        int count = Player_GetObjectiveCount();
        for (int i = 0; i < count; i++)
        {
            if (get_objective_system(i) == @object!.system)
            {
                return true;
            }
        }
        return false;
    }

    private void add_jump(NavMapObject? from, NavMapObject? to)
    {
        foreach (NavMapJump? jump1 in jumps)
        {
            if (jump1!.from == from && jump1.to == to)
            {
                return;
            }
            if (jump1.from == to && jump1.to == from)
            {
                jump1.both = true;
                return;
            }
        }
        NavMapJump jump = new();
        jump.from = from;
        jump.to = to;
        jump.both = false;
        jump.route = 0;
        if (on_objective_route(from) && on_objective_route(to))
        {
            jump.route = 2;
        }
        else if (OnWaypointRoute(from) && OnWaypointRoute(to))
        {
            jump.route = 1;
        }
        jumps.push_back(jump);
    }

    private Universe.ISystem? get_objective_system(int objective)
    {
        for (FmtStr.Val? val = Player_GetObjective(objective)!.text.vals; val != null; val = val.next)
        {
            switch (val.type)
            {
                case 'B':
                {
                    uint @base = ValueID(val);
                    for (Universe.ISystem? system = Universe.GetFirstSystem(); system != null;
                        system = Universe.GetNextSystem())
                    {
                        Vector position = default;
                        if (FindDockingObject(system, @base, ref position))
                        {
                            return system;
                        }
                    }
                    break;
                }
                case 'N':
                    return Universe.get_system(((FmtStr.NavMarker)val.value!).system);
                case 'S':
                    return Universe.get_system(ValueID(val));
            }
        }
        return null;
    }

    private bool get_objective_location(int objective, ref Vector position, ref uint system)
    {
        int key = Player_GetObjectiveHash(objective);
        if (key == objectiveKey)
        {
            position = objectivePosition;
            system = objectiveSystem;
            return true;
        }

        bool named = false;
        for (FmtStr.Val? val = Player_GetObjective(objective)!.text.vals; val != null; val = val.next)
        {
            switch (val.type)
            {
                case 'B':
                {
                    uint @base = ValueID(val);
                    Universe.ISystem? candidate = named ? Universe.get_system(system) : null;
                    if (candidate == null || !FindDockingObject(candidate, @base, ref position))
                    {
                        for (candidate = Universe.GetFirstSystem(); candidate != null; candidate = Universe.GetNextSystem())
                        {
                            if (FindDockingObject(candidate, @base, ref position))
                            {
                                break;
                            }
                        }
                    }
                    if (candidate == null)
                    {
                        break;
                    }
                    system = candidate.get_id();
                    objectivePosition = position;
                    objectiveSystem = system;
                    objectiveKey = key;
                    return true;
                }
                case 'N':
                {
                    FmtStr.NavMarker marker = (FmtStr.NavMarker)val.value!;
                    system = marker.system;
                    position = marker.pos;
                    objectivePosition = marker.pos;
                    objectiveSystem = system;
                    objectiveKey = key;
                    return true;
                }
                case 'S':
                    named = true;
                    system = ValueID(val);
                    break;
            }
        }
        return false;
    }

    private void collect_objective_zones()
    {
        plainTime = RECOUNT_TIME;
        objectiveZones.clear();
        int count = Player_GetObjectiveCount();
        for (int i = 0; i < count; i++)
        {
            for (FmtStr.Val? val = Player_GetObjective(i)!.text.vals; val != null; val = val.next)
            {
                if (val.type == 'Z')
                {
                    objectiveZones.push_back(ValueID(val));
                }
            }
        }
        if (view != VIEW_UNIVERSE && !moving)
        {
            bool none = objectiveZones.empty();
            missionButton!.handle_message(WIN_HIDE, none, 0);
            if (none && mapMode == MODE_MISSIONS)
            {
                set_mode(MODE_PHYSICAL);
            }
        }
    }

    private void collect_zones()
    {
        batchShown = 0;
        batchTime = RECOUNT_TIME;
        zones.clear();
        int texturedStart = 0;
        int texturedEnd = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            if (pass == 1)
            {
                texturedStart = zones.size();
            }
            if (pass == 2)
            {
                texturedEnd = zones.size();
            }
            foreach (Universe.ISystem.Zone entry in shownSystem!.get_zones()!)
            {
                Universe.IZone? zone = entry.zone;
                uint properties = zone!.get_properties();
                if (pass == 0)
                {
                    if ((properties & ZONE_NEBULA) != 0 && (properties & ZONE_PLAIN) == 0)
                    {
                        zones.push_back(zone);
                    }
                }
                else if (pass == 1)
                {
                    if ((properties & (ZONE_NEBULA | ZONE_PLAIN)) == 0 && (properties & ZONE_TEXTURED) != 0)
                    {
                        zones.push_back(zone);
                    }
                }
                else if ((properties & ZONE_PLAIN) != 0)
                {
                    zones.push_back(zone);
                }
            }
        }
        Std.stable_sort(zones.begin() + texturedStart, zones.begin() + texturedEnd,
            (Universe.IZone? a, Universe.IZone? b) =>
            {
                return (a!.get_properties() & ZONE_TEXTURED) < (b!.get_properties() & ZONE_TEXTURED);
            });
    }

    private bool has_visited_system()
    {
        Universe.ISystem.Object @object = new();
        uint count = shownSystem!.get_object_count();
        for (uint i = 0; i < count; i++)
        {
            if (!shownSystem.get_object((int)i, @object))
            {
                continue;
            }
            Archetype.Solar? solar = Archetype.GetSolar(@object.archID);
            if (solar != null && (solar.type & (OBJ_TRADELANE_RING | OBJ_SUN)) != 0)
            {
                continue;
            }
            byte state = 0;
            Player_GetVisitedState(CreateID(@object.nickname), ref state);
            state |= @object.visit;
            if ((state & VISITED_SEEN) != 0)
            {
                return true;
            }
        }
        foreach (Universe.IZone? zone in zones)
        {
            if ((GetZoneVisit(zone) & VISITED_SEEN) != 0)
            {
                return true;
            }
        }
        return false;
    }

    private void show_mission()
    {
        string text = "";
        var it = missionObjectives.begin();
        if (it == missionObjectives.end())
        {
            SetHidden([abortButton, abortText], true);
            text = Text.Fit(" ", neuroNetBufferSize - 1);
            missionTitle!.handle_message(TEXT_SET_TEXT, text, 0);
            missionText!.visible = false;
            SetRichText(missionText, text);
            return;
        }
        it.Value.second.title.sprintf(ref text, neuroNetBufferSize);
        missionTitle!.handle_message(TEXT_SET_TEXT, text, 0);
        it.Value.second.text.sprintf(ref text, neuroNetBufferSize);
        missionText!.visible = true;
        SetRichText(missionText, text);
        bool hide = true;
        MissionObjectives? mission = Player_GetObjectives();
        if (mission != null && mission.unknown40 != 7 && mission.unknown40 != 8)
        {
            hide = false;
        }
        SetHidden([abortButton, abortText], hide);
    }

    private void show_abort_question()
    {
        SetHidden([abortButton, abortText], true);
        var it = missionObjectives.begin();
        if (it == missionObjectives.end())
        {
            return;
        }
        string text = "";
        it.Value.second.title.sprintf(ref text, neuroNetBufferSize);
        text = Text.Fit(text + "\n\n", neuroNetBufferSize - 1);
        string buffer = "";
        LoadResourceString(global::Liberty.Game.Common.Globals.SinglePlayer() ? IDS_ABORT_SINGLE : IDS_ABORT_MULTI, ref buffer,
            neuroNetBufferSize);
        text = Text.Fit(text + buffer, neuroNetBufferSize - 1);
        missionText!.visible = true;
        SetRichText(missionText, text);
        SetHidden([abortYesButton, abortYesText, abortNoButton, abortNoText], false);
    }

    private void abort_mission()
    {
        SetHidden([abortYesButton, abortYesText, abortNoButton, abortNoText], true);
        string text = "";
        SetRichText(missionText, text);
        missionText!.visible = false;
        foreach (TextControl? row in rowTexts)
        {
            row!.handle_message(TEXT_SET_TEXT, text, 0);
        }
        rowScroll!.handle_message(WIN_DISABLE, 1, 0);

        MissionObjectives? mission = Player_GetObjectives();
        if (mission == null || mission.unknown40 == 7 || mission.unknown40 == 8)
        {
            return;
        }
        Globals.g_pServer!.AbortMission(clientID, mission.unknown40);
        StoryStar_ClearObjectives();
        if (briefing)
        {
            MissionBriefing_SetDone();
            handle_command(WIN_COMMAND_HIDE, 0, 0);
        }
        else
        {
            NeuroNet_CloseWindow();
        }
    }

    private void list_rows()
    {
        navMapObjectivesChanged = false;
        string text = "";
        string buffer = "";
        int row = 0;
        int listed = 0;
        if (!showObjectives)
        {
            listed = Player_GetWaypointCount();
            rowScroll!.handle_message(SCROLL_SET_RANGE, 0, listed - 1);
            rowScroll.handle_message(WIN_DISABLE, listed <= 3, 0);
            if (rowFirst >= listed)
            {
                rowFirst = 0;
            }
            for (int i = rowFirst; i < listed && row < 3; i++)
            {
                text = "";
                PlayerWaypoint? waypoint = Player_GetWaypoint(i);
                if (waypoint != null)
                {
                    LoadResourceString(IDS_WAYPOINT_NUMBER, ref buffer, neuroNetBufferSize);
                    text = Text.Fit(CFormat.Swprintf(buffer, waypoint.number), neuroNetBufferSize - 1);
                    string square = "";
                    NavMap_GetGridSquare(waypoint.pos, ref square, 256);
                    Universe.ISystem? system = Universe.get_system(waypoint.system);
                    if (system != null)
                    {
                        LoadResourceString(IDS_WAYPOINT_SYSTEM, ref buffer, neuroNetBufferSize);
                        text = Text.Fit(text + "\n", neuroNetBufferSize - 1);
                        string name = "";
                        LoadResourceString(system.get_name(), ref name, 256);
                        int length = text.Length;
                        text = text + Text.Fit(CFormat.Swprintf(buffer, name), neuroNetBufferSize - length - 1);
                    }
                    text = Text.Fit(text + "\n", neuroNetBufferSize - 1);
                    text = Text.Fit(text + square, neuroNetBufferSize - 1);
                }
                rowTexts[row]!.handle_message(TEXT_SET_TEXT, text, 0);
                SetTextColor(rowTexts[row], colorLightBlue, true);
                rowTexts[row]!.handle_message(WIN_HIDE, 0, 0);
                rowFrames[row]!.handle_message(WIN_HIDE, 0, 0);
                row++;
            }
            if (row >= 3)
            {
                return;
            }
        }
        else
        {
            int count = Player_GetObjectiveCount();
            int number = 1;
            for (int i = 0; i < count * 5; i++)
            {
                MissionObjective? objective = Player_GetObjective(i);
                if (objective == null)
                {
                    continue;
                }
                uint state = objective.state & OBJECTIVE_STATE;
                if (state != OBJECTIVE_HIDDEN)
                {
                    listed++;
                }
                if (i < rowFirst)
                {
                    if (state == OBJECTIVE_STEP)
                    {
                        number++;
                    }
                    continue;
                }
                if (state == OBJECTIVE_HIDDEN || row >= 3)
                {
                    continue;
                }
                if (state == OBJECTIVE_STEP)
                {
                    LoadResourceString(IDS_OBJECTIVE_STEP, ref buffer, neuroNetBufferSize);
                    text = Text.Fit(CFormat.Swprintf(buffer, number++), neuroNetBufferSize - 1);
                }
                else
                {
                    LoadResourceString(IDS_OBJECTIVE, ref text, neuroNetBufferSize);
                }
                objective.text.sprintf(ref buffer, neuroNetBufferSize);
                text = Text.Fit(text + buffer, neuroNetBufferSize - 1);
                rowTexts[row]!.handle_message(TEXT_SET_TEXT, text, 0);
                rowTexts[row]!.handle_message(WIN_HIDE, 0, 0);
                rowFrames[row]!.handle_message(WIN_HIDE, 0, 0);
                row++;
            }
        }
        for (; row < 3; row++)
        {
            rowTexts[row]!.handle_message(WIN_HIDE, 1, 0);
            rowFrames[row]!.handle_message(WIN_HIDE, 1, 0);
        }
        if (showObjectives)
        {
            rowScroll!.handle_message(SCROLL_SET_RANGE, 0, listed - 1);
            rowScroll.handle_message(WIN_DISABLE, listed <= 3, 0);
            if (rowFirst >= listed)
            {
                rowFirst = 0;
            }
        }
    }

    private void place_grid_labels()
    {
        float fromScale = 1.0f;
        float toScale = 1.0f;
        float t = 0.0f;
        float fromX = 0.0f;
        float toX = 0.0f;
        float fromY = 0.0f;
        float toY = 0.0f;
        if (moving)
        {
            t = moveFade;
            if (view == VIEW_ZOOMED)
            {
                fromX = 0.027f - moveDelta.X;
                fromY = -0.0115f - moveDelta.Y;
                fromScale = ZOOMED_SCALE;
            }
            else
            {
                toX = moveDelta.X + 0.027f;
                toY = moveDelta.Y - 0.0115f;
                fromX = 0.027f;
                fromY = -0.0115f;
                toScale = ZOOMED_SCALE;
            }
        }
        else if (view == VIEW_ZOOMED)
        {
            fromX = pan.X + 0.027f;
            fromY = pan.Y - 0.0115f;
            fromScale = ZOOMED_SCALE;
            toScale = ZOOMED_SCALE;
        }

        for (int i = 0; i < 8; i++)
        {
            float step = i * 0.07f;
            float from = (fromX + step - 0.279f) * fromScale;
            float x = ((step + toX - 0.279f) * toScale - from) * t + from;
            if (x > 0.23f || x < -0.31f)
            {
                gridColumns[i]!.handle_message(WIN_HIDE, 1, 0);
            }
            else
            {
                gridColumns[i]!.handle_message(WIN_HIDE, 0, 0);
                Vector offset = new(x, -0.294f, 0.0f);
                gridColumns[i]!.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
            }
        }
        for (int i = 0; i < 8; i++)
        {
            float step = 0.252f - i * 0.07f;
            float from = (fromY + step) * fromScale;
            float y = ((step + toY) * toScale - from) * t + from;
            if (y > 0.274f || y < -0.257f)
            {
                gridRows[i]!.handle_message(WIN_HIDE, 1, 0);
            }
            else
            {
                gridRows[i]!.handle_message(WIN_HIDE, 0, 0);
                Vector offset = new(-0.309f, y, 0.0f);
                gridRows[i]!.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
            }
        }
    }

    private void update_panels()
    {
        if (((ButtonMover)this).IsActive())
        {
            return;
        }
        bool shown = false;
        WinControl?[] buttons = new WinControl?[]
        {
            clearWaypointsButton, clearWaypointsText, abortButton, abortText, abortYesButton, abortYesText, abortNoButton,
            abortNoText
        };
        foreach (WinControl? button in buttons)
        {
            if (button!.visible)
            {
                shown = true;
                break;
            }
        }
        for (int i = 0; i < 3 && !shown; i++)
        {
            if ((rowFrames[i] != null && rowFrames[i]!.visible) || (rowTexts[i] != null && rowTexts[i]!.visible))
            {
                shown = true;
            }
        }
        if (!shown && missionText!.visible)
        {
            shown = true;
        }
        if (shown != panelsShown)
        {
            slide_panels(shown);
        }
    }

    public partial class slide_panels_Slide
    {
        public WinControl? window;
        public Vector @out;
        public Vector @in;
    }

    private void slide_panels(bool shown)
    {
        if (shown == panelsShown)
        {
            return;
        }
        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_EXPAND);
        ((ButtonMover)this).Begin(0.4f);
        panelsShown = shown;

        slide_panels_Slide[] slides = new slide_panels_Slide[]
        {
            new() { window = leftWindow, @out = new Vector(1.045f, -0.23f, -0.22f), @in = new Vector(0.657f, -0.23f, -0.22f) },
            new() { window = rightWindow, @out = new Vector(0.19f, -0.23f, -0.22f), @in = new Vector(0.585f, -0.23f, -0.22f) },
            new()
            {
                window = clearWaypointsButton, @out = new Vector(PANEL_RIGHT - 0.516f, -0.237f, 0.0f),
                @in = new Vector(-0.516f, -0.237f, 0.0f)
            },
            new()
            {
                window = clearWaypointsText, @out = new Vector(PANEL_RIGHT - 0.659f, -0.209f, 0.0f),
                @in = new Vector(-0.659f, -0.209f, 0.0f)
            },
            new()
            {
                window = missionText, @out = new Vector(PANEL_LEFT + 0.93f, -0.06f, 0.0f),
                @in = new Vector(0.93f - 0.033f, -0.06f, 0.0f)
            },
            new()
            {
                window = missionTitle, @out = new Vector(PANEL_LEFT + 0.36f, 0.256f, 0.0f),
                @in = new Vector(0.36f - 0.033f, 0.256f, 0.0f)
            },
            new()
            {
                window = abortButton, @out = new Vector(PANEL_LEFT + 0.53f, -0.23f, 0.0f),
                @in = new Vector(0.53f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                window = abortText, @out = new Vector(PANEL_LEFT + 0.397f, -0.206f, 0.0f),
                @in = new Vector(0.397f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                window = abortYesButton, @out = new Vector(PANEL_LEFT + 0.447f, -0.23f, 0.0f),
                @in = new Vector(0.447f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                window = abortYesText, @out = new Vector(PANEL_LEFT + 0.381f, -0.206f, 0.0f),
                @in = new Vector(0.381f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                window = abortNoButton, @out = new Vector(PANEL_LEFT + 0.617f, -0.23f, 0.0f),
                @in = new Vector(0.617f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                window = abortNoText, @out = new Vector(PANEL_LEFT + 0.55f, -0.206f, 0.0f),
                @in = new Vector(0.55f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                window = rowFrames[0], @out = new Vector(PANEL_RIGHT - 0.547f, 0.181f, 0.0f),
                @in = new Vector(0.03f - 0.547f, 0.181f, 0.0f)
            },
            new()
            {
                window = rowFrames[1], @out = new Vector(PANEL_RIGHT - 0.547f, 0.046f, 0.0f),
                @in = new Vector(0.03f - 0.547f, 0.046f, 0.0f)
            },
            new()
            {
                window = rowFrames[2], @out = new Vector(PANEL_RIGHT - 0.547f, -0.089f, 0.0f),
                @in = new Vector(0.03f - 0.547f, -0.089f, 0.0f)
            },
            new()
            {
                window = rowScroll, @out = new Vector(PANEL_RIGHT + 0.3261f, -0.058f, 0.0f),
                @in = new Vector(0.3261f, -0.058f, 0.0f)
            },
            new()
            {
                window = rowTexts[0], @out = new Vector(PANEL_RIGHT - 0.686f, ROW_TEXT_Y[0], 0.0f),
                @in = new Vector(0.03f - 0.686f, ROW_TEXT_Y[0], 0.0f)
            },
            new()
            {
                window = rowTexts[1], @out = new Vector(PANEL_RIGHT - 0.686f, ROW_TEXT_Y[1], 0.0f),
                @in = new Vector(0.03f - 0.686f, ROW_TEXT_Y[1], 0.0f)
            },
            new()
            {
                window = rowTexts[2], @out = new Vector(PANEL_RIGHT - 0.686f, ROW_TEXT_Y[2], 0.0f),
                @in = new Vector(0.03f - 0.686f, ROW_TEXT_Y[2], 0.0f)
            }
        };
        foreach (slide_panels_Slide slide in slides)
        {
            if (shown)
            {
                ((ButtonMover)this).Add(slide.window, slide.@out, slide.@in);
            }
            else
            {
                ((ButtonMover)this).Add(slide.window, slide.@in, slide.@out);
            }
        }
    }

    private void build_list()
    {
        if (listBuilt)
        {
            return;
        }
        listBuilt = true;
        entries.clear();
        names.clear();
        systems.clear();
        string text = "";
        int index = 0;
        int systemIndex = -1;
        for (Universe.ISystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            byte state = 0;
            Player_GetVisitedState(system.get_id(), ref state);
            state |= system.get_visit();
            if ((state & VISITED_SEEN) == 0)
            {
                continue;
            }
            LoadResourceString(system.get_name(), ref text, neuroNetBufferSize);
            systems.push_back(new WString(text));
            systemIndex++;

            Universe.ISystem.Object @object = new();
            uint count = system.get_object_count();
            for (uint i = 0; i < count; i++)
            {
                if (!system.get_object((int)i, @object) || @object.baseID == 0)
                {
                    continue;
                }
                byte visit = 0;
                Player_GetVisitedState(CreateID(@object.nickname), ref visit);
                visit |= @object.visit;
                if ((visit & VISITED_SEEN) == 0)
                {
                    continue;
                }
                if (!NavMap_IsListedName(@object.idsName))
                {
                    continue;
                }
                entries.push_back(new NavMapEntry { systemID = system.get_id(), position = @object.position, name = index++, system = systemIndex });
                LoadResourceString(@object.idsName, ref text, neuroNetBufferSize);
                names.push_back(new WString(text));
            }
        }
        sort_list(true);
    }

    private void sort_list(bool sortByName)
    {
        byName = sortByName;
        Std.stable_sort(entries.begin(), entries.end(),
            (NavMapEntry a, NavMapEntry b) =>
            {
                int order = 0;
                if (!byName)
                {
                    order = CRuntime.StrICmp(systems[a.system].str, systems[b.system].str);
                }
                if (order == 0)
                {
                    order = CRuntime.StrICmp(names[a.name].str, names[b.name].str);
                }
                return order < 0;
            });
    }

    private void list_entries()
    {
        int count = entries.size();
        for (int i = 0; i < 15; i++)
        {
            int index = listFirst + i;
            if (index >= count)
            {
                listNames[i]!.hide();
                listSystems[i]!.hide();
                continue;
            }
            listNames[i]!.show();
            listSystems[i]!.show();
            NavMapEntry entry = entries[index];
            listNames[i]!.handle_message(TEXT_SET_TEXT, names[entry.name].str, 0);
            listSystems[i]!.handle_message(TEXT_SET_TEXT, systems[entry.system].str, 0);
        }
        int extra = count - 15;
        if (extra <= 0)
        {
            listScroll!.handle_message(WIN_DISABLE, 1, 0);
            listScroll.visible = false;
        }
        else
        {
            listScroll!.handle_message(WIN_DISABLE, 0, 0);
            listScroll.visible = true;
            listScroll.handle_message(SCROLL_SET_RANGE, 0, extra);
        }
    }

    private MapFrame get_frame()
    {
        MapFrame frame = new();
        Vector half = mapSize * 0.5f;
        frame.corner = -half - half * (zoom - 1.0f) + pan * zoom;
        frame.size = mapSize * zoom;
        return frame;
    }

    private Vector to_map(MapFrame frame, in Vector point)
    {
        float u = (point.X + reachX) / (reachX + reachX);
        float v = 1.0f - (point.Z + reachZ) / (reachZ + reachZ);
        return frame.corner + new Vector(frame.size.X * u, frame.size.Y * v, frame.size.Z);
    }

    private void draw_jumps()
    {
        SetOverlayTransform(mapOrientation, 0.0f);
        SetOverlayStates();
        glBegin(GL_TRIANGLES);
        RGBA edge = waypointColor;
        edge.a = 0;
        foreach (NavMapJump? jump in jumps)
        {
            Vector from = jump!.from!.model.get_position();
            Vector to = jump.to!.model.get_position();
            if (jump.route == 0)
            {
                DrawBand(from, to, new RGBA(0x00, 0x40, 0x80, 0xFF), new RGBA(0x00, 0x10, 0x20, 0x00), 0.005f, false);
            }
            else
            {
                DrawBand(from, to, waypointColor, edge, 0.005f, false);
            }
        }
        glEnd();
    }

    public partial class draw_routes_Route
    {
        internal NavMapObject?[]? marks;
        public int count;
        public bool playerSystem;
        public float width;
    }

    private void draw_routes()
    {
        if (!drawn || view == VIEW_UNIVERSE)
        {
            return;
        }
        SetOverlayTransform(mapOrientation, 0.0f);
        SetOverlayStates();
        glBindTexture(waypathShape!.get_rp_handle(0));
        glColor3ub(0xFF, 0xFF, 0xFF);
        glBegin(GL_TRIANGLES);
        RGBA edge = waypointColor;
        edge.a = 0;
        draw_routes_Route[] routes = new draw_routes_Route[]
        {
            new() { marks = waypointMarks, count = Player_GetWaypointCount(), playerSystem = true, width = 0.0035f },
            new()
            {
                marks = objectiveMarks, count = global::System.Math.Min(Player_GetObjectiveCount(), PLAYER_MAX_WAYPOINTS),
                playerSystem = false, width = 0.005f
            }
        };
        foreach (draw_routes_Route route in routes)
        {
            for (int i = -1; i < route.count - 1; i++)
            {
                Vector from;
                Vector to;
                if (i == -1)
                {
                    NavMapObject? first = route.marks![0];
                    if (first == null || !first.shown || playerMarker == null)
                    {
                        continue;
                    }
                    if (route.playerSystem && Player_GetSystem() != shownSystem!.get_id())
                    {
                        continue;
                    }
                    from = playerMarker.model.get_position();
                    to = first.model.get_position();
                }
                else
                {
                    NavMapObject? mark = route.marks![i];
                    NavMapObject? next = route.marks[i + 1];
                    if (mark == null || next == null || !mark.shown || !next.shown)
                    {
                        continue;
                    }
                    from = mark.model.get_position();
                    to = next.model.get_position();
                }
                DrawBand(from, to, waypointColor, edge, route.width, true);
            }
        }
        glEnd();
    }

    private void draw_lanes()
    {
        laneTime += (float)Timing_GetDelta();
        if (laneTime > 1.0f / 15.0f)
        {
            laneTime -= 1.0f / 15.0f;
            if (++laneFrame >= 16)
            {
                laneFrame = 0;
            }
        }
        bool rebuilt = build_lanes_mesh();
        if (laneVertexCount == 0)
        {
            return;
        }

        SetOverlayTransform(mapOrientation, OVERLAY_DEPTH);
        SetOverlayStates();
        Shape? shape = laneShapes[laneFrame];
        ClientDALib.Pipeline!.SetTexture(0, shape!.get_rp_handle(0));
        ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
        set_texture_stage_states(ClientDALib.Pipeline, 0, modulate_stage_states);
        set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);
        set_render_states(ClientDALib.Pipeline, vertex_color_states);
        using ScopedRenderState lighting = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.Lighting, 0u);
        uint start = 0;
        if (!SelectMesh(ref laneBuffer, ref laneVertexStart, rebuilt, laneVertices, laneVertexCount, laneIndices, laneIndexCount, true,
            ref start))
        {
            return;
        }
        rpDraw!.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, 0, (uint)laneVertexCount, start,
            (uint)laneIndexCount);
        ClientDALib.Pipeline.SetTexture(0, 0);
        set_render_states(ClientDALib.Pipeline, no_vertex_color_states);
    }

    private static ushort[] build_lanes_mesh_quads = new ushort[] { 0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5 };

    private bool build_lanes_mesh()
    {
        int count = lanes.size();
        if (pan.X == lanePan.X && pan.Y == lanePan.Y && pan.Z == lanePan.Z && laneZoom == zoom &&
            laneSystem == shownSystem!.get_id() && laneCount == count)
        {
            return false;
        }
        lanePan = pan;
        laneZoom = zoom;
        laneSystem = shownSystem!.get_id();
        laneCount = count;
        int vertex = 0;
        int index = 0;
        laneVertexCount = 0;
        laneIndexCount = 0;

        MapFrame frame = get_frame();
        float width = (zoom - 1.0f) * (1.0f / 7.6f) * 0.002f + 0.003f;
        foreach (NavMapLane lane in lanes)
        {
            if (laneVertexCount + 8 > LANE_VERTICES)
            {
                break;
            }
            Vector from = to_map(frame, lane.start);
            Vector to = to_map(frame, lane.end);
            double angle = global::System.MathF.Atan2(to.X - from.X, to.Y - from.Y) + MathConstants.Pi / 2;
            float s = (float)global::System.Math.Sin(angle) * width;
            float c = (float)global::System.Math.Cos(angle) * width;

            foreach (ushort corner in build_lanes_mesh_quads)
            {
                laneIndices![index] = (ushort)(laneVertexCount + corner);
                index++;
            }
            laneIndexCount += 12;
            laneVertexCount += 8;

            for (int side = 0; side < 2; side++)
            {
                Vector from1 = new(from.X + s, from.Y + c, from.Z);
                Vector to1 = new(to.X + s, to.Y + c, to.Z);
                laneVertices![vertex] = new NavMapVertex { position = from, color = 0xFFFFFFFF, u = 0.5f, v = 0.0f };
                vertex++;
                laneVertices[vertex] = new NavMapVertex { position = from1, color = 0x00FFFFFF, u = 1.0f, v = 0.0f };
                vertex++;
                laneVertices[vertex] = new NavMapVertex { position = to, color = 0xFFFFFFFF, u = 0.5f, v = 1.0f };
                vertex++;
                laneVertices[vertex] = new NavMapVertex { position = to1, color = 0x00FFFFFF, u = 1.0f, v = 1.0f };
                vertex++;
                s = -s;
                c = -c;
            }
        }
        return true;
    }

    private void draw_zone_outlines()
    {
        if (!outlineZones)
        {
            return;
        }
        SetOverlayTransform(mapOrientation, OVERLAY_DEPTH);
        SetOverlayStates();
        glBegin(GL_TRIANGLES);
        MapFrame frame = get_frame();
        int bands = 0;
        global::System.Span<Vector> points = stackalloc Vector[16];
        foreach (Universe.ISystem.Zone entry in shownSystem!.get_zones()!)
        {
            Universe.IZone? zone = entry.zone;
            if (outlineFilter && (zone!.get_properties() & (ZONE_TEXTURED | ZONE_NEBULA)) == 0)
            {
                continue;
            }
            Vector size = zone!.get_size() * scale;
            Transform transform = GetZoneTransform(zone, scale);
            int count = 0;
            switch (zone.get_shape())
            {
                case ZS_BOX:
                    count = 4;
                    BoxCorners(transform, size, points);
                    break;
                case ZS_SPHERE:
                {
                    count = 16;
                    float angle = 0.0f;
                    for (int i = 0; i < 16; i++, angle += MathConstants.Pi / 8)
                    {
                        points[i] = CirclePoint(transform, size.X, angle);
                    }
                    break;
                }
                case ZS_ELLIPSOID:
                {
                    count = 16;
                    float angle = 0.0f;
                    for (int i = 0; i < 16; i++, angle += MathConstants.Pi / 8)
                    {
                        points[i] = EdgePoint(zone, transform, scale, angle);
                    }
                    break;
                }
                case ZS_CYLINDER:
                    count = 4;
                    size.Y *= 0.5f;
                    CylinderCorners(transform, size, points);
                    break;
                default:
                    break;
            }
            if (count != 0)
            {
                for (int i = 0; i < count; i++)
                {
                    points[i] = to_map(frame, points[i]);
                }
                for (int i = 0; i < count; i++)
                {
                    DrawBand(points[i], points[(i + 1) % count], new RGBA(0xFF, 0x00, 0x00, 0xFF), new RGBA(0x1F, 0x00, 0x00, 0x00),
                        0.0025f, false);
                }
                bands += count;
            }
            if (bands >= 256)
            {
                bands = 0;
                glEnd();
                SetOverlayStates();
                glBegin(GL_TRIANGLES);
            }
        }
        glEnd();
    }

    private void draw_fields()
    {
        bool rebuilt = build_fields();
        if (batchVertexCount == 0)
        {
            return;
        }
        SetOverlayTransform(mapOrientation, OVERLAY_DEPTH);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_CULL_FACE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        set_render_states(ClientDALib.Pipeline, vertex_color_states);
        using ScopedRenderState lighting = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.Lighting, 0u);
        uint start = 0;
        if (!SelectMesh(ref fieldBuffer, ref batchVertexStart, rebuilt, batchVertices, batchVertexCount, batchIndices,
            batchIndexTotal, true, ref start))
        {
            return;
        }
        for (int i = 0; i < batchCount; i++)
        {
            Shape? shape = batchShapes[batchTexture[i]];
            ClientDALib.Pipeline!.SetTexture(0, shape!.get_rp_handle(0));
            ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
            set_texture_stage_states(ClientDALib.Pipeline, 0, modulate_stage_states);
            set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);
            rpDraw!.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, (uint)batchMinIndex[i],
                (uint)batchVertexNum[i], (uint)batchStart[i] + start, (uint)batchIndexCount[i]);
        }
        ClientDALib.Pipeline!.SetTexture(0, 0);
        set_render_states(ClientDALib.Pipeline, no_vertex_color_states);
    }

    private struct build_fields_FieldTexture
    {
        public uint property;
        public int texture;

        public build_fields_FieldTexture(uint property, int texture)
        {
            this.property = property;
            this.texture = texture;
        }
    }

    private static build_fields_FieldTexture[] build_fields_fieldTextures = new build_fields_FieldTexture[]
    {
        new(0x40, 0), new(0x80, 1), new(0x100, 5), new(0x200, 6), new(0x400, 7), new(0x800, 8), new(0x1000, 3), new(0x2000, 4),
        new(ZONE_NEBULA, 2)
    };

    private bool build_fields()
    {
        if (pan.X == batchPan.X && pan.Y == batchPan.Y && pan.Z == batchPan.Z && batchZoom == zoom &&
            batchSystem == shownSystem!.get_id())
        {
            batchTime += (float)Timing_GetDelta();
            if (batchTime < RECOUNT_TIME)
            {
                return false;
            }
            batchTime -= RECOUNT_TIME;
            int visible = 0;
            foreach (Universe.IZone? zone in zones)
            {
                if ((zone!.get_properties() & ZONE_FIELDS) == 0)
                {
                    continue;
                }
                if (!allVisited && (GetZoneVisit(zone) & VISITED_SEEN) == 0)
                {
                    continue;
                }
                visible++;
            }
            if (visible == batchShown)
            {
                return false;
            }
            batchShown = visible;
        }
        batchPan = pan;
        batchZoom = zoom;
        batchSystem = shownSystem!.get_id();
        batchVertexCount = 0;
        batchIndexTotal = 0;

        MapFrame frame = get_frame();
        int lastTexture = -1;
        batchCount = 0;
        int vertex = 0;
        global::System.Span<Vector> points = stackalloc Vector[33];
        foreach (Universe.IZone? zone in zones)
        {
            uint properties = zone!.get_properties();
            if ((properties & ZONE_FIELDS) == 0)
            {
                continue;
            }
            if (!allVisited && (GetZoneVisit(zone) & VISITED_SEEN) == 0)
            {
                continue;
            }

            int texture = -1;
            foreach (build_fields_FieldTexture field in build_fields_fieldTextures)
            {
                if ((properties & field.property) != 0)
                {
                    texture = field.texture;
                    break;
                }
            }
            bool plain = false;
            Vector color = new(0.0f, 0.0f, 0.0f);
            if (texture == 2)
            {
                color = zone.get_fog_color() * 1.5f;
                if (color.X > 1.0f)
                {
                    color.X = 1.0f;
                }
                if (color.Y > 1.0f)
                {
                    color.Y = 1.0f;
                }
                if (color.Z > 1.0f)
                {
                    color.Z = 1.0f;
                }
            }
            if ((properties & ZONE_PLAIN) != 0)
            {
                texture = 2;
                color = new Vector(0.0f, 0.0f, 0.0f);
                plain = true;
            }
            else if (texture == -1)
            {
                continue;
            }
            if (batchShapes[texture] == null)
            {
                continue;
            }
            ZoneShape shape = zone.get_shape();
            if (shape != ZS_ELLIPSOID && shape != ZS_SPHERE)
            {
                continue;
            }

            int alpha = 0xFF;
            if (moving)
            {
                alpha = FloatToInt(191.0f / zoom + 64.0f);
            }
            else if (view == VIEW_ZOOMED)
            {
                alpha = 0x56;
            }
            if (batchVertexCount + 33 > BATCH_VERTICES || (texture != lastTexture && batchCount == BATCH_MAX))
            {
                break;
            }
            if (texture != lastTexture)
            {
                batchMinIndex[batchCount] = batchVertexCount;
                batchTexture[batchCount] = texture;
                batchVertexNum[batchCount] = 0;
                batchStart[batchCount] = batchIndexTotal;
                batchIndexCount[batchCount] = 0;
                lastTexture = texture;
                batchCount++;
            }
            uint rgba = (uint)alpha << 24 | 0xFFFFFF;
            if (texture == 2)
            {
                rgba = (uint)alpha << 24 | (uint)((FloatToInt(color.X * 255.0f) & 0xFF) << 16) |
                    (uint)((FloatToInt(color.Y * 255.0f) & 0xFF) << 8) | (uint)(FloatToInt(color.Z * 255.0f) & 0xFF);
            }

            Vector size = zone.get_size() * scale;
            Transform transform = GetZoneTransform(zone, scale);
            float angle = 0.0f;
            for (int j = 0; j < 32; j++, angle += MathConstants.Pi / 16)
            {
                if (shape == ZS_ELLIPSOID)
                {
                    points[j] = EdgePoint(zone, transform, scale, angle);
                }
                else
                {
                    points[j] = CirclePoint(transform, size.X, angle);
                }
            }
            points[32] = transform.Translation;
            if (!plain)
            {
                for (int j = 0; j < 33; j++)
                {
                    ScatterPoint(ref points[j]);
                }
            }
            for (int j = 0; j < 33; j++)
            {
                points[j] = to_map(frame, points[j]);
            }

            float texels = 1.0f / (zoom * 0.09f);
            int @base = batchVertexCount;
            batchVertexCount += 33;
            batchVertexNum[batchCount - 1] += 33;
            for (int j = 0; j < 32; j++)
            {
                batchVertices![vertex] = new NavMapVertex
                {
                    position = points[j], color = rgba, u = (points[j].X - points[32].X) * texels + 0.5f,
                    v = (points[j].Y - points[32].Y) * texels + 0.5f
                };
                vertex++;
            }
            batchVertices![vertex] = new NavMapVertex { position = points[32], color = rgba, u = 0.5f, v = 0.5f };
            vertex++;

            batchIndexCount[batchCount - 1] += 96;
            for (int j = 0; j < 32; j++)
            {
                batchIndices![batchIndexTotal++] = (ushort)(@base + j);
                batchIndices[batchIndexTotal++] = (ushort)(@base + (j + 1) % 32);
                batchIndices[batchIndexTotal++] = (ushort)(@base + 32);
            }
        }
        return true;
    }

    private void draw_zone_shapes()
    {
        if (mapMode != MODE_POLITICAL && mapMode != MODE_PATROL && mapMode != MODE_MISSIONS && mapMode != MODE_MINEABLE)
        {
            return;
        }
        bool rebuilt = build_zone_shapes();
        if (plainVertexCount == 0)
        {
            return;
        }
        SetOverlayTransform(mapOrientation, OVERLAY_DEPTH);
        SetOverlayStates();
        set_render_states(ClientDALib.Pipeline, vertex_color_states);
        set_texture_stage_states(ClientDALib.Pipeline, 0, disabled_stage_states);
        set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);
        using ScopedRenderState lighting = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.Lighting, 0u);
        uint start = 0;
        if (!SelectMesh(ref shapeBuffer, ref plainVertexStart, rebuilt, plainVertices, plainVertexCount, plainIndices,
            plainIndexCount, false, ref start))
        {
            return;
        }
        rpDraw!.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, 0, (uint)plainVertexCount, start,
            (uint)plainIndexCount);
        set_render_states(ClientDALib.Pipeline, no_vertex_color_states);
    }

    private bool zone_shown(Universe.IZone? zone, int objectiveZoneCount)
    {
        uint factions = zone!.get_faction_count();
        if (mapMode == MODE_POLITICAL)
        {
            if (factions == 0 || zone.has_path_label())
            {
                return false;
            }
        }
        else if (mapMode == MODE_PATROL)
        {
            if (factions == 0 || !zone.has_path_label())
            {
                return false;
            }
        }
        else if (mapMode == MODE_MINEABLE)
        {
            if ((GetZoneVisit(zone) & ZONE_VISIT_MINEABLE) == 0)
            {
                return false;
            }
        }
        else
        {
            if (factions == 0)
            {
                return false;
            }
            uint id = zone.get_id();
            bool listed = false;
            for (int i = 0; i < objectiveZoneCount; i++)
            {
                if (objectiveZones[i] == id)
                {
                    listed = true;
                    break;
                }
            }
            if (!listed)
            {
                return false;
            }
        }
        if (!allVisited && (GetZoneVisit(zone) & VISITED_SEEN) == 0)
        {
            return false;
        }
        return true;
    }

    private static ushort[] build_zone_shapes_quad = new ushort[] { 0, 1, 2, 0, 2, 3 };

    private bool build_zone_shapes()
    {
        int objectiveZoneCount = objectiveZones.size();
        StdList<Universe.ISystem.Zone> list = shownSystem!.get_zones()!;
        if (pan.X == plainPan.X && pan.Y == plainPan.Y && pan.Z == plainPan.Z && plainZoom == zoom &&
            plainSystem == shownSystem.get_id() && plainFilter == reputationView && plainMode == mapMode)
        {
            plainTime += (float)Timing_GetDelta();
            if (plainTime < RECOUNT_TIME)
            {
                return false;
            }
            plainTime -= RECOUNT_TIME;
            int shown = 0;
            foreach (Universe.ISystem.Zone entry in list)
            {
                if (zone_shown(entry.zone, objectiveZoneCount))
                {
                    shown++;
                }
            }
            if (shown == plainShown)
            {
                return false;
            }
            plainShown = shown;
        }
        plainPan = pan;
        plainZoom = zoom;
        plainSystem = shownSystem.get_id();
        plainFilter = reputationView;
        plainMode = mapMode;
        int vertex = 0;
        int index = 0;
        plainVertexCount = 0;
        plainIndexCount = 0;

        MapFrame frame = get_frame();
        int reputation = Player_GetReputation();
        global::System.Span<Vector> points = stackalloc Vector[38];
        foreach (Universe.ISystem.Zone entry in list)
        {
            Universe.IZone? zone = entry.zone;
            if (!zone_shown(zone, objectiveZoneCount))
            {
                continue;
            }

            float attitude = 0.0f;
            float total = 0.0f;
            uint factions = zone!.get_faction_count();
            for (uint i = 0; i < factions; i++)
            {
                uint faction = 0;
                float weight = 0.0f;
                if (!zone.get_faction((int)i, ref faction, ref weight))
                {
                    continue;
                }
                float feeling = 0.0f;
                if (Reputation.Vibe.GetGroupFeelingsTowards(reputation, faction, ref feeling) == 0)
                {
                    attitude += feeling * weight;
                    total += weight;
                }
            }
            if (total == 0.0f)
            {
                total = 1.0f;
            }
            attitude /= total;
            if (mapMode == MODE_POLITICAL || mapMode == MODE_PATROL)
            {
                if (reputationView == REPUTATION_ALL)
                {
                    if (!(attitude > Reputation.HOSTILE_REPUTATION && attitude < Reputation.FRIENDLY_REPUTATION))
                    {
                        continue;
                    }
                }
                else if (reputationView == REPUTATION_HOSTILE)
                {
                    if (attitude > Reputation.HOSTILE_REPUTATION)
                    {
                        continue;
                    }
                }
                else if (reputationView == REPUTATION_FRIENDLY)
                {
                    if (attitude < Reputation.FRIENDLY_REPUTATION)
                    {
                        continue;
                    }
                }
            }
            RGBA color = NeuroNet_GetReputationColor(attitude);
            if (mapMode == MODE_MINEABLE)
            {
                color = colorYellow;
            }
            if (mapMode != MODE_PATROL && mapMode != MODE_POLITICAL)
            {
                color.a = (byte)FloatToInt(color.a * 0.5f);
            }

            Vector size = zone.get_size() * scale;
            Transform transform = GetZoneTransform(zone, scale);
            int count;
            ZoneShape shape = zone.get_shape();
            switch (shape)
            {
                case ZS_BOX:
                    count = 4;
                    BoxCorners(transform, size, points);
                    break;
                case ZS_SPHERE:
                case ZS_ELLIPSOID:
                {
                    float angle = 0.0f;
                    for (int j = 0; j < 16; j++, angle += MathConstants.Pi / 8)
                    {
                        if (shape == ZS_SPHERE)
                        {
                            points[j] = CirclePoint(transform, size.X, angle);
                        }
                        else
                        {
                            points[j] = EdgePoint(zone, transform, scale, angle);
                        }
                    }
                    points[16] = transform.Translation;
                    count = 17;
                    break;
                }
                case ZS_CYLINDER:
                {
                    size.Y *= 0.5f;
                    if (moving || view == VIEW_ZOOMED)
                    {
                        float fraction = (zoom - 1.0f) * (1.0f / 7.6f);
                        size.X /= fraction * 2.0f + 1.0f;
                    }
                    CylinderCorners(transform, size, points);
                    Transform first = Transform.Identity;
                    Transform second = Transform.Identity;
                    Vector offset = transform.Orientation.GetJ() * size.Y;
                    first.Translation = transform.Translation + offset;
                    second.Translation = transform.Translation - offset;
                    float angle = 0.0f;
                    for (int j = 0; j < 16; j++, angle += MathConstants.Pi / 8)
                    {
                        points[4 + j] = CirclePoint(first, size.X, angle);
                        points[21 + j] = CirclePoint(second, size.X, angle);
                    }
                    points[20] = first.Translation;
                    points[37] = second.Translation;
                    count = 38;
                    break;
                }
                default:
                    continue;
            }
            for (int k = 0; k < count; k++)
            {
                points[k] = to_map(frame, points[k]);
            }

            uint rgba = (uint)color.a << 24 | (uint)(color.r << 16) | (uint)(color.g << 8) | (uint)color.b;
            if (plainVertexCount + count >= PLAIN_VERTICES)
            {
                break;
            }
            for (int k = 0; k < count; k++)
            {
                plainVertices![vertex] = new NavMapColorVertex { position = points[k], color = rgba };
                vertex++;
            }

            var fan = (int first, int points, int centre) =>
            {
                for (int k = 0; k < points; k++)
                {
                    plainIndices![index] = (ushort)(plainVertexCount + first + k);
                    index++;
                    plainIndices[index] = (ushort)(plainVertexCount + first + (k + 1) % points);
                    index++;
                    plainIndices[index] = (ushort)(plainVertexCount + centre);
                    index++;
                }
                plainIndexCount += points * 3;
            };
            if (count == 4 || shape == ZS_CYLINDER)
            {
                foreach (ushort corner in build_zone_shapes_quad)
                {
                    plainIndices![index] = (ushort)(plainVertexCount + corner);
                    index++;
                }
                plainIndexCount += 6;
                if (shape == ZS_CYLINDER)
                {
                    fan(4, 16, 20);
                    fan(21, 16, 37);
                }
            }
            else
            {
                fan(0, count - 1, count - 1);
            }
            plainVertexCount += count;
        }
        return true;
    }

    private void draw_group()
    {
        if (view == VIEW_UNIVERSE || global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return;
        }
        if (groupPositions.empty())
        {
            return;
        }
        if (groupMarker.instance == -1)
        {
            groupMarker.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\NAV_playership.3db", null, false);
            groupMarker.set_color(colorGreen);
        }
        MapFrame frame = get_frame();
        float reach = MarkerReach(markerRadius, moving, zoom, reachX, moveReach, moveDelta.Z, moveFade);
        float markerScale = reach / (reachZ + reachZ) * frame.size.X * 60.0f;
        foreach (GroupPosition member in groupPositions)
        {
            if (member.system != shownSystem!.get_id())
            {
                continue;
            }
            Vector position = to_map(frame, member.position * scale);
            position.Z = OVERLAY_DEPTH;
            Transform transform = Transform.Identity;
            transform.Orientation.SetZRotation(0.0f);
            transform.Orientation.Scale(markerScale);
            transform.Translation = position;
            DALib.Engine.SetTransform(groupMarker.instance, transform);
            DALib.Engine.UpdateInstance(groupMarker.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
            ClientDALib.Renderer!.RenderInstance(camera, groupMarker.instance, 1.0f, OBJECT_RENDER_FLAGS, null, null);
        }
    }

    private void draw_labels()
    {
        if (mapMode == MODE_LEGEND || mapMode == MODE_INFOCARD || mapMode == MODE_BASES)
        {
            return;
        }
        labels.clear();
        glDisable(GL_LIGHTING);
        glDisable(GL_DEPTH_TEST);

        IFont? font;
        if (screenWidth >= 1600)
        {
            font = Font.FindFont("NavMap1600");
        }
        else if (screenWidth == 1024)
        {
            font = Font.FindFont("NavMap1024");
        }
        else if (screenWidth == 1280 || screenWidth == 1152)
        {
            font = Font.FindFont("NavMap1280");
        }
        else
        {
            font = Font.FindFont("NavMap800");
        }

        RGBA color = colorLightBlue;
        if (moving && (nextView == VIEW_UNIVERSE || view == nextView))
        {
            color.a = (byte)DoubleToInt((1.0 - moveFade) * 255.0);
        }
        Font.SetColor(color);

        if ((view != VIEW_SYSTEM && view != VIEW_UNIVERSE) || (moving && nextView == VIEW_ZOOMED))
        {
            foreach (NavMapObject? @object in objects)
            {
                @object!.marked = false;
            }
        }

        label_objects(font, OBJ_PLANET);
        label_objects(font, OBJ_JUMP_GATE | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE);
        label_objects(font, OBJ_MOON | OBJ_STATION | OBJ_CAPITAL);
    }

    private void label_objects(IFont? font, uint types)
    {
        foreach (NavMapObject? @object in objects)
        {
            if (@object!.ids != 0 && @object.shown && @object.kind == NAVOBJ_SOLAR && (@object.type & types) != 0)
            {
                make_label(font, @object);
                draw_label(font, @object);
            }
        }
    }

    private void make_label(IFont? font, NavMapObject? @object)
    {
        string name = "";
        if (@object!.label == null)
        {
            @object.label = new TextBlock();
            @object.label.set_font(font);
            @object.label.set_size(1.0f, labelPlace.Z);
            if (LoadResourceString((uint)@object.ids, ref name, 128) == 0)
            {
                name = "";
            }
            @object.label.set_text(name);
            @object.labelWidth = (float)font!.get_size(name, -1).width;
            return;
        }
        if (@object.marked == @object.labelMarked)
        {
            return;
        }
        @object.labelMarked = @object.marked;
        if (LoadResourceString((uint)@object.ids, ref name, 128) == 0)
        {
            name = "";
        }
        string text;
        if (@object.labelMarked)
        {
            text = Text.Fit("*", neuroNetBufferSize - 1);
            text = Text.Fit(text + name, neuroNetBufferSize - 1);
        }
        else
        {
            text = Text.Fit(name, neuroNetBufferSize - 1);
        }
        @object.label.set_text(text);
        @object.labelWidth = (float)font!.get_size(text, -1).width;
    }

    private void draw_label(IFont? font, NavMapObject? @object)
    {
        float height = font!.get_fixed_height() * LABEL_HEIGHT_SCALE * 0.018f;
        bool zoomed = (view != VIEW_SYSTEM && view != VIEW_UNIVERSE) || (moving && nextView == VIEW_ZOOMED);
        Vector position = default;
        if (zoomed)
        {
            Vector place = to_map(get_frame(), @object!.position);
            Vector half = mapSize * 0.5f;
            position.X = place.X / half.X;
            position.Z = -(place.Y / half.Y);
        }
        else
        {
            position.X = @object!.position.X / reachX;
            position.Z = @object.position.Z / reachZ;
        }
        position.X *= LABEL_SCALE_X;
        position.Z *= LABEL_SCALE_Y;
        float width = @object.labelWidth / screenWidth;
        float x = position.X - width * 0.5f;
        float y = -position.Z;
        if (!place_label(ref x, ref y, width, height, @object))
        {
            if (zoomed)
            {
                return;
            }
            float left = x * 0.9f;
            float scaledWidth = width * 1.2f;
            foreach (NavMapLabel label in labels)
            {
                if (label.x + label.width < left || left + scaledWidth < label.x || label.height + label.y < y ||
                    y + height < label.y)
                {
                    continue;
                }
                if (label.@object != null)
                {
                    label.@object.marked = true;
                }
            }
            return;
        }

        Vector point = new(x, y + 0.05f, labelPlace.Z);
        TextBox box = new()
        {
            x = 0.0f, y = 0.0f, w = 0.0f, h = 0.0f, halign = TextBox.ALIGN_NEAR, valign = TextBox.ALIGN_NEAR
        };
        ScreenPoint extent = Font.SizeToScreen(1.0f, 0.03f, labelPlace.Z);
        box.w = extent.x;
        box.h = extent.y;
        if (zoomed)
        {
            Vector front = point;
            front.Z -= 0.05f;
            ScreenPoint left = Font.ToScreen(front);
            point.Z += 0.1f;
            ScreenPoint top = Font.ToScreen(point);
            box.x = left.x;
            box.y = top.y;
        }
        else
        {
            ScreenPoint place = Font.ToScreen(point);
            box.x = place.x;
            box.y = place.y;
        }
        box.draw(@object.label, 0.0f, 0.0f);
    }

    private bool label_fits(float x, float y, float width, float height)
    {
        x *= 0.9f;
        width *= 1.2f;
        if (x + width > 0.21f || x < -0.21f || height - y > 0.192f || -y < -0.198f)
        {
            return false;
        }
        foreach (NavMapLabel label in labels)
        {
            if (label.x + label.width < x || label.x > x + width || label.height + label.y < y || y + height < label.y)
            {
                continue;
            }
            return false;
        }
        return true;
    }

    private bool place_label(ref float x, ref float y, float width, float height, NavMapObject? @object)
    {
        bool fits = label_fits(x, y, width, height);
        if (!fits)
        {
            float stepX = 1.0f / screenWidth;
            float stepY = 1.0f / screenHeight;
            for (int i = 0; i < 15 && !fits; i++)
            {
                float dx = i * stepX;
                float dy = i * stepY;
                float[][] moves = new float[][]
                {
                    new float[] { 0.0f, dy }, new float[] { 0.0f, -dy }, new float[] { dx, 0.0f }, new float[] { -dx, 0.0f },
                    new float[] { dx, dy }, new float[] { -dx, -dy }, new float[] { dx, -dy }, new float[] { -dx, dy }
                };
                foreach (float[] move in moves)
                {
                    if (label_fits(x + move[0], y + move[1], width, height))
                    {
                        x += move[0];
                        y += move[1];
                        fits = true;
                        break;
                    }
                }
            }
            if (!fits)
            {
                return false;
            }
        }
        labels.push_back(new NavMapLabel { x = x, y = y, width = width * 1.4f, height = height * 1.4f, @object = @object });
        return true;
    }
}

public static partial class Globals
{
    public static void NavMap_SetGroupPositions(StdVector<GroupPosition> positions)
    {
        groupPositions.clear();
        foreach (GroupPosition element in positions)
        {
            GroupPosition member = element;
            if (member.@base != 0)
            {
                member.position = GetBasePosition(member.@base, member.system);
            }
            if (!IsNearOrigin(member.position))
            {
                groupPositions.push_back(member);
            }
        }
    }

    public static void NavMap_GetGridSquare(in Vector position, ref string text, int size)
    {
        float scale = 1.0f;
        Universe.ISystem? system = Universe.get_system(Player_GetSystem());
        if (system != null)
        {
            scale = system.get_nav_map_scale();
        }
        float z = scale * position.Z + 2700.0f;
        float x = scale * position.X;

        string format = "";
        LoadResourceString(IDS_GRID_SQUARE, ref format, 64);

        int row = 0;
        for (float line = -99999.0f; row < 8 && z >= line; line += 33333.0f)
        {
            row++;
        }
        int column = 0;
        for (float line = -99999.0f; column < 8 && x >= line; line += 33333.0f)
        {
            column++;
        }

        string rowText = "";
        LoadResourceString((uint)(IDS_GRID_ROW + row), ref rowText, 16);
        string columnText = "";
        LoadResourceString((uint)(FmtStrIds.IDS_GRID_LETTERS + column), ref columnText, 16);
        text = Text.Fit(CFormat.Swprintf(format, rowText, columnText), size - 1);
    }

    public static Universe.IZone? NavMap_FindZone(Universe.ISystem? system, in Vector position, bool named, bool described, bool any)
    {
        ISpatialPartition? tree = system!.get_zone_tree();
        if (tree == null)
        {
            return null;
        }

        Universe.IZone? best = null;
        ISpatialPartition.Result_2048 found = new();
        if (tree.query(new Geometry.Sphere(position, 0.1f), found) > 0)
        {
            float smallest = 1e20f;
            for (uint i = 0; i < found.count; i++)
            {
                Universe.IZone? zone = (Universe.IZone?)found[i];
                if (named && zone!.get_name() == 0)
                {
                    continue;
                }
                if (described && zone!.get_ids_info() == 0)
                {
                    continue;
                }
                if (!any)
                {
                    byte visit = GetZoneVisit(zone);
                    if ((visit & VISITED_SEEN) == 0)
                    {
                        continue;
                    }
                    if (described && (visit & ZONE_VISIT_DESCRIBED) == 0)
                    {
                        continue;
                    }
                }
                if (!zone!.in_zone_xz(position, 0.0f))
                {
                    continue;
                }
                float radius = zone.get_radius();
                if (radius < smallest)
                {
                    smallest = radius;
                    best = zone;
                }
            }
        }
        return best;
    }

    internal static uint[] NavMap_IsListedName_unlisted = new uint[] { 0, 0x3FC27, 0x3FC2E, 0x3FC28, 0xEB41, 0xEB3F, 0x300EA, 0x30052, 0x3009C, 0x3009D, 0x300BF };

    public static bool NavMap_IsListedName(uint name)
    {
        foreach (uint id in NavMap_IsListedName_unlisted)
        {
            if (name == id)
            {
                return false;
            }
        }
        return true;
    }

    public static void NavMap_OpenPending()
    {
        if (pendingSystem != 0)
        {
            KeyMap_SendEvent(USER_NAV_MAP, false);
        }
    }

    public static void NavMap_SetPendingSystem(int id, bool zone)
    {
        uint wanted = (uint)id;
        for (Universe.ISystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            if (zone)
            {
                foreach (Universe.ISystem.Zone entry in system.get_zones()!)
                {
                    if (entry.zone!.get_id() == wanted)
                    {
                        pendingPosition = entry.zone.get_position();
                        pendingPlace = true;
                        pendingSystem = system.get_id();
                        return;
                    }
                }
                continue;
            }

            if (system.get_id() == wanted)
            {
                pendingSystem = system.get_id();
                return;
            }
            Universe.ISystem.Object @object = new();
            uint count = system.get_object_count();
            for (uint i = 0; i < count; i++)
            {
                if (system.get_object((int)i, @object) && CreateID(@object.nickname) == wanted)
                {
                    pendingPosition = @object.position;
                    pendingPlace = true;
                    pendingSystem = system.get_id();
                    return;
                }
            }
        }
    }

    public static bool NavMap_IsOpen()
    {
        return Win3D_Find("NeuroNetNavMap") != null;
    }
}

internal static partial class NN_NavMap_cpp
{
    public const int VIEW_UNIVERSE = 0;
    public const int VIEW_SYSTEM = 1;
    public const int VIEW_ZOOMED = 2;
    public const int MODE_PHYSICAL = 0;
    public const int MODE_POLITICAL = 1;
    public const int MODE_PATROL = 2;
    public const int MODE_MISSIONS = 3;
    public const int MODE_LEGEND = 4;
    public const int MODE_MINEABLE = 5;
    public const int MODE_INFOCARD = 6;
    public const int MODE_BASES = 7;
    public const int REPUTATION_ALL = 0;
    public const int REPUTATION_HOSTILE = 1;
    public const int REPUTATION_FRIENDLY = 2;
    public const int NAVOBJ_SOLAR = 0;
    public const int NAVOBJ_OTHER = 1;
    public const int NAVOBJ_PLAYER = 2;
    public const int NAVOBJ_WAYPOINT = 3;
    public const int NAVOBJ_OBJECTIVE = 4;
    internal const uint ZONE_FIELDS = 0x3FFC0;
    internal const uint ZONE_TEXTURED = 0x7FC0;
    internal const uint ZONE_NEBULA = 0x8000;
    internal const uint ZONE_PLAIN = 0x30000;
    internal const byte ZONE_VISIT_MINEABLE = 0x04;
    internal const byte ZONE_VISIT_DESCRIBED = 0x08;
    internal const float MAP_DEPTH = -0.71f;
    internal const float OVERLAY_DEPTH = -0.5499999523162842f;
    internal const float MAP_REACH = 112000.0f;
    internal const float ZOOMED_SCALE = 8.6f;
    internal const float FADE_TIME = 0.4f;
    internal const float PAN_TIME = 1.5f;
    internal const float RECOUNT_TIME = 1.0f;
    internal const float PANEL_LEFT = -0.434f;
    internal const float PANEL_RIGHT = 0.421f;
    internal static float[] ROW_TEXT_Y = new float[] { (float)(0.046f + 0.135f + 0.07f), (float)(0.046f + 0.07f), (float)(-0.089f + 0.07f) };
    internal const float DIGIT_OFFSET = 0.008f;
    internal const float SMALLEST_DRAWN = 550.0f;
    internal const float LABEL_HEIGHT_SCALE = 33.333336f;
    internal const float LABEL_SCALE_X = 0.2f;
    internal const float LABEL_SCALE_Y = 0.18f;
    internal const uint IDS_HIDDEN_SYSTEM = 0x62A;
    internal const uint IDS_UNIVERSE = 0x505;
    internal const uint IDS_GRID_SQUARE = 0x54D;
    internal const uint IDS_GRID_ROW = 1301;
    internal const uint IDS_WAYPOINT_NUMBER = 0x54B;
    internal const uint IDS_WAYPOINT_SYSTEM = 0x54C;
    internal const uint IDS_OBJECTIVE_STEP = 0x4DF;
    internal const uint IDS_OBJECTIVE = 0x331C;
    internal const uint IDS_ABORT_SINGLE = 0x4DB;
    internal const uint IDS_ABORT_MULTI = 0x689;
    internal const uint IDS_PLAYER_POSITION = 0x219A;
    internal const uint IDS_WAYPOINT_MARK = 0x219B;
    internal static uint[] modeTitles = new uint[] { 0x53A, 0x53B, 0x53C, 0x53D, 0x550, 0x551, 1, 0x3C8 };
    internal static string?[] batchShapeNames = new string?[] { "asteroidtest", "nav_terrain_debris", "dustcloud", "nav_terrain_mines", "nav_terrain_badlands", "nav_terrain_ice", "nav_terrain_lava", "nav_terrain_nomadast", "nav_terrain_ice" };
    internal const string SPACE_OBJECTS = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\";
    internal const string SPACE_OBJECTS_MAT = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\spaceobjects.mat";
    internal const int LANE_VERTICES = 1024;
    internal const int LANE_INDICES = 3072;
    internal const int BATCH_VERTICES = 1536;
    internal const int BATCH_INDICES = 4608;
    internal const int BATCH_MAX = 16;
    internal const int PLAIN_VERTICES = 6000;
    internal const int PLAIN_INDICES = 18000;
    internal const uint MAP_RENDER_FLAGS = 768;
    internal const uint OBJECT_RENDER_FLAGS = 776;

    public partial class NavMapObject
    {
        public NavMapObject()
        {
            label = null;
            labelMarked = false;
            marked = false;
        }

        protected virtual void Destruct()
        {
            label?.Delete();
            text.Delete();
            model.Delete();
        }

        public void Delete() => Destruct();

        public int kind;
        public uint type;
        public Object3D model = new();
        public Vector position;
        public float radius;
        public float baseRadius;
        public float angle;
        public bool shown;
        public int ids;
        public int infocard;
        public int colorKind;
        public int waypoint;
        public WString text = new();
        public Universe.ISystem? system;
        public float pulseSpeed;
        public float pulse;
        public uint id;
        public byte visit;
        public TextBlock? label;
        public float labelWidth;
        public bool labelMarked;
        public bool marked;
    }

    public partial class NavMapEntry
    {
        public uint systemID;
        public Vector position;
        public int name;
        public int system;
    }

    public partial class NavMapLabel
    {
        public float x;
        public float y;
        public float width;
        public float height;
        internal NavMapObject? @object;
    }

    public partial class NavMapRing
    {
        public string nickname { get; set => field = Text.Fit(value, 31); } = "";
        public Vector position;
        public string nextRing { get; set => field = Text.Fit(value, 31); } = "";
        public string prevRing { get; set => field = Text.Fit(value, 31); } = "";
    }

    public partial class NavMapLane
    {
        public Vector start;
        public Vector end;
    }

    public partial class NavMapJump
    {
        internal NavMapObject? from;
        internal NavMapObject? to;
        public bool both;
        public int route;
    }

    public partial struct NavMapVertex
    {
        public Vector position;
        public uint color;
        public float u;
        public float v;
    }

    public partial struct NavMapColorVertex
    {
        public Vector position;
        public uint color;
    }

    public partial class MapFrame
    {
        public Vector corner;
        public Vector size;
    }

    internal static WINFACTORY<NeuroNetNavMap> factory;
    internal static int mapMode = MODE_PHYSICAL;
    internal static int reputationView = REPUTATION_ALL;
    internal static bool labelsShown = true;
    internal static global::Liberty.Graphics.RenderPipeline? rpVertexBuffer;
    internal static global::Liberty.Graphics.RenderPipeline? rpIndexBuffer;
    internal static global::Liberty.Graphics.RenderPipeline? rpDraw;
    internal static uint fieldBuffer = 0;
    internal static uint shapeBuffer = 0;
    internal static uint laneBuffer = 0;
    internal static uint pendingSystem = 0;
    internal static bool pendingPlace = false;
    internal static Vector pendingPosition;
    internal static StdVector<GroupPosition> groupPositions = new();

    internal static uint ValueID(FmtStr.Val? val)
    {
        return val!.value is uint bits ? bits : 0;
    }

    internal static byte GetZoneVisit(Universe.IZone? zone)
    {
        byte state = 0;
        Player_GetVisitedState(zone!.get_id(), ref state);
        return (byte)(state | zone.get_visit());
    }

    internal static void SetTextColor(WinControl? text, in RGBA color, bool used)
    {
        text!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), used);
    }

    internal static void SetHidden(global::System.ReadOnlySpan<WinControl?> controls, bool hidden)
    {
        foreach (WinControl? control in controls)
        {
            control!.handle_message(WIN_HIDE, hidden, 0);
        }
    }

    internal static void ScaleModel(WinControl? control, float factor)
    {
        Transform transform = DALib.Engine.GetTransform(control!.@object.instance);
        transform.Orientation.Scale(factor);
        DALib.Engine.SetTransform(control.@object.instance, transform);
    }

    internal static void SetRichText(RichTextWin? window, RenderDisplayList list)
    {
        window!.clear();
        window.append(list);
        window.set_scroll(0, 0);
    }

    internal static void SetRichText(RichTextWin? window, string? text)
    {
        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        RichText_Read(text, (uint)text!.Length, list, false);
        SetRichText(window, list);
        list.Delete();
    }

    internal static void RequestTip(ToolTipInfo tip)
    {
        tip.pos = Win3D_GetMousePosition() - new Vector(0.0f, 0.03f, 0.0f);
        tip.offset = new Vector(0.0f, 0.0f, 0.0f);
        tip.hasPos = true;
        using ToolTipInfo current = new();
        if (ToolTip_GetInfo(current) && current.ids == tip.ids)
        {
            tip.pos = current.pos;
        }
        ToolTip_Request(tip);
    }

    internal static void SpaceObjectFile(ref string file, string? model)
    {
        file = Text.Fit(SPACE_OBJECTS, CRuntime.MAX_PATH - 1);
        file = Text.Fit(file + model, CRuntime.MAX_PATH - 1);
        file = Text.Fit(file + ".3db", CRuntime.MAX_PATH - 1);
    }

    internal static bool LoadSpaceObject(NavMapObject? @object, string? model)
    {
        string file = "";
        SpaceObjectFile(ref file, model);
        string path = "";
        GetFileSysPath(ref path, file, DALib.Data);
        if (CRuntime._access(path, 0) == -1)
        {
            return false;
        }
        @object!.model.load(file, SPACE_OBJECTS_MAT, true);
        return true;
    }

    internal static float CentreAngle(uint type, float x, float z)
    {
        if ((type & (OBJ_MOON | OBJ_PLANET)) == 0)
        {
            return 0.0f;
        }
        float dx = -x;
        float dz = -z;
        float length = global::System.MathF.Sqrt(dx * dx + dz * dz);
        if (length <= 0.0f)
        {
            return 0.0f;
        }
        dx /= length;
        dz /= length;
        float angle = global::System.MathF.Acos(dx) * (180.0f / MathConstants.Pi);
        if (dz > 0.0f)
        {
            angle = 360.0f - angle;
        }
        return angle;
    }

    internal static float ZoomedReach(float reach, float zoom)
    {
        float divisor = zoom * 0.5f;
        if (divisor < 1.0f)
        {
            divisor = 1.0f;
        }
        return reach / divisor;
    }

    internal static void DrawBand(in Vector from, in Vector to, in RGBA center, in RGBA edge, float width, bool textured)
    {
        double angle = global::System.MathF.Atan2(to.X - from.X, to.Y - from.Y) + MathConstants.Pi / 2;
        float s = (float)global::System.Math.Sin(angle) * width;
        float c = (float)global::System.Math.Cos(angle) * width;
        for (int side = 0; side < 2; side++)
        {
            Vector from1 = from;
            Vector to1 = to;
            from1.X += s;
            from1.Y += c;
            to1.X += s;
            to1.Y += c;

            glColor4ub(center.r, center.g, center.b, center.a);
            if (textured)
            {
                glTexCoord2f(0.5f, 0.0f);
            }
            glVertex3fv(from);
            glColor4ub(edge.r, edge.g, edge.b, edge.a);
            if (textured)
            {
                glTexCoord2f(1.0f, 0.0f);
            }
            glVertex3fv(from1);
            glColor4ub(center.r, center.g, center.b, center.a);
            if (textured)
            {
                glTexCoord2f(0.5f, 1.0f);
            }
            glVertex3fv(to);
            if (textured)
            {
                glTexCoord2f(0.5f, 1.0f);
            }
            glVertex3fv(to);
            glColor4ub(edge.r, edge.g, edge.b, edge.a);
            if (textured)
            {
                glTexCoord2f(1.0f, 1.0f);
            }
            glVertex3fv(to1);
            if (textured)
            {
                glTexCoord2f(1.0f, 0.0f);
            }
            glVertex3fv(from1);

            s = -s;
            c = -c;
        }
    }

    internal static bool SelectMesh(ref uint buffer, ref uint vertexStart, bool rebuilt, NavMapColorVertex[]? vertices, int vertexCount, ushort[]? indices, int indexCount, bool textured, ref uint start)
    {
        if (rebuilt || rpVertexBuffer!.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            if (buffer != 0)
            {
                rpVertexBuffer!.DestroyVertexBuffer(buffer);
                buffer = 0;
            }
            uint format = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse;
            if (textured)
            {
                format |= 1u << global::Liberty.Graphics.VertexFormat.TextureCountShift;
            }
            if (rpVertexBuffer.CreateVertexBuffer(format, (uint)vertexCount, 0, out buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }

            global::Liberty.Graphics.VertexBufferDescription desc = new();
            desc.Flags = global::Liberty.Graphics.VertexBufferDescription.ArrayOfStructures;
            desc.Positions = desc.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, 0) };
            desc.Positions = desc.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            desc.Positions = desc.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapColorVertex>() };
            desc.Colors = desc.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            desc.Colors = desc.Colors with { Size = sizeof(uint) };
            desc.Colors = desc.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapColorVertex>() };
            desc.Format = format;
            desc.VertexCount = vertexCount;
            vertexStart = 0;
            if (rpVertexBuffer.CopyVertices(buffer, ref vertexStart, desc, 0, (uint)vertexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
            if (rpVertexBuffer.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
        }
        start = 0;
        if (rpIndexBuffer!.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref start, indices, (uint)indexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        return rpIndexBuffer.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, vertexStart) == global::Liberty.Graphics.GraphicsResult.Ok;
    }

    internal static bool SelectMesh(ref uint buffer, ref uint vertexStart, bool rebuilt, NavMapVertex[]? vertices, int vertexCount, ushort[]? indices, int indexCount, bool textured, ref uint start)
    {
        if (rebuilt || rpVertexBuffer!.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            if (buffer != 0)
            {
                rpVertexBuffer!.DestroyVertexBuffer(buffer);
                buffer = 0;
            }
            uint format = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse;
            if (textured)
            {
                format |= 1u << global::Liberty.Graphics.VertexFormat.TextureCountShift;
            }
            if (rpVertexBuffer.CreateVertexBuffer(format, (uint)vertexCount, 0, out buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }

            global::Liberty.Graphics.VertexBufferDescription desc = new();
            desc.Flags = global::Liberty.Graphics.VertexBufferDescription.ArrayOfStructures;
            desc.Positions = desc.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, 0) };
            desc.Positions = desc.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            desc.Positions = desc.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            desc.Colors = desc.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            desc.Colors = desc.Colors with { Size = sizeof(uint) };
            desc.Colors = desc.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            desc.MapCoordinates[0] = desc.MapCoordinates[0] with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() + sizeof(uint))
            };
            desc.MapCoordinates[0] = desc.MapCoordinates[0] with { Size = 2 * sizeof(float) };
            desc.MapCoordinates[0] = desc.MapCoordinates[0] with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            desc.Format = format;
            desc.VertexCount = vertexCount;
            vertexStart = 0;
            if (rpVertexBuffer.CopyVertices(buffer, ref vertexStart, desc, 0, (uint)vertexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
            if (rpVertexBuffer.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
        }
        start = 0;
        if (rpIndexBuffer!.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref start, indices, (uint)indexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        return rpIndexBuffer.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, vertexStart) == global::Liberty.Graphics.GraphicsResult.Ok;
    }

    internal static bool FindDockingObject(Universe.ISystem? system, uint @base, ref Vector position)
    {
        Universe.ISystem.Object @object = new();
        uint count = system!.get_object_count();
        for (uint i = 0; i < count; i++)
        {
            if (system.get_object((int)i, @object) && @object.dockWith == @base)
            {
                position = @object.position;
                return true;
            }
        }
        return false;
    }

    internal static Vector GetBasePosition(uint @base, uint systemID)
    {
        Universe.ISystem? system = Universe.get_system(systemID);
        if (system != null)
        {
            Vector position = default;
            if (FindDockingObject(system, @base, ref position))
            {
                return position;
            }
            int infocard = 0;
            if (NN_Help_FindMissionSolar(@base, ref position, ref infocard))
            {
                return position;
            }
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    internal static bool IsNearOrigin(in Vector position)
    {
        return global::System.MathF.Abs(position.X) < 128.0f && global::System.MathF.Abs(position.Y) < 128.0f &&
            global::System.MathF.Abs(position.Z) < 128.0f;
    }

    internal static readonly Vector paneOffset = new(0.005f, 0.048f, 0.0f);

    internal static void RequestGroupPositions()
    {
        Globals.g_pServer!.RequestGroupPositions(clientID);
    }

    internal static float MarkerReach(float reach, bool panning, float zoom, float reachX, float moveReach, float moveDelta, float moveFade)
    {
        if (!panning)
        {
            return ZoomedReach(reach, zoom);
        }
        float from = ZoomedReach(reach, reachX / moveReach);
        float to = ZoomedReach(reach, reachX / (moveDelta + moveReach));
        return (to - from) * moveFade + from;
    }

    internal static bool IsPlayerSystem(NavMapObject? @object)
    {
        return Player_GetSystem() == @object!.system!.get_id();
    }

    internal static bool OnWaypointRoute(NavMapObject? @object)
    {
        if (IsPlayerSystem(@object))
        {
            return true;
        }
        int count = Player_GetWaypointCount();
        for (int i = 0; i < count; i++)
        {
            if (Player_GetWaypoint(i)!.system == @object!.system!.get_id())
            {
                return true;
            }
        }
        return false;
    }

    internal static void SetOverlayStates()
    {
        glDisable(GL_LIGHTING);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_CULL_FACE);
        glDisable(GL_TEXTURE_2D);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
    }

    internal static void SetOverlayTransform(in Matrix3 orientation, float depth)
    {
        glWorldTransform(null, new Transform(orientation, new Vector(0.0f, 0.0f, depth)));
    }

    internal static Transform GetZoneTransform(Universe.IZone? zone, float scale)
    {
        Transform transform = zone!.get_transform();
        transform.Translation.X *= scale;
        transform.Translation.Z *= scale;
        transform.Translation.Y = 0.0f;
        return transform;
    }

    internal static Vector CirclePoint(in Transform transform, float radius, float angle)
    {
        return transform * new Vector(global::System.MathF.Sin(angle) * radius, 0.0f, global::System.MathF.Cos(angle) * radius);
    }

    internal static Vector EdgePoint(Universe.IZone? zone, in Transform transform, float scale, float angle)
    {
        Vector direction = new(global::System.MathF.Sin(angle), 0.0f, global::System.MathF.Cos(angle));
        direction *= zone!.get_edge_distance(direction) * scale;
        return direction + transform.Translation;
    }

    internal static void BoxCorners(in Transform transform, Vector size, global::System.Span<Vector> points)
    {
        size *= 0.5f;
        points[0] = transform * size;
        points[1] = transform * new Vector(-size.X, size.Y, size.Z);
        points[2] = transform * new Vector(-size.X, size.Y, -size.Z);
        points[3] = transform * new Vector(size.X, size.Y, -size.Z);
    }

    internal static void CylinderCorners(in Transform transform, in Vector size, global::System.Span<Vector> points)
    {
        points[0] = transform * new Vector(size.X, size.Y, 0.0f);
        points[1] = transform * new Vector(-size.X, size.Y, 0.0f);
        points[2] = transform * new Vector(-size.X, -size.Y, 0.0f);
        points[3] = transform * new Vector(size.X, -size.Y, 0.0f);
    }

    internal static void ScatterPoint(ref Vector point)
    {
        int bits = FloatToInt(point.X);
        point.X += (float)(((bits & 0xFF) - 0x80) * 32);
        point.Y += (float)((((bits >> 8) & 0xFF) - 0x80) * 32);
    }

    public partial class NavMapObject
    {
        public void set_pulse_color(int value, int alpha)
        {
            float level = (byte)value * (1.0f / 255.0f);
            float opacity = (byte)alpha * (1.0f / 255.0f);
            switch (colorKind)
            {
                case 0:
                    model.color.r = 1.0f;
                    model.color.g = level;
                    model.color.b = level;
                    model.color.alpha = opacity;
                    break;
                case 1:
                    model.color.g = 1.0f;
                    model.color.r = level;
                    model.color.b = level;
                    model.color.alpha = opacity;
                    break;
                case 2:
                    model.color.b = 1.0f;
                    model.color.r = level;
                    model.color.g = level;
                    model.color.alpha = opacity;
                    break;
                case 3:
                    model.color.r = level;
                    model.color.g = 1.0f;
                    model.color.b = 1.0f;
                    model.color.alpha = opacity;
                    break;
                case 4:
                    model.set_color(new RGBA(0xFF, (byte)value, 0xFF, (byte)alpha));
                    break;
                case 5:
                    model.set_color(new RGBA(0xFF, 0xFF, (byte)value, (byte)alpha));
                    break;
                case 6:
                    model.set_color(new RGBA((byte)value, (byte)value, (byte)value, (byte)alpha));
                    break;
            }
        }
    }
}
