using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Files.Text;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetNavMap : WindowControl, Event.IHandler, IButtonMover
{
    public static bool BestPathFailed = false;

    public static bool ObjectivesChanged = false;

    private Object3D _systemViewMap = new();

    private Object3D _zoomedViewMap = new();

    private Object3D _universeMap = new();

    private Vector _labelPlace;

    private float _zoom;

    private List<NavMapObject?> _objects = [];

    private bool _opened;

    private Vector _mapCorner;

    private Vector _mapSize;

    private Vector _mapPixelCorner;

    private Vector _mapPixelSize;
    private Vector _mapFirstCorner;
    private Vector _mapThirdCorner;

    private Vector _pan;

    private bool _moving;

    private float _moveProgress;

    private float _moveTime;

    private float _moveDuration;

    private Vector _moveDelta;

    private Vector _moveStartPan;

    private float _moveStartReach;

    private int _nextView;

    private ObjectType _shownTypes;
    private NavMapObject? _playerMarker;

    private NavMapObject?[] _waypointMarks = new NavMapObject?[99];

    private NavMapObject?[] _objectiveMarks = new NavMapObject?[99];

    private int _view;

    private bool _dragging;

    private bool _dragged;
    private int _dragX;
    private int _dragY;

    private Universe.StarSystem? _shownSystem;

    private float _markerRadius;

    private float _routeMarkHalfRadius;
    private WindowControl? _universeButton;
    private WindowControl? _labelButton;
    private WindowControl? _setWaypointButton;
    private WindowControl? _bestPathButton;
    private WindowControl? _jumpToSystemButton;
    private WindowControl? _selectObjectButton;
    private WindowControl? _shipButton;
    private WindowControl? _closeButton;
    private List<NavMapJump?> _jumps = [];

    private Vector _mapModelPosition;

    private Vector _zoomedViewMapPosition;
    private bool _resourcesLoaded;

    private uint _cachedPositionBase;

    private Vector _cachedBasePosition;
    private List<NavMapLane> _lanes = [];
    private List<NavMapRing> _rings = [];
    private List<NavMapLabel> _labels = [];

    private Universe.StarSystem? _requestedSystem;

    private bool _layoutPending;

    private bool _drawn;
    private ShapeMap _shapes = new();

    private Object3D _groupMarker = new();
    private WindowControl? _systemTitle;
    private TextControl? _noBestPathText;

    private bool _fading;
    private WindowControl? _physicalButton;
    private WindowControl? _politicalButton;
    private WindowControl? _zoomInButton;
    private WindowControl? _zoomOutButton;
    private WindowControl? _infoButton;
    private WindowControl? _clearWaypointButton;
    private TextControl? _missionTitle;
    private RichTextWindow? _missionText;
    private WindowControl? _clearWaypointsButton;
    private WindowControl? _clearWaypointsText;
    private WindowControl? _abortButton;
    private WindowControl? _abortText;

    private Vector _popupSystemPoint;

    private Vector _popupWindowPoint;

    private float _zoomTargetAcross;

    private float _zoomTargetDown;
    private bool _popupOpen;

    private Object3D[] _digitModels = Arrays.New<Object3D>(10);
    private WindowControl? _abortYesButton;
    private WindowControl? _abortYesText;
    private WindowControl? _abortNoButton;
    private WindowControl? _abortNoText;
    private WindowControl? _popupBridge;
    private WireStaticControl?[] _rowFrames = new WireStaticControl?[3];
    private UIScroll? _rowScroll;
    private TextControl?[] _rowTexts = new TextControl?[3];

    private int _hoveredRow;

    private int _firstRowEntry;

    private WindowControl?[] _houseLabels = new WindowControl?[4];
    private WindowControl?[] _gridColumns = new WindowControl?[8];
    private WindowControl?[] _gridRows = new WindowControl?[8];
    private WindowControl? _patrolButton;
    private WindowControl? _missionButton;
    private WindowControl? _modeTitle;

    private List<uint> _objectiveZones = [];

    private Shape?[] _fieldShapes = new Shape?[9];

    private List<Universe.Zone?> _fieldZones = [];

    private int _cachedObjectiveHash;

    private Vector _cachedObjectivePosition;

    private uint _cachedObjectiveSystem;
    private float _blinkTime;

    private bool _blink;
    private WindowControl? _rightWindow;
    private WindowControl? _leftWindow;

    private bool _panelsShown;

    private float _unlitPickTime;

    private int _unlitSystemIndex;

    private bool _showObjectives;
    private Shape? _waypathShape;

    private Shape?[] _laneFrameShapes = new Shape?[16];
    private WindowControl? _legendButton;
    private WindowControl? _basesButton;

    private Object3D _legendModel = new();
    private TextControl?[] _legendLabels = new TextControl?[5];
    private WindowControl? _mineableButton;

    private WindowControl?[] _reputationButtons = new WindowControl?[3];

    private bool _markerHeld;

    private float _noBestPathTime;

    private float _groupRequestTime;

    private int _laneFrame;
    private float _laneTime;

    private int _listedWaypointCount;

    private EngineCamera _mapCamera = new();
    private NavMapVertex[]? _laneVertices;
    private ushort[]? _laneIndices;
    private int _laneVertexCount;
    private int _laneIndexCount;
    private uint _laneVertexStart;

    private Vector _lanePan;
    private float _laneZoom;
    private uint _laneSystem;
    private int _laneCount;
    private NavMapVertex[]? _fieldVertices;
    private ushort[]? _fieldIndices;
    private int _fieldVertexCount;

    private int[] _fieldBatchStart = new int[16];

    private int[] _fieldBatchIndexCount = new int[16];

    private int[] _fieldBatchTexture = new int[16];
    private int _fieldBatchCount;
    private int _fieldIndexCount;

    private float _fieldRecountTime;

    private int _shownFieldCount;
    private uint _fieldVertexStart;

    private Vector _fieldPan;
    private float _fieldZoom;
    private uint _fieldSystem;
    private NavMapColorVertex[]? _zoneShapeVertices;
    private ushort[]? _zoneShapeIndices;
    private int _zoneShapeVertexCount;
    private int _zoneShapeIndexCount;

    private Vector _zoneShapePan;
    private float _zoneShapeZoom;
    private uint _zoneShapeSystem;
    private int _zoneShapeFilter;
    private int _zoneShapeMode;

    private float _zoneShapeRecountTime;

    private int _shownZoneShapeCount;
    private uint _zoneShapeVertexStart;
    private TextControl? _briefingText;
    private WindowControl? _continueButton;
    private WindowControl? _continueText;

    private bool _isBriefingMap;

    private uint[] _hiddenSystems = new uint[4];

    private RichTextWindow? _infocard;
    private WindowControl? _closeInfocardButton;
    private WindowControl? _closeInfocardText;

    private int _previousMode;

    private float _navMapScale;

    private TextControl?[] _listNameTexts = new TextControl?[15];

    private TextControl?[] _listSystemTexts = new TextControl?[15];
    private UIScroll? _listScroll;

    private TextControl?[] _listHeaders = new TextControl?[2];

    private bool _listSortedByName;

    private List<NavMapEntry> _entries = [];

    private List<WString> _entryNames = [];

    private List<WString> _entrySystemNames = [];
    private bool _listBuilt;

    private int _firstListEntry;

    public ButtonMoverState ButtonMoverState { get; } = new();

    public NeuroNetNavMap()
    {
        _labelPlace = new Vector(0.0f, 0.0f, 0.0f);
        _zoom = 1.0f;
        _opened = false;
        _mapCorner = new Vector(-0.234f, -0.234f, 0.0f);
        _mapSize = new Vector(0.468f, 0.468f, 0.0f);
        _mapPixelCorner = new Vector(0.0f, 0.0f, 0.0f);
        _mapPixelSize = new Vector(1.0f, 1.0f, 0.0f);
        _pan = new Vector(0.0f, 0.0f, 0.0f);
        _moving = false;
        _moveProgress = 0.0f;
        _moveTime = 0.0f;
        _moveDuration = 0.0f;
        _moveDelta = new Vector(0.0f, 0.0f, 0.0f);
        _moveStartPan = new Vector(0.0f, 0.0f, 0.0f);
        _moveStartReach = 1.0f;
        _nextView = ViewUniverse;
        _shownTypes = (ObjectType.Solars & ~ObjectType.NonTargetable) | ObjectType.Capital | ObjectType.Asteroid;
        _playerMarker = null;
        _view = ViewSystem;
        _dragging = false;
        _dragged = false;
        _dragX = 0;
        _dragY = 0;
        _shownSystem = null;
        _markerRadius = 5000.0f;
        _routeMarkHalfRadius = 4500.0f;
        _mapModelPosition = new Vector(0.0f, 0.0f, MapDepth);
        _zoomedViewMapPosition = new Vector(0.0f, 0.0f, OverlayDepth);
        _resourcesLoaded = false;
        _cachedPositionBase = unchecked((uint)(-1));
        _requestedSystem = null;
        _layoutPending = false;
        _drawn = false;
        _fading = false;
        _popupSystemPoint = new Vector(0.0f, 0.0f, 0.0f);
        _popupWindowPoint = new Vector(0.0f, 0.0f, 0.0f);
        _zoomTargetAcross = 0.5f;
        _zoomTargetDown = 0.5f;
        _popupOpen = false;
        _hoveredRow = -1;
        _firstRowEntry = 0;
        _cachedObjectiveHash = 0;
        _cachedObjectiveSystem = 0;
        _blinkTime = 0.0f;
        _blink = false;
        _panelsShown = false;
        _unlitPickTime = 0.0f;
        _unlitSystemIndex = -1;
        _showObjectives = true;
        _markerHeld = false;
        _noBestPathTime = 0.0f;
        _groupRequestTime = 0.0f;
        _laneFrame = 0;
        _laneTime = 0.0f;
        _listedWaypointCount = -1;
        _laneVertexCount = 0;
        _laneIndexCount = 0;
        _laneVertexStart = 0;
        _lanePan = new Vector(0.0f, 0.0f, 0.0f);
        _laneZoom = -1.0f;
        _laneSystem = 0;
        _laneCount = 0;
        _fieldVertexCount = 0;
        _fieldBatchCount = 0;
        _fieldIndexCount = 0;
        _fieldRecountTime = RecountTime;
        _shownFieldCount = 0;
        _fieldVertexStart = 0;
        _fieldPan = new Vector(0.0f, 0.0f, 0.0f);
        _fieldZoom = -1.0f;
        _fieldSystem = 0;
        _zoneShapeVertexCount = 0;
        _zoneShapeIndexCount = 0;
        _zoneShapePan = new Vector(0.0f, 0.0f, 0.0f);
        _zoneShapeZoom = -1.0f;
        _zoneShapeSystem = 0;
        _zoneShapeFilter = -1;
        _zoneShapeMode = -1;
        _zoneShapeRecountTime = RecountTime;
        _shownZoneShapeCount = 0;
        _zoneShapeVertexStart = 0;
        _briefingText = null;
        _continueButton = null;
        _continueText = null;
        _isBriefingMap = false;
        _previousMode = ModePhysical;
        _navMapScale = 1.0f;
        _listSortedByName = true;
        _listBuilt = false;
        _firstListEntry = 0;

        global::System.Array.Clear(_waypointMarks);
        global::System.Array.Clear(_objectiveMarks);
        BestPathFailed = false;
        ObjectivesChanged = false;

        if (!GameMode.IsSinglePlayer())
        {
            ClientMain.Server!.RequestGroupPositions(Player.ClientId);
        }

        _laneVertices = new NavMapVertex[MaxLaneVertices];
        _laneIndices = new ushort[MaxLaneIndices];
        _fieldVertices = new NavMapVertex[MaxFieldVertices];
        _fieldIndices = new ushort[MaxFieldIndices];
        _zoneShapeVertices = new NavMapColorVertex[MaxZoneShapeVertices];
        _zoneShapeIndices = new ushort[MaxZoneShapeIndices];

        if (s_vertexBufferPipeline == null)
        {
            s_vertexBufferPipeline = RenderHost.Pipeline;
        }
        if (s_indexBufferPipeline == null)
        {
            s_indexBufferPipeline = RenderHost.Pipeline;
        }
        if (s_drawPipeline == null)
        {
            s_drawPipeline = RenderHost.Pipeline;
        }

        _hiddenSystems[0] = Universe.GetSystemId("St02");
        _hiddenSystems[1] = Universe.GetSystemId("St03");
        _hiddenSystems[2] = Universe.GetSystemId("St03b");
        _hiddenSystems[3] = Universe.GetSystemId("St02c");
    }

    protected override void Destruct()
    {
        _systemViewMap.Release();
        _zoomedViewMap.Release();
        _universeMap.Release();
        _groupMarker.Release();
        _legendModel.Release();
        foreach (Object3D digit in _digitModels)
        {
            digit.Release();
        }
        DeleteObjects();
        _shapes.Unload();

        if (s_vertexBufferPipeline != null)
        {
            if (s_fieldBuffer != 0)
            {
                s_vertexBufferPipeline.DestroyVertexBuffer(s_fieldBuffer);
                s_fieldBuffer = 0;
            }
            if (s_zoneShapeBuffer != 0)
            {
                s_vertexBufferPipeline.DestroyVertexBuffer(s_zoneShapeBuffer);
                s_zoneShapeBuffer = 0;
            }
            if (s_laneBuffer != 0)
            {
                s_vertexBufferPipeline.DestroyVertexBuffer(s_laneBuffer);
                s_laneBuffer = 0;
            }
            s_vertexBufferPipeline = null;
        }
        if (s_indexBufferPipeline != null)
        {
            s_indexBufferPipeline = null;
        }
        if (s_drawPipeline != null)
        {
            s_drawPipeline = null;
        }

        for (int systemIndex = 0; systemIndex < _entrySystemNames.Count; systemIndex++)
        {
            _entrySystemNames[systemIndex].Delete();
        }
        for (int nameIndex = 0; nameIndex < _entryNames.Count; nameIndex++)
        {
            _entryNames[nameIndex].Delete();
        }
        _legendModel.Delete();
        for (int digitIndex = _digitModels.Length - 1; digitIndex >= 0; digitIndex--)
        {
            _digitModels[digitIndex].Delete();
        }
        _groupMarker.Delete();
        _universeMap.Delete();
        _zoomedViewMap.Delete();
        _systemViewMap.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    private void DeleteObjects()
    {
        _jumps.Clear();
        foreach (NavMapObject? @object in _objects)
        {
            @object!.Delete();
        }
        _objects.Clear();
        global::System.Array.Clear(_waypointMarks);
        global::System.Array.Clear(_objectiveMarks);
    }

    private void RefreshVisit(NavMapObject? @object)
    {
        if (@object!.Id == 0)
        {
            return;
        }
        VisitFlags state = VisitFlags.None;
        Player.GetVisitedState(@object.Id, ref state);
        @object.Visit |= state;
        @object.Shown = (@object.Visit & VisitFlags.Seen) != 0;
    }

    private bool IsHidden(Universe.StarSystem? system)
    {
        if (system == null)
        {
            return true;
        }
        uint id = system.GetId();
        foreach (uint hidden in _hiddenSystems)
        {
            if (hidden == id)
            {
                return true;
            }
        }
        return false;
    }

    private void ShowSystemTitle()
    {
        if (IsHidden(_shownSystem))
        {
            _systemTitle!.ReplaceTextIds(IdsHiddenSystem);
            return;
        }
        string text = "";
        ResourceStrings.Load(_shownSystem!.GetName(), ref text, NeuroNet.BufferSize);
        text = text.ToUpperInvariant();
        _systemTitle!.ReplaceText(text);
    }

    private static float[] s_rowFrameY = new float[] { 0.181f, 0.046f, -0.089f };

    private static string?[] s_legendLabelNames = new string?[] { "NavMapHostileLabel", "NavMapFriendlyLabel", "NavMapNeutralLabel", "NavMapPlayerShipLabel", "NavMapMissionWaypointsLabel" };

    private static float[] s_legendLabelY = new float[] { 0.194f, 0.09f, 0.14f, -0.047f, -0.198f };

    private static uint[] s_legendLabelIds = new uint[] { 0x553, 0x555, 0x556, 0x557, 0x3AF };

    public override bool Setup(Window3D? parent, object? argument)
    {
        _isBriefingMap = MissionBriefing.IsOpeningMap();
        SetModel("Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp", null);
        _rightWindow = CreateStatic("NavMapRightWindow", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_right.cmp",
            new Vector(0.19f, -0.23f, -0.22f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        _leftWindow = CreateStatic("NavMapLeftWindow", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_left.cmp",
            new Vector(1.045f, -0.23f, -0.22f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        Size = new Vector(0.35f, 0.33f, 0.0f);

        Vector buttonSize = new(0.018f, 0.018f, 0.0f);
        _universeButton = CreateButtonControl("NavMapUniverseButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_universebutton.3db", null, "ui_select_item", null,
            new Vector(-0.26f, 0.295f, 0.0f), null, buttonSize, false, false, 0x219C, 0, 0);
        _labelButton = CreateButtonControl("NavMapLabelButton", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_labels.3db",
            null, "ui_select_item", null, new Vector(-0.214f, 0.295f, 0.0f), null, buttonSize, false, false,
            0x416, 0, 0);
        _closeButton = CreateButtonControl("NavMapCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(0.258f, 0.295f, 0.0f), null, buttonSize, false, false, (int)ResourceStrings.IdsClose, 0,
            0);
        if (_isBriefingMap)
        {
            _closeButton!.Hide();
            _briefingText = CreateText("MissionBriefingText", "MissionObjective", new Vector(-0.76f, 0.47f, 0.0f), null, 1.48f,
                0.06f, 0x627, 1, 0, true);
            _continueButton = CreateButton("NavMapContinueButton", "ui_select_item", new Vector(-0.004f, -0.443f, 0.0f),
                new Vector(0.153f, 0.036f, 0.0f), false, 0x326, 0, 0);
            _continueText = CreateText("NavMapContinueText", "ButtonText", new Vector(-0.76f, -0.418f, 0.0f), null, 1.51f,
                0.03f, 0x48E, 1, 0, true);
            ((Event.IHandler)this).Add(UserCommand.Cancel);
        }
        _shipButton = CreateButtonControl("NavMapShipButton", "Interface\\neuronet\\inventory\\gotoship.3db", null,
            "ui_select_item", null, new Vector(0.212f, 0.295f, 0.0f), null, buttonSize, false, false, 0x4DE, 0,
            0);
        _systemTitle = CreateText("NavMapSystemName", "SubHeader", new Vector(-0.274f, -0.252f, 0.0f), null, 0.549f, 0.06f,
            0, 1, 0, true);
        _noBestPathText = CreateText("NavMapNoBestPathText", "Normal", new Vector(-0.314f, -0.222f, 0.0f), null, 0.64f, 0.06f,
            0x573, 1, 0, true);
        SetTextColor(_noBestPathText, InterfaceColors.Yellow, true);
        _legendButton = CreateButtonControl("NavMapLegendFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legendtoggle.3db", null, "ui_filter_select", null,
            new Vector(0.092f, 0.295f, 0.0f), null, buttonSize, false, false, 0x54E, 0, 0);
        _basesButton = CreateButtonControl("NavMapBaseListFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_knownbases.3db", null, "ui_filter_select", null,
            new Vector(0.138f, 0.295f, 0.0f), null, buttonSize, false, false, 0x3C7, 0, 0);
        _physicalButton = CreateButtonControl("NavMapPhysicalFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_physical.3db", null, "ui_filter_select", null,
            new Vector(-0.092f, 0.295f, 0.0f), null, buttonSize, false, false, 0x4D3, 0, 0);
        _physicalButton!.SetSelected(true);
        _politicalButton = CreateButtonControl("NavMapPoliticalFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_political.3db", null, "ui_filter_select", null,
            new Vector(-0.046f, 0.295f, 0.0f), null, buttonSize, false, false, 0x4D4, 0, 0);
        _patrolButton = CreateButtonControl("NavMapPatrolFilter", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_patrol.3db",
            null, "ui_filter_select", null, new Vector(0.0f, 0.295f, 0.0f), null, buttonSize, false, false, 0x521, 0, 0);
        _mineableButton = CreateButtonControl("NavMapmineableFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_minablezonefilter.3db", null, "ui_filter_select", null,
            new Vector(0.046f, 0.295f, 0.0f), null, buttonSize, false, false, 0x54F, 0, 0);
        _missionButton = CreateButtonControl("NavMapMissionFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_missions.3db", null, "ui_filter_select", null,
            new Vector(-0.018f, 0.295f, 0.0f), null, buttonSize, false, false, 0x522, 0, 0);

        _reputationButtons[ReputationAll] = CreateButtonControl("NavMapAllFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_allzonefilter.3db", null, "ui_filter_select", null,
            new Vector(0.161f, 0.246f, 0.0f), null, buttonSize, false, false, 0x559, 0, 0);
        _reputationButtons[ReputationHostile] = CreateButtonControl("NavMapHostileFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_hostilezonefilter.3db", null, "ui_filter_select", null,
            new Vector(0.207f, 0.246f, 0.0f), null, buttonSize, false, false, 0x55A, 0, 0);
        _reputationButtons[ReputationFriendly] = CreateButtonControl("NavMapFriendlyFilter",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_friendlyzonefilter.3db", null, "ui_filter_select", null,
            new Vector(0.253f, 0.246f, 0.0f), null, buttonSize, false, false, 0x55B, 0, 0);
        SetHidden([_reputationButtons[0], _reputationButtons[1], _reputationButtons[2]], true);

        Vector popupSize = new(0.02f, 0.02f, 0.0f);
        Vector topRight = new(0.25f, 0.298f, 0.0f);
        Vector topLeft = new(-0.68f, 0.228f, 0.0f);
        _zoomInButton = CreateButtonControl("NavMapInZoom", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomin.cmp",
            null, "ui_select_item", null, topRight, null, popupSize, false, false, 0x4D5, 0, 0);
        ScaleModel(_zoomInButton, 1.7f);
        _zoomOutButton = CreateButtonControl("NavMapOutZoom", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomout.cmp",
            null, "ui_select_item", null, topRight, null, popupSize, false, false, 0x4D6, 0, 0);
        ScaleModel(_zoomOutButton, 1.7f);
        _setWaypointButton = CreateButtonControl("NavMapSetWaypointButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_addwaypoint.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, 0x4D7, 0, 0);
        ScaleModel(_setWaypointButton, 1.7f);
        _bestPathButton = CreateButtonControl("NavMapBestPathButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_shortestpath.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, 0x56E, 0, 0);
        ScaleModel(_bestPathButton, 1.7f);
        _jumpToSystemButton = CreateButtonControl("NavMapJumpGateButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_jumptosystem.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, 0x571, 0, 0);
        ScaleModel(_jumpToSystemButton, 1.7f);
        _selectObjectButton = CreateButtonControl("NavMapSelectObjectButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selectorhand.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, 0x572, 0, 0);
        ScaleModel(_selectObjectButton, 1.7f);
        _infoButton = CreateButtonControl("NavMapInfo", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_info.cmp", null,
            "ui_select_item", null, topRight, null, popupSize, false, false, 0x4D9, 0, 0);
        ScaleModel(_infoButton, 1.7f);
        _clearWaypointButton = CreateButtonControl("NavMapClearWaypointButton",
            "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_subtractwaypoint.cmp", null, "ui_select_item", null, topLeft,
            null, popupSize, false, false, 0x4D8, 0, 0);
        ScaleModel(_clearWaypointButton, 1.7f);

        _missionText = CreateRichText("NavMapInfoText", 0.27f, 0.33f, new Vector(PanelLeft + 0.93f, -0.06f, 0.0f), true);
        _missionText!.Visible = false;
        _infocard = CreateRichText("NavMapInfoCard", 0.43f, 0.41f, new Vector(0.4f, -0.02f, 0.0f), true);
        _infocard!.Visible = false;
        _missionTitle = CreateText("NavMapInfoTitle", "Normal", new Vector(PanelLeft + 0.36f, 0.256f, 0.0f), null, 0.32f,
            0.03f, 0, 1, 0, true);
        _clearWaypointsButton = CreateButton("NavMapClearAllWaypointsButton", "ui_select_item",
            new Vector(PanelRight - 0.516f, -0.237f, 0.0f), new Vector(0.146f, 0.026f, 0.0f), false, 0x327, 0, 0);
        _clearWaypointsText = CreateText("NavMapClearAllWaypointsText", "ButtonText",
            new Vector(PanelRight - 0.659f, -0.209f, 0.0f), null, 0.288f, 0.03f, 0x219D, 1, 0, true);
        _abortButton = CreateButton("NavMapAbortMissionButton", "ui_select_item", new Vector(PanelLeft + 0.53f, -0.23f, 0.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, 0x328, 0, 0);
        _abortText = CreateText("NavMapAbortMissionText", "ButtonText", new Vector(PanelLeft + 0.397f, -0.206f, 0.0f), null,
            0.266f, 0.03f, 0x4DA, 1, 0, true);
        SetHidden([_abortButton, _abortText], true);
        _abortYesButton = CreateButton("NavMapAbortYesButton", "ui_select_item", new Vector(PanelLeft + 0.447f, -0.23f, 0.0f),
            new Vector(0.067f, 0.026f, 0.0f), false, 0x329, 0, 0);
        _abortYesText = CreateText("NavMapAbortYesText", "ButtonText", new Vector(PanelLeft + 0.381f, -0.206f, 0.0f), null,
            0.132f, 0.03f, (int)ResourceStrings.IdsYes, 1, 0, true);
        _abortNoButton = CreateButton("NavMapAbortNoButton", "ui_select_item", new Vector(PanelLeft + 0.617f, -0.23f, 0.0f),
            new Vector(0.067f, 0.026f, 0.0f), false, 0x32A, 0, 0);
        _abortNoText = CreateText("NavMapAbortNoText", "ButtonText", new Vector(PanelLeft + 0.55f, -0.206f, 0.0f), null,
            0.132f, 0.03f, (int)ResourceStrings.IdsNo, 1, 0, true);
        SetHidden([_abortYesButton, _abortYesText, _abortNoButton, _abortNoText], true);

        _popupBridge = CreateStatic("NavMapOptionBridge", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selector.3db",
            new Vector(0.0f, 0.0f, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
        _popupBridge!.Hide();

        for (int rowIndex = 0; rowIndex < 3; rowIndex++)
        {
            string rowFrameName = $"NavMapMissionObjective{(rowIndex + 1)}";
            _rowFrames[rowIndex] = CreateWireStatic(rowFrameName, new Vector(PanelRight - 0.547f, s_rowFrameY[rowIndex], 0.0f), new Vector(0.146f, 0.068f, 0.0f),
                false, 0, 0);
        }
        _rowScroll = CreateScroll("NavMapMissionObjectiveScroll", new Vector(PanelRight + 0.3261f, -0.058f, 0.0f), 0.019f,
            0.285f, 0, 5, 3, false);
        for (int rowIndex = 0; rowIndex < 3; rowIndex++)
        {
            string rowTextName = $"NavMapMissionObjectiveText{(rowIndex + 1)}";
            _rowTexts[rowIndex] = CreateText(rowTextName, "NewsMission", new Vector(PanelRight - 0.686f, s_rowTextY[rowIndex], 0.0f), null, 0.285f,
                0.03f, 0, 0, 0, true);
            _rowTexts[rowIndex]!.Block!.SetWrap(true);
        }

        _houseLabels[0] = CreateText("NavMapLibertyLabel", "SubHeader", new Vector(-0.055f, -0.09f, 0.0f), null, 0.132f, 0.03f,
            0x4E1, 0, 0, true);
        _houseLabels[1] = CreateText("NavMapBretoniaLabel", "SubHeader", new Vector(-0.245f, -0.123f, 0.0f), null, 0.132f,
            0.03f, 0x4E2, 0, 0, true);
        _houseLabels[2] = CreateText("NavMapKusariLabel", "SubHeader", new Vector(0.005f, 0.121f, 0.0f), null, 0.132f, 0.03f,
            0x4E3, 0, 0, true);
        _houseLabels[3] = CreateText("NavMapRheinlandLabel", "SubHeader", new Vector(0.065f, -0.15f, 0.0f), null, 0.132f,
            0.03f, 0x4E4, 0, 0, true);
        SetHidden([_houseLabels[0], _houseLabels[1], _houseLabels[2], _houseLabels[3]], true);
        _modeTitle = CreateText("NavMapFilterTitle", "Normal", new Vector(-0.274f, 0.266f, 0.0f), null, 0.547f, 0.03f, 0,
            1, 0, true);

        string name;
        for (int columnIndex = 0; columnIndex < 8; columnIndex++)
        {
            name = $"NavMapGridLetter{((char)('A' + columnIndex))}";
            _gridColumns[columnIndex] = CreateText(name, "Normal", new Vector(columnIndex * 0.07f - 0.279f, -0.294f, 0.0f), null, 0.08f, 0.03f,
                (int)(FormattedStringIds.IdsGridLetters + (uint)columnIndex), 1, 0, true);
        }
        for (int rowIndex = 0; rowIndex < 8; rowIndex++)
        {
            name = $"NavMapGridNumber{(rowIndex + 1)}";
            _gridRows[rowIndex] = CreateText(name, "Normal", new Vector(-0.309f, 0.252f - rowIndex * 0.07f, 0.0f), null, 0.032f, 0.03f, (int)(IdsGridRow + (uint)rowIndex), 1, 0, true);
        }

        for (int labelIndex = 0; labelIndex < 5; labelIndex++)
        {
            _legendLabels[labelIndex] = CreateText(s_legendLabelNames[labelIndex], "Normal", new Vector(-0.159f, s_legendLabelY[labelIndex], 0.0f), null, 0.53f, 0.03f,
                (int)s_legendLabelIds[labelIndex], 0, 0, true);
            _legendLabels[labelIndex]!.Hide();
            SetTextColor(_legendLabels[labelIndex], InterfaceColors.LightBlue, true);
        }

        _closeInfocardButton = CreateButton("NavMapCloseInfocardButton", "ui_select_item", new Vector(0.0f, -0.254f, 0.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, 0x32B, 0, 0);
        _closeInfocardText = CreateText("NavMapCloseInfocardText", "ButtonText", new Vector(-0.133f, -0.229f, 0.0f), null,
            0.266f, 0.03f, 0x3A1, 1, 0, true);
        _closeInfocardButton!.Hide();
        _closeInfocardText!.Hide();

        for (int rowIndex = 0; rowIndex < 15; rowIndex++)
        {
            float rowY = 0.171f - rowIndex * 0.03f;
            name = $"NavMapBaseText{rowIndex}";
            _listNameTexts[rowIndex] = CreateText(name, "ItemName", new Vector(-0.259f, rowY, 0.0f), null, 0.39f, 0.03f, 0, 0, 0, true);
            name = $"NavMapBaseSystemText{rowIndex}";
            _listSystemTexts[rowIndex] = CreateText(name, "ItemName", new Vector(0.019f, rowY, 0.0f), null, 0.21f, 0.03f, 0, 0, 0, true);
        }
        _listScroll = CreateScroll("NavMapBaseListScroll", new Vector(0.829f, -0.058f, 0.0f), 0.019f, 0.406f, 0, 5, 3, false);
        _listHeaders[0] = CreateText("NavMapBaseTitleText", "SubHeader", new Vector(-0.261f, 0.219f, 0.0f), null, 0.279f,
            0.03f, 0x3CC, 0, 0, true);
        _listHeaders[1] = CreateText("NavMapSystemTitleText", "SubHeader", new Vector(0.016f, 0.219f, 0.0f), null, 0.219f,
            0.03f, 0x3CD, 0, 0, true);

        UpdateRouteButtons();
        ListRows();
        UpdateJumps();
        ClosePopup();
        ShowMission();
        ListRows();
        if (Player.GetObjectiveCount() > 0)
        {
            s_mapMode = ModeMissions;
        }
        else if (s_mapMode == ModeInfocard || s_mapMode == ModeBases)
        {
            s_mapMode = ModePhysical;
        }
        _labelButton!.SetSelected(s_labelsShown);
        SetMode(s_mapMode);
        SelectReputationFilter(s_reputationFilter);
        Hide();
        SetOffset(new Vector(0.624f, -0.23f, -0.22f));
        MoveTo(Transform.Translation);
        return base.Setup(parent, argument);
    }

    private void LoadResources()
    {
        if (_resourcesLoaded)
        {
            return;
        }
        _resourcesLoaded = true;

        _systemViewMap.Load("Interface\\NeuroNet\\NavMap\\NewNavMap\\zoomedmap_liberty.3db", null, true);
        _zoomedViewMap.Load("Interface\\NeuroNet\\NavMap\\NewNavMap\\zoomedmap_liberty.3db", null, true);
        _universeMap.Load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_prettymap.3db", null, true);

        EngineHost.Engine.SetPosition(_systemViewMap.Instance, _mapModelPosition);
        Transform mapTransform = EngineHost.Engine.GetTransform(_systemViewMap.Instance);
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                mapTransform.Orientation[row, column] *= 1.5f;
            }
        }
        EngineHost.Engine.SetTransform(_systemViewMap.Instance, mapTransform);
        EngineHost.Engine.UpdateInstance(_systemViewMap.Instance, 0, 0.0f);

        EngineHost.Engine.SetPosition(_zoomedViewMap.Instance, _mapModelPosition);
        EngineHost.Engine.UpdateInstance(_zoomedViewMap.Instance, 0, 0.0f);

        EngineHost.Engine.SetPosition(_universeMap.Instance, _mapModelPosition);
        mapTransform = EngineHost.Engine.GetTransform(_universeMap.Instance);
        mapTransform.Orientation[0, 0] *= 1.175f;
        mapTransform.Orientation[1, 1] *= 1.5f;
        EngineHost.Engine.SetTransform(_universeMap.Instance, mapTransform);
        EngineHost.Engine.UpdateInstance(_universeMap.Instance, 0, 0.0f);

        _shapes.Load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NavMapTextures.ini", global::Liberty.Files.FileSystems.DataFolder.Files);
        for (int shapeIndex = 0; shapeIndex < 9; shapeIndex++)
        {
            _fieldShapes[shapeIndex] = _shapes.FindShape(s_fieldShapeNames[shapeIndex]);
        }
        _waypathShape = _shapes.FindShape("nav_waypathtexture");
        for (int frameIndex = 0; frameIndex < 16; frameIndex++)
        {
            string name = $"TLRanimated_{(frameIndex + 1):D2}";
            _laneFrameShapes[frameIndex] = _shapes.FindShape(name);
        }
    }

    private void Open()
    {
        if (_opened)
        {
            return;
        }
        _opened = true;
        LoadResources();
        _pan = new Vector(0.0f, 0.0f, 0.0f);
        if (_view != ViewUniverse)
        {
            if (s_pendingSystem != 0)
            {
                _shownSystem = Universe.GetSystem(s_pendingSystem);
                s_pendingSystem = 0;
            }
            else
            {
                _shownSystem = Universe.GetSystem(Player.GetSystem());
            }
            _drawn = false;
            _layoutPending = true;
            ShowSystemTitle();
        }
        else
        {
            AddSystems();
        }

        _mapFirstCorner = _mapCorner;
        _mapThirdCorner = _mapCorner + _mapSize;
        SetHidden([_universeButton, _labelButton, _physicalButton, _politicalButton, _patrolButton, _missionButton,
            _mineableButton, _modeTitle, _legendButton, _basesButton, _reputationButtons[0], _reputationButtons[1],
            _reputationButtons[2]], true);
        Update();
    }

    private void AddPlayerMarker()
    {
        Vector position = default;
        float heading = 0.0f;
        GetPlayerPlace(ref position, ref heading);
        _playerMarker = AddObject(ObjectKindPlayer, 0, position, _markerRadius, "NNM_SM_INFO_POSITION", (int)IdsPlayerPosition, 0,
            heading, 0, 0);
        if (_playerMarker != null)
        {
            _playerMarker.Pulse = -1.0f;
            if (_view != ViewUniverse && _shownSystem!.GetId() != Player.GetSystem())
            {
                _playerMarker.Shown = false;
            }
        }

        for (int digitIndex = 0; digitIndex < 10; digitIndex++)
        {
            string file = $"Interface\\NeuroNet\\NavMap\\NewNavMap\\waypoint{digitIndex}.3db";
            _digitModels[digitIndex].Load(file, null, true);
            _digitModels[digitIndex].SetColor(InterfaceColors.Yellow);
            Transform digitTransform = EngineHost.Engine.GetTransform(_digitModels[digitIndex].Instance);
            digitTransform.Orientation.Scale(0.6f);
            EngineHost.Engine.SetTransform(_digitModels[digitIndex].Instance, digitTransform);
        }
    }

    private void AddSystems()
    {
        _navMapScale = 1.0f;
        for (Universe.StarSystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            float radius = GameRandom.Next(2000) + 3000;
            ref readonly Vector grid = ref system.GetPosition();
            Vector position = default;
            position.X = grid.X * (1.0f / 15.0f) * 200000.0f - 100000.0f;
            position.Y = 0.0f;
            position.Z = grid.Y * (1.0f / 15.0f) * 200000.0f - 100000.0f + 5000.0f;

            NavMapObject? @object = AddObject(ObjectKindSolar, ObjectType.Sun, position, radius, "NAV_star", (int)system.GetName(),
                (int)system.GetIdsInfo(), 0.0f, system.GetId(), system.GetVisit());
            if (@object == null)
            {
                continue;
            }
            @object.System = system;
            @object.ColorKind = GameRandom.Next(7);
            @object.Pulse = (GameRandom.Next(900) + 100) * 0.001f;
            @object.PulseSpeed = (GameRandom.Next(100) + 1) * 0.01f;
            @object.BaseRadius = radius;
            RefreshVisit(@object);
        }
        UpdateJumps();
    }

    private void AddSystemObjects()
    {
        _lanes.Clear();
        _rings.Clear();
        uint count = _shownSystem!.GetObjectCount();
        if (IsHidden(_shownSystem))
        {
            count = 0;
        }
        _navMapScale = _shownSystem.GetNavMapScale();

        Universe.StarSystem.SystemObject systemObject = new();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (!_shownSystem.GetObject((int)objectIndex, systemObject))
            {
                continue;
            }
            Archetype.Solar? solar = Archetype.GetSolar(systemObject.ArchetypeId);
            if (solar == null)
            {
                continue;
            }

            ObjectType type = solar.Type;
            if ((type & ObjectType.TradelaneRing) != 0)
            {
                NavMapRing ring = new();
                ring.Nickname = systemObject.Nickname;
                ring.Position = systemObject.Position;
                ring.NextRing = systemObject.NextRing;
                ring.PreviousRing = systemObject.PreviousRing;
                _rings.Add(ring);
                if (systemObject.PreviousRing.Length != 0 && systemObject.NextRing.Length != 0)
                {
                    type = ObjectType.None;
                }
            }
            if ((_shownTypes & type) == 0 || type == ObjectType.Asteroid)
            {
                continue;
            }

            ArchetypeClient.Solar cli = (ArchetypeClient.Solar)solar.ClientObject!;
            float angle = CenterAngle(type, systemObject.Position.X, systemObject.Position.Z);
            NavMapObject? mapObject = AddObject(ObjectKindSolar, type, systemObject.Position * _navMapScale, solar.SolarRadius,
                cli.ShapeName, (int)systemObject.IdsName, (int)systemObject.IdsInfo, angle, NicknameId.Create(systemObject.Nickname), systemObject.Visit);
            if (mapObject == null)
            {
                continue;
            }
            if ((type & ObjectType.Sun) != 0)
            {
                mapObject.Model.Color.Alpha = 0.99f;
            }
            if (systemObject.GotoSystem != 0)
            {
                mapObject.System = Universe.GetSystem(systemObject.GotoSystem);
            }
        }

        BuildLanes();
        if (IsHidden(_shownSystem))
        {
            _fieldZones.Clear();
        }
        else
        {
            CollectZones();
        }
        if (!HasVisitedSystem())
        {
            _lanes.Clear();
        }
    }

    private void BuildLanes()
    {
        int count = _rings.Count;
        for (int ringIndex = 0; ringIndex < count; ringIndex++)
        {
            NavMapRing ring = _rings[ringIndex];
            if (ring.PreviousRing.Length != 0 || ring.NextRing.Length == 0)
            {
                continue;
            }
            ring.Nickname = "";
            string next = ring.NextRing;
            Vector from = ring.Position;
            bool done = false;
            while (!done)
            {
                done = true;
                for (int otherIndex = 0; otherIndex < count; otherIndex++)
                {
                    NavMapRing other = _rings[otherIndex];
                    if (other.Nickname.Length == 0 || !string.Equals(next, other.Nickname, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    _lanes.Add(new NavMapLane { Start = from * _navMapScale, End = other.Position * _navMapScale });
                    other.Nickname = "";
                    from = other.Position;
                    if (other.NextRing.Length != 0)
                    {
                        next = other.NextRing;
                        done = false;
                    }
                    break;
                }
            }
        }
        _rings.Clear();
    }

    private void GetPlayerPlace(ref Vector position, ref float heading)
    {
        heading = 0.0f;
        if (_view == ViewUniverse)
        {
            position = new Vector(0.0f, 0.0f, 0.0f);
            for (Universe.StarSystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
            {
                if (system.GetId() == Player.GetSystem())
                {
                    ref readonly Vector grid = ref system.GetPosition();
                    position.X = grid.X * 13333.333f - 100000.0f;
                    position.Y = 0.0f;
                    position.Z = grid.Y * 13333.333f - 100000.0f + 5000.0f;
                    return;
                }
            }
            return;
        }

        position = Player.GetPosition();
        if (Player.IsDocked())
        {
            Universe.Base? @base = Universe.GetBase(Player.GetBase());
            if (@base != null)
            {
                position = GetBasePosition(@base.GetId(), Universe.GetSystem(Player.GetSystem()));
            }
        }
        else
        {
            ref Matrix3 orientation = ref Player.GetOrientation();
            float forwardX = orientation.M02;
            float forwardZ = orientation.M22;
            float length = global::System.MathF.Sqrt(forwardX * forwardX + forwardZ * forwardZ);
            heading = -SpaceMath.HeadingAngle(forwardX / length, forwardZ / length) * (180.0f / MathConstants.Pi);
            while (heading < 0.0f)
            {
                heading += 360.0f;
            }
            while (heading >= 360.0f)
            {
                heading -= 360.0f;
            }
        }
        position *= _navMapScale;
    }

    private Vector GetBasePosition(uint @base, Universe.StarSystem? system)
    {
        if (_cachedPositionBase == @base)
        {
            return _cachedBasePosition;
        }
        if (system != null)
        {
            if (FindDockingObject(system, @base, ref _cachedBasePosition))
            {
                _cachedPositionBase = @base;
                return _cachedBasePosition;
            }
            Vector position = default;
            int solarInfocard = 0;
            if (NeuroNetHelp.FindMissionSolar(@base, ref position, ref solarInfocard))
            {
                return position;
            }
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    private NavMapObject? AddObject(int kind, ObjectType type, in Vector position, float radius, string? model, int ids, int infocardIds, float angle, uint id, VisitFlags visit)
    {
        NavMapObject @object = new();
        @object.Kind = kind;
        @object.Type = type;
        @object.Position = position;
        @object.Radius = radius;
        @object.BaseRadius = radius;
        @object.Angle = angle;
        @object.Shown = true;
        @object.NameIds = ids;
        @object.InfocardIds = infocardIds;
        @object.ColorKind = 0;
        @object.WaypointNumber = 0;
        @object.System = null;
        @object.Id = id;
        @object.Visit = visit;
        if (!LoadSpaceObject(@object, model))
        {
            @object.Delete();
            return null;
        }
        _objects.Add(@object);
        return @object;
    }

    public override bool HitTest(in Vector mouse)
    {
        if (base.HitTest(mouse))
        {
            return true;
        }
        if (!_panelsShown)
        {
            return false;
        }
        Transform model = Transform.Identity;
        if (Object.IsValid())
        {
            model = EngineHost.Engine.GetTransform(Object.Instance);
        }
        WindowSize box = new(0.19f, 0.28f, 0.0f);
        Transform panel = model;
        panel.Translation += new Vector(0.54f, 0.0f, 0.0f);
        if (box.Hit(panel, mouse))
        {
            return true;
        }
        panel = model;
        panel.Translation -= new Vector(0.536f, 0.0f, 0.0f);
        return box.Hit(panel, mouse);
    }

    private bool GetMousePoint(ref Vector point)
    {
        float screenX = (float)Mouse.Position.X;
        float screenY = (float)Mouse.Position.Y;
        float pixelX = screenX - _mapPixelCorner.X;
        float pixelY = screenY - _mapPixelCorner.Y;
        if (!(pixelX >= 0.0f && pixelY >= 0.0f && pixelX < _mapPixelSize.X && pixelY < _mapPixelSize.Y))
        {
            return false;
        }

        Vector mouse = default;
        _mapCamera.ScreenToPoint(ref mouse, screenX, screenY);
        float depth = OverlayDepth / mouse.Z;
        mouse.X *= depth;
        mouse.Y *= depth;
        if (_view == ViewSystem || _view == ViewUniverse)
        {
            point.X = mouse.X / (_mapSize.X * 0.5f) * MapReach;
            point.Z = -(mouse.Y / (_mapSize.Y * 0.5f)) * MapReach;
            point.Y = 0.0f;
            return true;
        }
        if (_view == ViewZoomed)
        {
            float across = mouse.X / (_mapSize.X * 0.5f) * 0.5f + 0.5f;
            float down = -1.0f / (_mapSize.Y * 0.5f) * mouse.Y * 0.5f + 0.5f;
            Vector shown = _mapSize / _zoom;
            Vector offset = new(across * shown.X, down * shown.Y, 0.0f);
            offset -= shown * 0.5f;
            offset -= new Vector(_pan.X, -_pan.Y, 0.0f);
            offset += _mapSize * 0.5f;
            point.X = (offset.X / _mapSize.X * 2.0f - 1.0f) * MapReach;
            point.Z = (offset.Y / _mapSize.Y * 2.0f - 1.0f) * MapReach;
            point.Y = 0.0f;
            return true;
        }
        return false;
    }

    private bool GetMouseFraction(ref float across, ref float down)
    {
        float screenX = (float)Mouse.Position.X;
        float screenY = (float)Mouse.Position.Y;
        float pixelX = screenX - _mapPixelCorner.X;
        float pixelY = screenY - _mapPixelCorner.Y;
        if (!(pixelX >= 0.0f && pixelY >= 0.0f && pixelX < _mapPixelSize.X && pixelY < _mapPixelSize.Y))
        {
            return false;
        }

        Vector point = default;
        _mapCamera.ScreenToPoint(ref point, screenX, screenY);
        float depth = OverlayDepth / point.Z;
        point.X *= depth;
        point.Y *= depth;
        across = point.X / (_mapSize.X * 0.5f) * 0.5f + 0.5f;
        down = -(point.Y / (_mapSize.Y * 0.5f)) * 0.5f + 0.5f;
        return true;
    }

    private bool GetWindowPoint(ref Vector point)
    {
        float pixelX = Mouse.Position.X - _mapPixelCorner.X;
        float pixelY = Mouse.Position.Y - _mapPixelCorner.Y;
        if (!(pixelX >= 0.0f && pixelY >= 0.0f && pixelX < _mapPixelSize.X && pixelY < _mapPixelSize.Y))
        {
            return false;
        }

        Vector ray = MouseRay.PixelToWorld(WindowManager.Camera, Mouse.Position.X, Mouse.Position.Y);
        ray *= (Offset.Z + Transform.Translation.Z) / ray.Z;
        ray += new Vector(0.0025f, -0.001f, 0.0f);
        point = ray - GetPosition();
        point.Z = 0.0f;
        return true;
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(position);
        _labelPlace = new Vector(position.X + 0.2f, position.Y - 0.25f, position.Z);
    }

    public override void Draw()
    {
        WindowControl?[] panels =
        [
            _rightWindow, _leftWindow, _missionTitle, _missionText, _clearWaypointsButton, _clearWaypointsText, _abortButton,
            _abortText, _abortYesButton, _abortYesText, _abortNoButton, _abortNoText, _rowScroll
        ];
        foreach (WindowControl? window in panels)
        {
            if (window != null && window.Visible)
            {
                window.Draw();
            }
        }
        if (_isBriefingMap)
        {
            _briefingText!.Draw();
            _continueButton!.Draw();
            _continueText!.Draw();
        }
        for (int rowIndex = 0; rowIndex < 3; rowIndex++)
        {
            if (_rowFrames[rowIndex] != null && _rowFrames[rowIndex]!.Visible && rowIndex != _hoveredRow)
            {
                _rowFrames[rowIndex]!.Draw();
            }
            if (_rowTexts[rowIndex] != null && _rowTexts[rowIndex]!.Visible)
            {
                _rowTexts[rowIndex]!.Draw();
            }
        }
        for (int rowIndex = 0; rowIndex < 3; rowIndex++)
        {
            if (_rowFrames[rowIndex] != null && _rowFrames[rowIndex]!.Visible && rowIndex == _hoveredRow)
            {
                _rowFrames[rowIndex]!.Draw();
            }
        }
        WireControls.ShareSides(_rowFrames, 3);
        if (((IButtonMover)this).IsActive() || (!_panelsShown && _clearWaypointsButton!.Visible))
        {
            NeuroNet.FlushControls();
        }
        DrawModel();

        global::System.Span<int> viewport = stackalloc int[4];
        OpenGl.GetIntegerv(OpenGl.Viewport, viewport);
        int width = FloatToInt(_mapPixelSize.X);
        int height = FloatToInt(_mapPixelSize.Y);
        int top = FloatToInt(_mapPixelCorner.Y);
        int left = FloatToInt(_mapPixelCorner.X);
        if (top + height > DisplayManager.ScreenHeight)
        {
            height = DisplayManager.ScreenHeight - top;
        }
        if (left + width > DisplayManager.ScreenWidth)
        {
            width = DisplayManager.ScreenWidth - left;
        }
        if (top < 0)
        {
            top = 0;
        }
        if (left < 0)
        {
            left = 0;
        }
        OpenGl.SetViewport(left, DisplayManager.ScreenHeight - top - height, width, height);
        OpenGl.SetCamera(_mapCamera);

        if (s_mapMode != ModeInfocard && s_mapMode != ModeBases && s_mapMode != ModeLegend)
        {
            if (_view == ViewUniverse)
            {
                RenderHost.Renderer.RenderInstance(_mapCamera, _universeMap.Instance, 1.0f, MapRenderFlags, null, null);
            }
            if (_view == ViewSystem || (_nextView == ViewSystem && _view != ViewUniverse))
            {
                RenderHost.Renderer.RenderInstance(_mapCamera, _systemViewMap.Instance, 1.0f, MapRenderFlags, null, null);
            }
            if (_view == ViewZoomed || _nextView == ViewZoomed)
            {
                RenderHost.Renderer.RenderInstance(_mapCamera, _zoomedViewMap.Instance, 1.0f, MapRenderFlags, null, null);
            }
            if (_view == ViewUniverse)
            {
                DrawJumps();
            }
            else
            {
                DrawZoneShapes();
                DrawFields();
                DrawLanes();
            }
            DrawRoutes();
            if (ClientConfig.IsOptionOn(ConfigOption.Objects))
            {
                DrawObjects();
            }
            DrawGroup();
        }
        else
        {
            Transform saved = EngineHost.Engine.GetTransform(_systemViewMap.Instance);
            Transform full = Transform.Identity;
            full.Translation.Z = MapDepth;
            EngineHost.Engine.SetTransform(_systemViewMap.Instance, full);
            EngineHost.Engine.UpdateInstance(_systemViewMap.Instance, 0, 0.0f);
            RenderHost.Renderer.RenderInstance(_mapCamera, _systemViewMap.Instance, 1.0f, MapRenderFlags, null, null);
            EngineHost.Engine.SetTransform(_systemViewMap.Instance, saved);
            EngineHost.Engine.UpdateInstance(_systemViewMap.Instance, 0, 0.0f);
            if (s_mapMode == ModeLegend)
            {
                if (_legendModel.Instance == -1)
                {
                    _legendModel.Load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legend.3db", null, false);
                    EngineHost.Engine.SetPosition(_legendModel.Instance, _mapModelPosition);
                    Transform scaled = EngineHost.Engine.GetTransform(_legendModel.Instance);
                    scaled.Orientation[0, 0] *= 1.175f;
                    scaled.Orientation[1, 1] *= 1.5f;
                    EngineHost.Engine.SetTransform(_legendModel.Instance, scaled);
                    EngineHost.Engine.UpdateInstance(_legendModel.Instance, 0, 0.0f);
                }
                RenderHost.Renderer.RenderInstance(_mapCamera, _legendModel.Instance, 1.0f, MapRenderFlags, null, null);
            }
        }
        if (_fading)
        {
            _systemViewMap.SetColor(new Rgba(255, 255, 255, (byte)FloatToInt(_moveProgress * 255.0f)));
            RenderHost.Renderer.RenderInstance(_mapCamera, _systemViewMap.Instance, 1.0f, MapRenderFlags, null, null);
            _systemViewMap.SetColor(new Rgba(255, 255, 255, 255));
        }

        OpenGl.SetViewport(viewport[0], viewport[1], viewport[2], viewport[3]);
        OpenGl.SetCamera(WindowManager.Camera);
        if (_view != ViewUniverse && s_labelsShown)
        {
            DrawLabels();
        }
        if (_popupBridge!.Visible)
        {
            NeuroNet.FlushControls();
        }
        _drawn = true;

        WindowControl?[] controls =
        [
            _universeButton, _labelButton, _shipButton, _closeButton, _noBestPathText, _physicalButton, _legendButton,
            _basesButton, _politicalButton, _houseLabels[0], _houseLabels[1], _houseLabels[2], _houseLabels[3], _patrolButton,
            _missionButton, _mineableButton, _modeTitle, _reputationButtons[0], _reputationButtons[1], _reputationButtons[2],
            _zoomInButton, _zoomOutButton, _infoButton, _clearWaypointButton, _popupBridge, _setWaypointButton, _bestPathButton,
            _jumpToSystemButton, _selectObjectButton, _infocard, _closeInfocardButton, _closeInfocardText
        ];
        foreach (WindowControl? window in controls)
        {
            if (window!.Visible)
            {
                window.Draw();
            }
        }
        foreach (WindowControl? label in _gridColumns)
        {
            if (label != null && label.Visible)
            {
                label.Draw();
            }
        }
        foreach (WindowControl? label in _gridRows)
        {
            if (label != null && label.Visible)
            {
                label.Draw();
            }
        }

        if (s_mapMode == ModeBases)
        {
            Vector direction = MouseRay.PixelToWorld(WindowManager.Camera, Mouse.Position.X, Mouse.Position.Y);
            direction.Normalize();
            for (int rowIndex = 0; rowIndex < 15; rowIndex++)
            {
                if (_listNameTexts[rowIndex] == null || !_listNameTexts[rowIndex]!.Visible || _listSystemTexts[rowIndex] == null || !_listSystemTexts[rowIndex]!.Visible)
                {
                    continue;
                }
                Rgba color = InterfaceColors.LightBlue;
                if (_listNameTexts[rowIndex]!.HitTest(direction) || _listSystemTexts[rowIndex]!.HitTest(direction))
                {
                    color = InterfaceColors.Blink();
                }
                SetTextColor(_listNameTexts[rowIndex], color, true);
                SetTextColor(_listSystemTexts[rowIndex], color, true);
                _listNameTexts[rowIndex]!.Draw();
                _listSystemTexts[rowIndex]!.Draw();
            }
            if (_listScroll != null && _listScroll.Visible)
            {
                _listScroll.Draw();
            }
            for (int headerIndex = 0; headerIndex < 2; headerIndex++)
            {
                if (_listHeaders[headerIndex] == null || !_listHeaders[headerIndex]!.Visible)
                {
                    continue;
                }
                Rgba color = InterfaceColors.LightBlue;
                if (_listSortedByName == (headerIndex == 0))
                {
                    color = InterfaceColors.Yellow;
                }
                else if (_listHeaders[headerIndex]!.HitTest(direction))
                {
                    color = InterfaceColors.Blink();
                }
                SetTextColor(_listHeaders[headerIndex], color, true);
                _listHeaders[headerIndex]!.Draw();
            }
        }
        if (s_mapMode == ModeLegend)
        {
            foreach (TextControl? label in _legendLabels)
            {
                label!.Draw();
            }
        }
        else if (s_mapMode != ModeInfocard && s_mapMode != ModeBases && _systemTitle != null && _systemTitle.Visible)
        {
            _systemTitle.Draw();
        }
    }

    private void DrawObjects()
    {
        uint target = 0;
        if (!Player.IsDocked())
        {
            ClientGameObject? player = Space.GetPlayer();
            if (player != null)
            {
                SpaceObject? targeted = ((ClientShip)player).GetCommonShip()!.GetTarget();
                if (targeted != null)
                {
                    target = targeted.GetId();
                }
            }
        }

        foreach (NavMapObject? @object in _objects)
        {
            if (!@object!.Shown)
            {
                continue;
            }
            if (!_moving)
            {
                if (_view == ViewSystem)
                {
                    if (@object.Radius * _navMapScale < SmallestDrawnRadius)
                    {
                        continue;
                    }
                }
                else if (_view == ViewZoomed)
                {
                    Vector modelPosition = EngineHost.Engine.GetPosition(@object.Model.Instance);
                    float deltaX = modelPosition.X - _pan.X;
                    float deltaY = modelPosition.Y - _pan.Y;
                    if (deltaY * deltaY + deltaX * deltaX > 0.3f)
                    {
                        continue;
                    }
                }
            }
            if (_drawn && _blink && @object.Kind == ObjectKindPlayer)
            {
                continue;
            }
            if (_drawn && _blink && @object.Kind == ObjectKindSolar && @object.Id == target)
            {
                continue;
            }
            int number = @object.ColorKind;
            if (_drawn && @object.Kind == ObjectKindObjective && number == -1)
            {
                continue;
            }

            int instance = @object.Model.Instance;
            if (!_drawn || (@object.Kind != ObjectKindWaypoint && @object.Kind != ObjectKindObjective))
            {
                RenderHost.Renderer.RenderInstance(_mapCamera, instance, 1.0f, ObjectRenderFlags, null, null);
                continue;
            }

            if (number == 0)
            {
                Transform saved = EngineHost.Engine.GetTransform(instance);
                Transform scaled = saved;
                scaled.Orientation.Scale(0.4f);
                EngineHost.Engine.SetTransform(instance, scaled);
                EngineHost.Engine.UpdateInstance(instance, 0, 0.0f);
                RenderHost.Renderer.RenderInstance(_mapCamera, instance, 1.0f, ObjectRenderFlags, null, null);
                EngineHost.Engine.SetTransform(instance, saved);
                EngineHost.Engine.UpdateInstance(instance, 0, 0.0f);
                continue;
            }

            RenderHost.Renderer.RenderInstance(_mapCamera, instance, 1.0f, ObjectRenderFlags, null, null);
            Vector position = EngineHost.Engine.GetPosition(instance);
            if (number < 10)
            {
                int digit = _digitModels[number].Instance;
                EngineHost.Engine.SetPosition(digit, position);
                EngineHost.Engine.UpdateInstance(digit, 0, 0.0f);
                RenderHost.Renderer.RenderInstance(_mapCamera, digit, 1.0f, ObjectRenderFlags, null, null);
            }
            else
            {
                int tens = _digitModels[number / 10].Instance;
                EngineHost.Engine.SetPosition(tens, new Vector(position.X - DigitOffset, position.Y, position.Z));
                EngineHost.Engine.UpdateInstance(tens, 0, 0.0f);
                RenderHost.Renderer.RenderInstance(_mapCamera, tens, 1.0f, ObjectRenderFlags, null, null);
                int ones = _digitModels[number % 10].Instance;
                EngineHost.Engine.SetPosition(ones, new Vector(position.X + DigitOffset, position.Y, position.Z));
                EngineHost.Engine.UpdateInstance(ones, 0, 0.0f);
                RenderHost.Renderer.RenderInstance(_mapCamera, ones, 1.0f, ObjectRenderFlags, null, null);
            }
        }
    }

    public override void Update()
    {
        base.Update();
        ((IButtonMover)this).UpdateMoves();
        UpdatePanels();

        bool shown = _shownSystem!.GetId() != Player.GetSystem() || _view == ViewUniverse;
        if (_moving)
        {
            shown = false;
        }
        if (shown != _shipButton!.Visible)
        {
            _shipButton.SetShown(shown);
        }

        if (_popupOpen)
        {
            Vector place = default;
            if (GetWindowPoint(ref place))
            {
                place -= _popupWindowPoint;
                if (place.X * place.X + place.Y * place.Y > 0.005f)
                {
                    _popupOpen = false;
                    ClosePopup();
                }
            }
        }

        _mapFirstCorner = _mapCorner;
        _mapThirdCorner = _mapCorner + _mapSize;

        if (_layoutPending && _drawn)
        {
            _layoutPending = false;
            AddSystemObjects();
            AddPlayerMarker();
            PlaceObjects();
            if (s_hasPendingPosition)
            {
                s_hasPendingPosition = false;
                s_pendingPosition *= _navMapScale;
                _zoomTargetAcross = (s_pendingPosition.X + MapReach) / (MapReach + MapReach);
                _zoomTargetDown = (s_pendingPosition.Z + MapReach) / (MapReach + MapReach);
                BeginPan();
            }
        }

        if (!_moving && _requestedSystem != null)
        {
            if (_requestedSystem == _shownSystem && (_view == ViewZoomed || _view == ViewSystem))
            {
                _requestedSystem = null;
            }
            else if (_view == ViewSystem || _view == ViewZoomed)
            {
                SetMode(ModePhysical);
                _shownSystem = _requestedSystem;
                ShowSystemTitle();
                _zoom = 1.0f;
                _fading = false;
                _moving = false;
                ToSystemView();
                _nextView = _view;
            }
            else
            {
                foreach (NavMapObject? @object in _objects)
                {
                    if (@object!.System == _requestedSystem)
                    {
                        _shownSystem = @object.System;
                        BeginFade(ViewSystem);
                        InterfaceSound.PlayOrRestart(InterfaceSound.NavMapFade);
                        break;
                    }
                }
            }
        }

        bool moved = false;
        float deltaTime = (float)FrameTiming.GetDelta();

        if (!Liberty.Client.Screens.ToolTip.IsRequested() && s_mapMode != ModeLegend && s_mapMode != ModeInfocard && s_mapMode != ModeBases)
        {
            Vector point = default;
            if (GetMousePoint(ref point))
            {
                NavMapObject? @object = FindObject(point, false);
                if (@object != null)
                {
                    using ToolTipInfo tip = new();
                    tip.TextId = (uint)@object.NameIds;
                    tip.Id = ToolTipObjectId(@object);
                    if (tip.TextId != 0)
                    {
                        RequestTip(tip);
                    }
                }
                else if (_view != ViewUniverse)
                {
                    int reputation = FindGroupMember(point);
                    if (reputation != -1)
                    {
                        uint affiliation = 0;
                        if (Reputation.Vibe.GetAffiliation(reputation, ref affiliation, false) != 0 ||
                            affiliation == unchecked((uint)(-1)))
                        {
                            FormattedText first = new();
                            FormattedText last = new();
                            string? name = null;
                            if (Reputation.Vibe.GetName(reputation, first, last, ref name) == 0)
                            {
                                using ToolTipInfo tip = new();
                                tip.Text.Assign(name);
                                tip.Id = reputation + 1;
                                RequestTip(tip);
                            }
                        }
                    }
                    else
                    {
                        Universe.Zone? zone = FindZone(_shownSystem, point / _navMapScale, true, false);
                        if (zone != null)
                        {
                            using ToolTipInfo tip = new();
                            tip.TextId = zone.GetName();
                            tip.Id = ToolTipObjectId(zone);
                            if (tip.TextId != 0)
                            {
                                RequestTip(tip);
                            }
                        }
                    }
                }
            }
        }

        if (_dragging)
        {
            if (!_moving && (Mouse.Buttons & 1) != 0)
            {
                if (!_dragged && global::System.Math.Abs(_dragX - Mouse.Position.X) + global::System.Math.Abs(_dragY - Mouse.Position.Y) > 4)
                {
                    _dragged = true;
                }
            }
            else
            {
                _dragging = false;
                _dragged = false;
            }
            if (_dragged)
            {
                int deltaX = Mouse.Position.X - _dragX;
                int deltaY = _dragY - Mouse.Position.Y;
                Vector move = new(deltaX * 2.0f / _mapPixelSize.X, deltaY * 2.0f / _mapPixelSize.Y, 0.0f);
                _pan += move * (_mapSize.X / (_zoom + _zoom));
                Vector half = _mapSize * 0.5f;
                if (_pan.X < -half.X)
                {
                    _pan.X = -half.X;
                }
                else if (_pan.X > half.X)
                {
                    _pan.X = half.X;
                }
                if (_pan.Y < -half.Y)
                {
                    _pan.Y = -half.Y;
                }
                else if (_pan.Y > half.Y)
                {
                    _pan.Y = half.Y;
                }
                PlaceZoomedMap(_view, 1.0f);
                _dragX = Mouse.Position.X;
                _dragY = Mouse.Position.Y;
                moved = true;
                PlaceGridLabels();
            }
        }

        Vector cornerPoint = new(s_paneOffset.X + _mapFirstCorner.X, s_paneOffset.Y + _mapThirdCorner.Y, -1.25f);
        WindowManager.Camera.PointToScreen(ref _mapPixelCorner.X, ref _mapPixelCorner.Y, ref _mapPixelCorner.Z, cornerPoint);
        _mapPixelCorner.X = global::System.MathF.Floor(_mapPixelCorner.X);
        _mapPixelCorner.Y = global::System.MathF.Floor(_mapPixelCorner.Y);
        cornerPoint.X = s_paneOffset.X + _mapThirdCorner.X;
        cornerPoint.Y = s_paneOffset.Y + _mapFirstCorner.Y;
        Vector end = default;
        WindowManager.Camera.PointToScreen(ref end.X, ref end.Y, ref end.Z, cornerPoint);
        end.X = global::System.MathF.Floor(end.X);
        end.Y = global::System.MathF.Floor(end.Y);
        _mapPixelSize = end - _mapPixelCorner;
        global::Liberty.Engine.Cameras.ViewPane pane = new(FloatToInt(_mapPixelCorner.X), FloatToInt(_mapPixelCorner.Y),
            FloatToInt(_mapPixelSize.X + _mapPixelCorner.X), FloatToInt(_mapPixelSize.Y + _mapPixelCorner.Y));
        _mapCamera.SetClip(WindowManager.Camera.NearClip, WindowManager.Camera.FarClip);
        _mapCamera.SetFovX(WindowManager.Camera.HalfFovX);
        _mapCamera.SetPane(pane);

        if (_view != ViewUniverse)
        {
            if (_playerMarker != null)
            {
                Vector position = default;
                float heading = 0.0f;
                GetPlayerPlace(ref position, ref heading);
                if (position.X != _playerMarker.Position.X || position.Y != _playerMarker.Position.Y ||
                    position.Z != _playerMarker.Position.Z || _playerMarker.Angle != heading)
                {
                    _playerMarker.Position = position;
                    _playerMarker.Angle = heading;
                    moved = true;
                }
            }
            if (UpdateRouteMarks())
            {
                moved = true;
            }
        }
        else
        {
            UpdatePulse();
            moved = true;
        }

        _blinkTime += (float)FrameTiming.GetDelta();
        while (_blinkTime > 1.0f)
        {
            _blinkTime -= 1.0f;
            _blink = !_blink;
        }

        if (_moving)
        {
            _moveTime += deltaTime;
            if (_moveTime >= _moveDuration)
            {
                _moveTime = _moveDuration;
                _moving = false;
                if (_nextView == ViewUniverse)
                {
                    _fading = false;
                    if (_view == ViewUniverse)
                    {
                        SetViewTextColor(InterfaceColors.LightBlue, false);
                        ShowMission();
                    }
                    else
                    {
                        _zoom = 1.0f;
                        ToUniverseView();
                        BeginFade(ViewUniverse);
                    }
                    return;
                }
                if (_nextView == ViewSystem && _view != ViewZoomed)
                {
                    _fading = false;
                    if (_view == ViewSystem)
                    {
                        SetViewTextColor(InterfaceColors.LightBlue, false);
                        ShowMission();
                    }
                    else
                    {
                        ToSystemView();
                        ShowSystemTitle();
                        BeginFade(ViewSystem);
                    }
                    return;
                }
                _view = _nextView;
                _systemViewMap.SetColor(new Rgba(255, 255, 255, 255));
                _zoomedViewMap.SetColor(new Rgba(255, 255, 255, 255));
            }

            float easedProgress = 1.0f - (global::System.MathF.Cos(_moveTime / _moveDuration * MathConstants.Pi) + 1.0f) * 0.5f;
            _moveProgress = easedProgress;
            if (_fading)
            {
                if (_nextView == _view)
                {
                    _moveProgress = 1.0f - easedProgress;
                }
                Rgba color = InterfaceColors.LightBlue;
                color.A = (byte)FloatToInt((1.0f - _moveProgress) * color.A);
                SetViewTextColor(color, true);
            }
            else
            {
                _pan = _moveDelta * easedProgress;
                moved = true;
                _zoom = MapReach / (_moveStartReach + _pan.Z);
                _pan.Z = 0.0f;
                _pan += _moveStartPan;
                if (_nextView != ViewUniverse)
                {
                    if (_view == ViewZoomed)
                    {
                        PlaceZoomedMap(_view, 1.0f - easedProgress);
                        PlaceZoomedMap(_nextView, easedProgress);
                    }
                    else if (_view == ViewSystem)
                    {
                        PlaceZoomedMap(_nextView, easedProgress);
                        PlaceZoomedMap(_view, 1.0f);
                    }
                }
                PlaceGridLabels();
            }
        }

        if (BestPathFailed)
        {
            BestPathFailed = false;
            _noBestPathText!.Show();
            _noBestPathTime = 8.0f;
        }
        if (_noBestPathTime > 0.0f)
        {
            _noBestPathTime -= (float)FrameTiming.GetDelta();
            if (_noBestPathTime <= 0.0f)
            {
                _noBestPathText!.Hide();
                _noBestPathTime = 0.0f;
            }
        }

        _groupRequestTime += (float)FrameTiming.GetDelta();
        if (_groupRequestTime > 30.0f)
        {
            _groupRequestTime -= 30.0f;
            if (!GameMode.IsSinglePlayer())
            {
                RequestGroupPositions();
            }
        }

        if (moved)
        {
            PlaceObjects();
        }
    }

    private void SetViewTextColor(in Rgba color, bool used)
    {
        SetTextColor(_systemTitle, color, used);
        foreach (WindowControl? label in _houseLabels)
        {
            SetTextColor(label, color, used);
        }
        foreach (WindowControl? label in _gridColumns)
        {
            SetTextColor(label, color, used);
        }
        foreach (WindowControl? label in _gridRows)
        {
            SetTextColor(label, color, used);
        }
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
            case ControlNotification.Clicked:
                if (message == ControlNotification.ScrollChanged)
                {
                    if (sender == _rowScroll)
                    {
                        _firstRowEntry = value;
                        ListRows();
                        return true;
                    }
                    if (sender == _listScroll)
                    {
                        _firstListEntry = value;
                        ListEntries();
                        return true;
                    }
                }
                if (((IButtonMover)this).IsActive())
                {
                    return false;
                }
                return HandleClick(sender);
            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
                for (int rowIndex = 0; rowIndex < 3; rowIndex++)
                {
                    if (sender == _rowFrames[rowIndex])
                    {
                        if (message == ControlNotification.MouseEnter)
                        {
                            _hoveredRow = rowIndex;
                        }
                        else if (_hoveredRow == rowIndex)
                        {
                            _hoveredRow = -1;
                        }
                        return false;
                    }
                }
                return false;
        }
        return false;
    }

    private bool HandleClick(WindowControl? control)
    {
        if (control == _universeButton)
        {
            if (_moving)
            {
                return false;
            }
            BeginFade(ViewUniverse);
            InterfaceSound.PlayOrRestart(InterfaceSound.NavMapFade);
            return false;
        }
        if (control == _abortButton)
        {
            ShowAbortQuestion();
            return false;
        }
        if (control == _abortYesButton)
        {
            AbortMission();
            return false;
        }
        if (control == _abortNoButton)
        {
            SetHidden([_abortYesButton, _abortYesText, _abortNoButton, _abortNoText], true);
            ShowMission();
            return false;
        }
        if (control == _closeInfocardButton)
        {
            SetMode(_previousMode);
            return false;
        }
        if (control == _labelButton)
        {
            s_labelsShown = !s_labelsShown;
            _labelButton!.SetSelected(s_labelsShown);
            return false;
        }
        if (control == _infoButton)
        {
            NavMapObject? @object = FindObject(_popupSystemPoint, true);
            if (@object != null)
            {
                ShowInformation(@object);
            }
            else
            {
                ShowZoneInformation(_popupSystemPoint);
            }
            return true;
        }
        if (control == _setWaypointButton)
        {
            if (Player.HasMissionText())
            {
                return true;
            }
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            if (@object != null && @object.Kind != ObjectKindWaypoint && @object.Kind != ObjectKindObjective)
            {
                _popupSystemPoint = @object.Position;
            }
            Player.AddWaypoint(_popupSystemPoint / _navMapScale, _shownSystem!.GetId(), 0);
            InterfaceSound.PlayOrRestart(InterfaceSound.Waypoint);
            ClosePopup();
            if (_showObjectives)
            {
                _showObjectives = false;
                _firstRowEntry = 0;
            }
            UpdateRouteButtons();
            ListRows();
            UpdateJumps();
            return true;
        }
        if (control == _bestPathButton)
        {
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            uint target = 0;
            if (@object != null && @object.Kind != ObjectKindWaypoint && @object.Kind != ObjectKindObjective)
            {
                _popupSystemPoint = @object.Position;
                target = @object.Id;
            }
            float shownScale = _navMapScale;
            _navMapScale = 1.0f;
            Universe.StarSystem? system = Universe.GetSystem(Player.GetSystem());
            if (system != null)
            {
                _navMapScale = system.GetNavMapScale();
            }
            float playerScale = _navMapScale;
            Vector position = default;
            float heading = 0.0f;
            GetPlayerPlace(ref position, ref heading);
            _navMapScale = shownScale;
            Player.RequestBestPath(position * (1.0f / playerScale), _popupSystemPoint / _navMapScale, target, _shownSystem!.GetId());
            InterfaceSound.PlayOrRestart(InterfaceSound.Waypoint);
            ClosePopup();
            UpdateRouteButtons();
            ListRows();
            UpdateJumps();
            return true;
        }
        if (control == _clearWaypointButton)
        {
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            if (@object != null && @object.Kind == ObjectKindWaypoint)
            {
                int count = Player.GetWaypointCount();
                for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
                {
                    if (_waypointMarks[waypointIndex] == @object)
                    {
                        if (waypointIndex <= _firstRowEntry)
                        {
                            _firstRowEntry = 0;
                        }
                        Player.RemoveWaypoint(waypointIndex);
                        InterfaceSound.PlayOrRestart(InterfaceSound.Waypoint);
                        break;
                    }
                }
            }
            ClosePopup();
            if (Player.GetWaypointCount() == 0)
            {
                _showObjectives = true;
            }
            UpdateRouteButtons();
            ListRows();
            UpdateJumps();
            return true;
        }
        if (control == _clearWaypointsButton)
        {
            _showObjectives = true;
            Player.ClearWaypoints();
            UpdateRouteButtons();
            ListRows();
            UpdateJumps();
            return false;
        }
        if (control == _closeButton)
        {
            NeuroNet.CloseWindow();
            return true;
        }
        if (control == _continueButton)
        {
            MissionBriefing.SetDone();
            HandleCommand(WindowCommand.Hide, null, 0);
            return true;
        }
        if (control == _shipButton)
        {
            _requestedSystem = Universe.GetSystem(Player.GetSystem());
            return false;
        }
        if (control == _basesButton)
        {
            BuildList();
            ListEntries();
            SetMode(ModeBases);
            return false;
        }

        (WindowControl? Button, int Mode)[] modes =
        [
            (_legendButton, ModeLegend), (_physicalButton, ModePhysical), (_politicalButton, ModePolitical),
            (_patrolButton, ModePatrol), (_missionButton, ModeMissions), (_mineableButton, ModeMineable)
        ];
        foreach ((WindowControl? button, int mode) in modes)
        {
            if (control == button)
            {
                SetMode(mode);
                return false;
            }
        }
        for (int buttonIndex = 0; buttonIndex < 3; buttonIndex++)
        {
            if (control == _reputationButtons[buttonIndex])
            {
                SelectReputationFilter(buttonIndex);
                return false;
            }
        }

        if (control == _selectObjectButton)
        {
            ClosePopup();
            if (_view != ViewSystem && _view != ViewZoomed)
            {
                return false;
            }
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            if (@object == null)
            {
                return false;
            }
            if (@object.Kind == ObjectKindWaypoint)
            {
                if (@object.ColorKind == 1)
                {
                    HudContactList.ShowWaypoint(0);
                }
                return true;
            }
            if (@object.Kind == ObjectKindObjective)
            {
                if (@object.ColorKind == 1)
                {
                    HudContactList.ShowObjective(0);
                }
                return true;
            }
            ShipKeyCommand command = new();
            command.Event = UserCommand.SetTarget;
            command.SubTarget = SubObjectIds.None;
            command.Target = @object.Id;
            Space.HandleKeyCommand(command);
            return true;
        }
        if (control == _jumpToSystemButton)
        {
            ClosePopup();
            if (_view != ViewSystem && _view != ViewZoomed)
            {
                return false;
            }
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            if (@object == null)
            {
                return false;
            }
            if (@object.Kind == ObjectKindSolar && @object.System != null)
            {
                _requestedSystem = @object.System;
                return true;
            }
            if (@object.Kind == ObjectKindWaypoint)
            {
                PlayerWaypoint? waypoint = Player.GetWaypoint(@object.WaypointNumber - 1);
                if (waypoint != null && waypoint.ObjectId != 0)
                {
                    foreach (NavMapObject? waypointObject in _objects)
                    {
                        if (waypointObject!.Shown && waypointObject.Id == waypoint.ObjectId)
                        {
                            if (waypointObject.System != null)
                            {
                                _requestedSystem = waypointObject.System;
                            }
                            return true;
                        }
                    }
                }
            }
            if (@object.Kind != ObjectKindObjective)
            {
                return false;
            }
            NavMapObject? other = FindObject(_popupSystemPoint, true);
            if (other == null || other.Kind != ObjectKindSolar || other.System == null)
            {
                return false;
            }
            _requestedSystem = other.System;
            return true;
        }
        if (control == _zoomInButton || control == _zoomOutButton)
        {
            ClosePopup();
            switch (_view)
            {
                case ViewUniverse:
                    {
                        NavMapObject? @object = FindObject(_popupSystemPoint, false);
                        if (@object == null)
                        {
                            return true;
                        }
                        if (@object.Kind == ObjectKindSolar)
                        {
                            _shownSystem = @object.System;
                            BeginFade(ViewSystem);
                            InterfaceSound.PlayOrRestart(InterfaceSound.NavMapFade);
                        }
                        break;
                    }
                case ViewSystem:
                    BeginPan();
                    break;
                case ViewZoomed:
                    {
                        if (_dragged)
                        {
                            return true;
                        }
                        ClosePopup();
                        float reach = MapReach / _zoom;
                        _moveStartPan = _pan;
                        _moveStartReach = reach;
                        _moveDelta = -_pan;
                        _moveDelta.Z = MapReach - reach;
                        _moving = true;
                        _nextView = ViewSystem;
                        _moveTime = 0.0f;
                        _moveDuration = PanTime;
                        Liberty.Client.Screens.ToolTip.HideWindow();
                        InterfaceSound.PlayOrRestart(InterfaceSound.ZoomOut);
                        break;
                    }
            }
            return true;
        }
        if (control == _listHeaders[0] || control == _listHeaders[1])
        {
            SortList(control == _listHeaders[0]);
            ListEntries();
            return true;
        }
        for (int rowIndex = 0; rowIndex < 3; rowIndex++)
        {
            if (control != _rowFrames[rowIndex])
            {
                continue;
            }
            if (_showObjectives)
            {
                _requestedSystem = GetObjectiveSystem(_firstRowEntry + rowIndex);
                return true;
            }
            int index = _firstRowEntry + rowIndex;
            if (index >= 0 && index < Player.GetWaypointCount())
            {
                _requestedSystem = Universe.GetSystem(Player.GetWaypoint(index)!.SystemId);
            }
            return true;
        }
        for (int rowIndex = 0; rowIndex < 15; rowIndex++)
        {
            if (control != _listNameTexts[rowIndex] && control != _listSystemTexts[rowIndex])
            {
                continue;
            }
            NavMapEntry entry = _entries[_firstListEntry + rowIndex];
            SetMode(ModePhysical);
            _shownSystem = Universe.GetSystem(entry.SystemId);
            ShowSystemTitle();
            _zoom = 1.0f;
            _fading = false;
            _moving = false;
            ToSystemView();
            Vector position = entry.Position * _navMapScale;
            _zoomTargetAcross = (position.X + MapReach) / (MapReach + MapReach);
            _zoomTargetDown = (position.Z + MapReach) / (MapReach + MapReach);
            BeginPan();
            return true;
        }
        return false;
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Show)
        {
            if (Parent != null)
            {
                MoveTo(Parent.Transform.Translation);
            }
            Open();
            _moveTime = _moveDuration;
            Show();
            if (_view != ViewUniverse)
            {
                _universeButton!.Show();
                UpdateModeButtons(false);
                if (_objectiveZones.Count == 0 && s_mapMode == ModeMissions)
                {
                    SetMode(ModePhysical);
                }
                SetHidden([_houseLabels[0], _houseLabels[1], _houseLabels[2], _houseLabels[3]], true);
            }
            _noBestPathText!.Hide();
            return false;
        }
        if (command == WindowCommand.Hide)
        {
            Hide();
            WindowManager.SetParent(this, null);
            WindowManager.Destroy(this);
            return true;
        }
        return false;
    }

    public virtual bool Handle(int @event)
    {
        if (@event == UserCommand.Cancel && _isBriefingMap)
        {
            MissionBriefing.SetDone();
            HandleCommand(WindowCommand.Hide, null, 0);
            return true;
        }
        return false;
    }

    public override bool OnMouseButton(WindowEvent? @event)
    {
        if (@event!.Key != KeyMap.KeyButton0 && @event.Key != KeyMap.KeyButton1)
        {
            return false;
        }
        Liberty.Client.Screens.ToolTip.HideWindow();
        if (s_mapMode == ModeLegend || s_mapMode == ModeInfocard || s_mapMode == ModeBases)
        {
            return true;
        }
        float pixelX = Mouse.Position.X - _mapPixelCorner.X;
        float pixelY = Mouse.Position.Y - _mapPixelCorner.Y;
        if (!(pixelX >= 0.0f && pixelY >= 0.0f && pixelX < _mapPixelSize.X && pixelY < _mapPixelSize.Y))
        {
            return true;
        }

        if (@event.Type == WindowEvent.Pressed && _view == ViewZoomed)
        {
            _dragging = true;
            _dragged = false;
            _dragX = Mouse.Position.X;
            _dragY = Mouse.Position.Y;
        }

        if (@event.Type == WindowEvent.DoubleClicked)
        {
            Vector point = default;
            if (!GetMousePoint(ref point))
            {
                return true;
            }
            NavMapObject? @object = FindObject(point, false);
            if (@object != null)
            {
                if (@object.Kind == ObjectKindSolar)
                {
                    ShowInformation(@object);
                }
                return true;
            }
            ShowZoneInformation(point);
            return true;
        }

        if (@event.Type == WindowEvent.Released && !_dragged)
        {
            OpenPopup();
        }
        return true;
    }

    private void BeginFade(int next)
    {
        _fading = true;
        _moving = true;
        _nextView = next;
        _moveTime = 0.0f;
        _moveDuration = FadeTime;
    }

    private void BeginPan()
    {
        ClosePopup();
        Vector half = _mapSize * 0.5f;
        _moveDelta.X = half.X - _zoomTargetAcross * _mapSize.X;
        _moveDelta.Y = half.Y - (1.0f - _zoomTargetDown) * _mapSize.Y;
        _moveDelta.Z = 0.0f;
        _moveDelta -= _pan;
        _moveTime = 0.0f;
        _moving = true;
        _nextView = ViewZoomed;
        _moveDuration = PanTime;
        _moveStartPan = _pan;
        float reach = MapReach / _zoom;
        _moveDelta.Z = MapReach / ZoomedScale - reach;
        _moveStartReach = reach;
        InterfaceSound.PlayOrRestart(InterfaceSound.ZoomIn);
    }

    private void UpdateModeButtons(bool hidden)
    {
        SetHidden([_labelButton, _physicalButton, _politicalButton, _patrolButton, _mineableButton, _modeTitle, _legendButton,
            _basesButton], hidden);
        _missionButton!.SetShown(!(_objectiveZones.Count == 0 || hidden));
        bool filter = s_mapMode == ModePolitical || s_mapMode == ModePatrol;
        SetHidden([_reputationButtons[0], _reputationButtons[1], _reputationButtons[2]], !filter || hidden);
    }

    private void ToSystemView()
    {
        if (s_mapMode == ModeInfocard)
        {
            SetMode(_previousMode);
        }
        _view = ViewSystem;
        _cachedPositionBase = unchecked((uint)-1);
        DeleteObjects();
        AddSystemObjects();
        AddPlayerMarker();
        _universeButton!.Show();
        UpdateModeButtons(IsHidden(_shownSystem));
        SetHidden([_houseLabels[0], _houseLabels[1], _houseLabels[2], _houseLabels[3]], true);
        _pan = new Vector(0.0f, 0.0f, 0.0f);
        PlaceZoomedMap(_view, 1.0f);
        PlaceObjects();
        PlaceGridLabels();
        foreach (WindowControl? label in _gridColumns)
        {
            label!.Show();
        }
        foreach (WindowControl? label in _gridRows)
        {
            label!.Show();
        }
    }

    private void ToUniverseView()
    {
        _view = ViewUniverse;
        if (s_mapMode == ModeLegend || s_mapMode == ModeBases)
        {
            SetMode(ModePhysical);
        }
        else if (s_mapMode == ModeInfocard)
        {
            SetMode(_previousMode);
        }
        DeleteObjects();
        AddSystems();
        AddPlayerMarker();
        foreach (NavMapObject? @object in _objects)
        {
            if (_playerMarker != null && @object!.Kind == ObjectKindSolar && @object.System!.GetId() == Player.GetSystem())
            {
                _playerMarker.Position = @object.Position;
                break;
            }
        }
        SetHidden([_labelButton, _universeButton, _physicalButton, _politicalButton, _patrolButton, _missionButton,
            _mineableButton, _legendButton, _basesButton, _reputationButtons[0], _reputationButtons[1], _reputationButtons[2],
            _modeTitle], true);
        SetHidden([_houseLabels[0], _houseLabels[1], _houseLabels[2], _houseLabels[3]], false);
        _pan = new Vector(0.0f, 0.0f, 0.0f);
        PlaceObjects();
        foreach (WindowControl? label in _gridColumns)
        {
            label!.Hide();
        }
        foreach (WindowControl? label in _gridRows)
        {
            label!.Hide();
        }
        _systemTitle!.ReplaceTextIds(IdsUniverse);
    }

    private void SetMode(int mode)
    {
        bool list = mode == ModeBases;
        for (int rowIndex = 0; rowIndex < 15; rowIndex++)
        {
            _listNameTexts[rowIndex]!.SetClickable(list);
            _listSystemTexts[rowIndex]!.SetClickable(list);
        }
        _listHeaders[0]!.SetClickable(list);
        _listHeaders[1]!.SetClickable(list);

        WindowControl?[] modeButtons = new WindowControl?[]
        {
            _physicalButton, _politicalButton, _patrolButton, _legendButton, _basesButton, _mineableButton, _labelButton
        };
        if (s_mapMode == ModeInfocard || s_mapMode == ModeBases)
        {
            _infocard!.Hide();
            _closeInfocardButton!.Hide();
            _closeInfocardText!.Hide();
            if (_view == ViewUniverse)
            {
                SetHidden([_houseLabels[0], _houseLabels[1], _houseLabels[2], _houseLabels[3]], false);
            }
            else
            {
                foreach (WindowControl? button in modeButtons)
                {
                    button!.Show();
                }
                if (_objectiveZones.Count != 0)
                {
                    _missionButton!.Show();
                }
            }
        }

        s_mapMode = mode;
        _physicalButton!.SetSelected(s_mapMode == ModePhysical);
        _politicalButton!.SetSelected(s_mapMode == ModePolitical);
        _patrolButton!.SetSelected(s_mapMode == ModePatrol);
        _missionButton!.SetSelected(s_mapMode == ModeMissions);
        _legendButton!.SetSelected(s_mapMode == ModeLegend);
        _basesButton!.SetSelected(s_mapMode == ModeBases);
        _mineableButton!.SetSelected(s_mapMode == ModeMineable);
        bool filter = s_mapMode == ModePolitical || s_mapMode == ModePatrol;
        SetHidden([_reputationButtons[0], _reputationButtons[1], _reputationButtons[2]], !filter);
        if (s_mapMode == ModeInfocard)
        {
            foreach (WindowControl? button in modeButtons)
            {
                button!.Hide();
            }
            _missionButton.Hide();
        }
        _modeTitle!.ReplaceTextIds(s_modeTitles[s_mapMode]);
    }

    private void SelectReputationFilter(int filter)
    {
        s_reputationFilter = filter;
        for (int buttonIndex = 0; buttonIndex < 3; buttonIndex++)
        {
            _reputationButtons[buttonIndex]!.SetSelected(s_reputationFilter == buttonIndex);
        }
    }

    private void UpdateRouteButtons()
    {
        bool hide = Player.GetWaypointCount() == 0 || _showObjectives;
        SetHidden([_clearWaypointsButton, _clearWaypointsText], hide);
    }

    private void ClosePopup()
    {
        SetHidden([_zoomInButton, _zoomOutButton, _infoButton, _setWaypointButton, _bestPathButton, _jumpToSystemButton,
            _selectObjectButton, _clearWaypointButton, _popupBridge], true);
        _popupOpen = false;
    }

    private void OpenPopup()
    {
        if (_moving)
        {
            return;
        }
        Vector point = default;
        if (!GetMousePoint(ref point))
        {
            return;
        }
        Vector place = default;
        if (!GetWindowPoint(ref place))
        {
            return;
        }
        float across = 0.0f;
        float down = 0.0f;
        if (!GetMouseFraction(ref across, ref down))
        {
            return;
        }
        if ((s_mapMode == ModePolitical || s_mapMode == ModePatrol) && across > 0.81f && down < -0.0133f)
        {
            return;
        }

        Vector buttonPlace = place;
        buttonPlace.X -= 0.038f;
        _zoomInButton!.SetModelOffset(buttonPlace);
        _zoomOutButton!.SetModelOffset(buttonPlace);
        _jumpToSystemButton!.SetModelOffset(buttonPlace);
        buttonPlace = place;
        buttonPlace.X += 0.038f;
        _setWaypointButton!.SetModelOffset(buttonPlace);
        _selectObjectButton!.SetModelOffset(buttonPlace);
        buttonPlace = place;
        buttonPlace.Y += 0.038f;
        _infoButton!.SetModelOffset(buttonPlace);
        buttonPlace = place;
        buttonPlace.Y -= 0.038f;
        _clearWaypointButton!.SetModelOffset(buttonPlace);
        _bestPathButton!.SetModelOffset(buttonPlace);

        bool isEndWaypoint = false;
        bool waypoint = false;
        bool information = false;
        bool jumpable = false;
        NavMapObject? @object = FindObject(point, false);
        if (@object != null)
        {
            if (@object.Kind == ObjectKindWaypoint)
            {
                waypoint = true;
                int count = Player.GetWaypointCount();
                int last = -1;
                int first = 0x7FFFFFFF;
                for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
                {
                    int number = Player.GetWaypoint(waypointIndex)!.Number;
                    if (number > last)
                    {
                        last = number;
                    }
                    if (number < first)
                    {
                        first = number;
                    }
                }
                if (@object.ColorKind == last || @object.ColorKind == first)
                {
                    isEndWaypoint = true;
                }
                PlayerWaypoint? mark = Player.GetWaypoint(@object.WaypointNumber - 1);
                if (mark != null && mark.ObjectId != 0)
                {
                    foreach (NavMapObject? other in _objects)
                    {
                        if (other!.Shown && other.Id == mark.ObjectId)
                        {
                            if (other.System != null)
                            {
                                jumpable = true;
                            }
                            break;
                        }
                    }
                }
            }
            else if (@object.Kind == ObjectKindObjective)
            {
                NavMapObject? other = FindObject(point, true);
                if (other != null && _view != ViewUniverse && other.System != null)
                {
                    information = true;
                    jumpable = true;
                }
            }
            else if (@object.Kind == ObjectKindSolar)
            {
                information = true;
                if (_view != ViewUniverse && @object.System != null)
                {
                    jumpable = true;
                }
            }
            if (@object.Kind == ObjectKindWaypoint || @object.Kind == ObjectKindObjective)
            {
                NavMapObject? other = FindObject(point, true);
                if (other != null && other.Kind == ObjectKindSolar)
                {
                    information = true;
                }
            }
        }
        if (_view == ViewUniverse && !information)
        {
            return;
        }
        bool zone = false;
        if (!information && FindZone(_shownSystem, point / _navMapScale, false, true) != null)
        {
            information = true;
            zone = true;
        }

        _popupSystemPoint = point;
        _popupWindowPoint = place;
        _zoomTargetAcross = across;
        _zoomTargetDown = down;
        _popupOpen = true;
        _popupBridge!.Show();
        place += _popupBridge.HardpointTransform.Translation;
        _popupBridge.SetModelOffset(place);
        if (_view == ViewZoomed)
        {
            _zoomOutButton.SetShown(!jumpable);
        }
        else
        {
            _zoomInButton.SetShown(!jumpable);
        }

        bool full = Player.GetLastWaypointNumber() >= Player.MaxWaypoints;
        bool selectable = false;
        if (information || isEndWaypoint)
        {
            selectable = true;
            if (_view == ViewUniverse || Player.IsDocked())
            {
                selectable = false;
            }
            if (_shownSystem!.GetId() != Player.GetSystem())
            {
                selectable = false;
            }
            if (_view == ViewSystem && !isEndWaypoint && @object != null && _navMapScale * @object.Radius < 700.0f)
            {
                selectable = false;
            }
            if (isEndWaypoint && @object!.ColorKind != 1)
            {
                selectable = false;
            }
        }
        _clearWaypointButton.SetShown(isEndWaypoint && _view != ViewUniverse);
        _infoButton.SetShown(information);
        bool mission = Player.GetObjectiveCount() > 0 && Player.HasMissionText();
        if (zone)
        {
            selectable = false;
            information = false;
        }
        bool blocked = full || isEndWaypoint || _view == ViewUniverse || waypoint || mission;
        _setWaypointButton.SetShown(!(blocked || information));
        _bestPathButton.SetShown(!blocked);
        _jumpToSystemButton.SetShown(jumpable);
        _selectObjectButton.SetShown(selectable);
        InterfaceSound.PlayOrRestart(InterfaceSound.NavMapSubMenu);
    }

    private void ShowInformation(NavMapObject? @object)
    {
        RefreshVisit(@object);
        VisitFlags visit = VisitFlags.None;
        Player.GetVisitedState(@object!.Id, ref visit);
        visit |= @object.Visit;
        ShowInformationPanel((uint)@object.NameIds, (uint)@object.InfocardIds, visit, GetObjectBase(@object.Id));
    }

    private void ShowZoneInformation(in Vector point)
    {
        Universe.Zone? zone = FindZone(_shownSystem, point / _navMapScale, false, true);
        if (zone != null)
        {
            ShowInformationPanel(zone.GetName(), zone.GetIdsInfo(), GetZoneVisit(zone), 0);
        }
    }

    private void ShowInformationPanel(uint title, uint infocardIds, VisitFlags visit, uint @base)
    {
        if (title == 0 && infocardIds == 0)
        {
            return;
        }

        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Heading)));
        string text = "";
        if (title != 0)
        {
            ResourceStrings.Load(title, ref text, NeuroNet.BufferSize);
            text = text.ToUpperInvariant();
            text += "\n\n";
            RichText.Read(text, (uint)text.Length, list, false);
        }
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        text = "";
        if (infocardIds != 0)
        {
            RichText.ReadInfocard(infocardIds, list);
            InfocardMapEntry? entry = null;
            if (InfocardMap.Find((int)infocardIds, ref entry))
            {
                if (@base != 0)
                {
                    bool goods = (visit & VisitFlags.Commodities) != 0 && entry!.TradesGoods != 0;
                    bool equipment = (visit & VisitFlags.Equipment) != 0 && entry!.TradesEquipment != 0;
                    bool ships = (visit & VisitFlags.Ships) != 0 && entry!.TradesShips != 0;
                    NeuroNetHelp.AppendBaseTrade(list, @base, goods, equipment, ships);
                }
                if ((visit & VisitFlags.Infocard) != 0 && entry!.Infocard != 0)
                {
                    RichText.Read(RichText.Paragraph, (uint)RichText.Paragraph.Length, list, false);
                    RichText.ReadInfocard(entry.Infocard, list);
                }
            }
        }
        _infocard!.Show();
        _closeInfocardButton!.Show();
        _closeInfocardText!.Show();
        SetRichText(_infocard, list);
        _previousMode = s_mapMode;
        SetMode(ModeInfocard);
        SetHidden([_houseLabels[0], _houseLabels[1], _houseLabels[2], _houseLabels[3]], true);
        ClosePopup();
        list.Delete();
    }

    private uint GetObjectBase(uint id)
    {
        Universe.StarSystem.SystemObject systemObject = new();
        uint count = _shownSystem!.GetObjectCount();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (_shownSystem.GetObject((int)objectIndex, systemObject) && NicknameId.Create(systemObject.Nickname) == id)
            {
                return systemObject.BaseId;
            }
        }
        return 0;
    }

    private NavMapObject? FindObject(in Vector point, bool solarsOnly)
    {
        foreach (NavMapObject? @object in _objects)
        {
            if (solarsOnly && (@object!.Kind == ObjectKindWaypoint || @object.Kind == ObjectKindObjective))
            {
                continue;
            }
            if (!@object!.Shown)
            {
                continue;
            }
            float deltaX = point.X - @object.Position.X;
            float deltaZ = point.Z - @object.Position.Z;
            float distance = deltaX * deltaX + deltaZ * deltaZ;
            float reach = @object.Radius;
            if ((@object.Type & ObjectType.Sun) != 0)
            {
                reach *= 1.5f;
            }
            if (@object.Kind != ObjectKindPlayer && @object.Kind != ObjectKindWaypoint && @object.Kind != ObjectKindObjective)
            {
                reach *= _navMapScale;
            }
            else
            {
                reach = ZoomedReach(reach, _zoom);
            }
            reach *= 1.05f;
            if (distance <= reach * reach)
            {
                return @object;
            }
        }
        return null;
    }

    private int FindGroupMember(in Vector point)
    {
        if (GameMode.IsSinglePlayer())
        {
            return -1;
        }
        float reach = ZoomedReach(_markerRadius, _zoom) * 1.05f;
        float reachSquared = reach * reach;
        foreach (GroupPosition member in s_groupPositions)
        {
            if (member.System == _shownSystem!.GetId() &&
                (point - member.Position * _navMapScale).MagnitudeSquared() <= reachSquared)
            {
                return member.Reputation;
            }
        }
        return -1;
    }

    private void PlaceObjects()
    {
        MapFrame frame = GetFrame();
        foreach (NavMapObject? @object in _objects)
        {
            if ((@object!.Kind == ObjectKindSolar) && (_shownTypes & @object.Type) == 0)
            {
                continue;
            }

            if (@object.Kind == ObjectKindPlayer)
            {
                bool held = _markerHeld;
                _markerHeld = false;
                if (@object.Position.X > MapReach)
                {
                    @object.Position.X = MapReach;
                    _markerHeld = true;
                    @object.Angle = 0.0f;
                }
                if (@object.Position.X < -MapReach)
                {
                    @object.Position.X = -MapReach;
                    _markerHeld = true;
                    @object.Angle = 180.0f;
                }
                if (@object.Position.Z > MapReach)
                {
                    @object.Position.Z = MapReach;
                    _markerHeld = true;
                    @object.Angle = 270.0f;
                }
                if (@object.Position.Z < -MapReach)
                {
                    @object.Position.Z = -MapReach;
                    _markerHeld = true;
                    @object.Angle = 90.0f;
                }
                if (held != _markerHeld)
                {
                    @object.Model.Release();
                    LoadSpaceObject(@object, _markerHeld ? "NAV_offscreenarrow" : "NNM_SM_INFO_POSITION");
                }
            }
            else
            {
                if (@object.Position.X > MapReach)
                {
                    @object.Position.X = MapReach;
                }
                if (@object.Position.X < -MapReach)
                {
                    @object.Position.X = -MapReach;
                }
                if (@object.Position.Z > MapReach)
                {
                    @object.Position.Z = MapReach;
                }
                if (@object.Position.Z < -MapReach)
                {
                    @object.Position.Z = -MapReach;
                }
            }

            Vector place = ToMap(frame, @object.Position);
            place.Z = OverlayDepth;
            float size = @object.Radius;
            if (@object.Kind != ObjectKindPlayer && @object.Kind != ObjectKindWaypoint && @object.Kind != ObjectKindObjective)
            {
                size *= _navMapScale;
            }
            else
            {
                size = MarkerReach(size, _moving && !_fading, _zoom, MapReach, _moveStartReach, _moveDelta.Z, _moveProgress);
            }
            size = size / (MapReach + MapReach) * frame.Size.X;
            if ((@object.Type & ObjectType.Sun) != 0)
            {
                size *= 1.2f;
            }
            size *= 60.0f;
            Transform modelTransform = EngineHost.Engine.GetTransform(@object.Model.Instance);
            modelTransform.Orientation.SetZRotation(@object.Angle * (MathConstants.Pi / 180.0f));
            modelTransform.Orientation.Scale(size);
            EngineHost.Engine.SetTransform(@object.Model.Instance, modelTransform);
            EngineHost.Engine.SetPosition(@object.Model.Instance, place);
            EngineHost.Engine.UpdateInstance(@object.Model.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);

            RefreshVisit(@object);
        }
    }

    private void PlaceZoomedMap(int which, float alpha)
    {
        Object3D map = which == ViewZoomed ? _zoomedViewMap : _systemViewMap;
        Vector position = which == ViewZoomed ? _zoomedViewMapPosition : _mapModelPosition;
        float size = which == ViewZoomed ? _zoom * (1.0f / ZoomedScale) : _zoom * 1.5f;
        Transform mapTransform = EngineHost.Engine.GetTransform(map.Instance);
        mapTransform.Orientation.M00 = size;
        mapTransform.Orientation.M11 = size;
        position += new Vector(_pan.X * _zoom, _pan.Y * _zoom, 0.0f);
        mapTransform.Translation = position;
        EngineHost.Engine.SetTransform(map.Instance, mapTransform);
        map.SetColor(new Rgba(0xFF, 0xFF, 0xFF, (byte)FloatToInt(alpha * 255.0f)));
    }

    private bool UpdateRouteMarks()
    {
        bool changed = false;
        int count = Player.GetWaypointCount();
        for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
        {
            if (_waypointMarks[waypointIndex] == null)
            {
                NavMapObject? newMark = AddObject(ObjectKindWaypoint, 0, new Vector(0.0f, 0.0f, 0.0f), _routeMarkHalfRadius + _routeMarkHalfRadius,
                    "NAV_waypointdiamond", (int)IdsWaypointMark, 0, 0.0f, 0, 0);
                if (newMark == null)
                {
                    continue;
                }
                newMark.ColorKind = waypointIndex + 1;
                newMark.WaypointNumber = waypointIndex + 1;
                newMark.Shown = true;
                newMark.Model.SetColor(InterfaceColors.Waypoint);
                _waypointMarks[waypointIndex] = newMark;
            }
            NavMapObject? mark = _waypointMarks[waypointIndex];
            PlayerWaypoint? waypoint = Player.GetWaypoint(waypointIndex);
            if (waypoint == null || waypoint.SystemId != _shownSystem!.GetId())
            {
                mark!.Shown = false;
                continue;
            }
            int markNumber = waypoint.Number;
            if (waypointIndex > 0 && waypointIndex < count - 1)
            {
                markNumber = 0;
            }
            mark!.Shown = true;
            mark.WaypointNumber = waypoint.Number;
            Vector position = waypoint.Position * _navMapScale;
            if (mark.Position.X != position.X || mark.Position.Y != position.Y || mark.Position.Z != position.Z ||
                mark.ColorKind != markNumber)
            {
                mark.Position = position;
                mark.ColorKind = markNumber;
                changed = true;
            }
        }
        for (int markIndex = count; markIndex < Player.MaxWaypoints; markIndex++)
        {
            if (_waypointMarks[markIndex] != null)
            {
                _waypointMarks[markIndex]!.Shown = false;
            }
        }

        bool zonesChanged = false;
        count = global::System.Math.Min(Player.GetObjectiveCount(), Player.MaxWaypoints);
        int number = 1;
        for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            if (_objectiveMarks[objectiveIndex] == null)
            {
                NavMapObject? newMark = AddObject(ObjectKindObjective, 0, new Vector(0.0f, 0.0f, 0.0f), _routeMarkHalfRadius + _routeMarkHalfRadius,
                    "NAV_waypointdiamond", (int)IdsWaypointMark, 0, 0.0f, 0, 0);
                if (newMark == null)
                {
                    continue;
                }
                newMark.Shown = false;
                newMark.Model.SetColor(InterfaceColors.Waypoint);
                _objectiveMarks[objectiveIndex] = newMark;
                zonesChanged = true;
            }
            NavMapObject? mark = _objectiveMarks[objectiveIndex];
            MissionObjective? objective = Player.GetObjective(objectiveIndex);
            uint state = objective!.State & Player.ObjectiveStateMask;
            if (state == Player.ObjectiveStep)
            {
                mark!.ColorKind = number++;
            }
            else if (state == Player.ObjectiveHidden)
            {
                mark!.ColorKind = 0;
            }
            else
            {
                mark!.ColorKind = -1;
            }

            Vector position = default;
            uint system = 0;
            bool found = objective.GetLocation(ref position, ref system);
            if (!found)
            {
                found = GetObjectiveLocation(objectiveIndex, ref position, ref system);
            }
            if (!found || system != _shownSystem!.GetId())
            {
                mark.Shown = false;
                continue;
            }
            mark.Shown = true;
            Vector place = position * _navMapScale;
            if (mark.Position.X != place.X || mark.Position.Y != place.Y || mark.Position.Z != place.Z)
            {
                mark.Position = place;
                changed = true;
                zonesChanged = true;
            }
        }
        for (int markIndex = count; markIndex < Player.MaxWaypoints; markIndex++)
        {
            if (_objectiveMarks[markIndex] != null)
            {
                _objectiveMarks[markIndex]!.Shown = false;
            }
        }
        if (zonesChanged)
        {
            CollectObjectiveZones();
        }

        if (Player.GetWaypointCount() == 0 || !Player.HasMissionText())
        {
            if (Player.GetWaypointCount() != 0 && _showObjectives)
            {
                _showObjectives = false;
                ListRows();
            }
            else if (Player.HasMissionText() && !_showObjectives)
            {
                _showObjectives = true;
                ListRows();
            }
        }
        if (ObjectivesChanged)
        {
            ListRows();
            ShowMission();
        }
        if (_listedWaypointCount != Player.GetWaypointCount())
        {
            _listedWaypointCount = Player.GetWaypointCount();
            UpdateRouteButtons();
            ListRows();
            UpdateJumps();
        }
        return changed;
    }

    private void UpdatePulse()
    {
        float deltaTime = (float)FrameTiming.GetDelta();
        _unlitPickTime -= deltaTime;
        if (_unlitPickTime <= 0.0f)
        {
            _unlitPickTime += (uint)(GameRandom.Next(2000) + 100) * 0.001f;
            _unlitSystemIndex = GameRandom.Next(_objects.Count * 3);
        }
        int objectIndex = 0;
        foreach (NavMapObject? @object in _objects)
        {
            if (@object!.Shown && @object.Kind == ObjectKindSolar)
            {
                @object.Pulse += deltaTime * @object.PulseSpeed;
                while (@object.Pulse > 1.0f)
                {
                    @object.Pulse -= 1.0f;
                }
                float wave = @object.Pulse < 0.5f ? @object.Pulse : 1.0f - @object.Pulse;
                wave += wave;
                @object.Radius = 1000.0f * wave + @object.BaseRadius;
                int level = FloatToInt(wave * 64.0f);
                int alpha = level * 4;
                if (alpha > 255)
                {
                    alpha = 255;
                }
                int value = FloatToInt(level + 191.0f);
                if (_unlitSystemIndex != objectIndex)
                {
                    alpha = 255;
                }
                @object.SetPulseColor(value, alpha);
            }
            objectIndex++;
        }
    }

    private void UpdateJumps()
    {
        if (_view != ViewUniverse)
        {
            return;
        }
        _jumps.Clear();
        foreach (NavMapObject? @object in _objects)
        {
            if (!@object!.Shown || (@object.Type & ObjectType.Sun) == 0)
            {
                continue;
            }
            Universe.StarSystem? system = @object.System;
            int count = system!.GetConnectionCount();
            for (int connectionIndex = 0; connectionIndex < count; connectionIndex++)
            {
                Universe.StarSystem.Connection connection = new();
                system.GetConnection(connectionIndex, connection);
                VisitFlags state = VisitFlags.None;
                Player.GetVisitedState(connection.Gate, ref state);
                state |= connection.Visit;
                if ((state & VisitFlags.Seen) == 0)
                {
                    continue;
                }
                foreach (NavMapObject? destination in _objects)
                {
                    if (destination!.Shown && (destination.Type & ObjectType.Sun) != 0 && destination.System!.GetId() == connection.DestinationSystem)
                    {
                        AddJump(@object, destination);
                    }
                }
            }
        }
    }

    private bool OnObjectiveRoute(NavMapObject? @object)
    {
        if (IsPlayerSystem(@object))
        {
            return true;
        }
        int count = Player.GetObjectiveCount();
        for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            if (GetObjectiveSystem(objectiveIndex) == @object!.System)
            {
                return true;
            }
        }
        return false;
    }

    private void AddJump(NavMapObject? from, NavMapObject? destination)
    {
        foreach (NavMapJump? existing in _jumps)
        {
            if (existing!._from == from && existing._destination == destination)
            {
                return;
            }
            if (existing._from == destination && existing._destination == from)
            {
                return;
            }
        }
        NavMapJump jump = new();
        jump._from = from;
        jump._destination = destination;
        jump.Route = 0;
        if (OnObjectiveRoute(from) && OnObjectiveRoute(destination))
        {
            jump.Route = 2;
        }
        else if (OnWaypointRoute(from) && OnWaypointRoute(destination))
        {
            jump.Route = 1;
        }
        _jumps.Add(jump);
    }

    private Universe.StarSystem? GetObjectiveSystem(int objective)
    {
        for (FormattedText.Argument? textValue = Player.GetObjective(objective)!.Text.Arguments; textValue != null; textValue = textValue.Next)
        {
            switch (textValue.Type)
            {
                case 'B':
                {
                    uint @base = ValueId(textValue);
                    for (Universe.StarSystem? system = Universe.GetFirstSystem(); system != null;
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
                    return Universe.GetSystem(((FormattedText.NavigationMarker)textValue.Value!).System);
                case 'S':
                    return Universe.GetSystem(ValueId(textValue));
            }
        }
        return null;
    }

    private bool GetObjectiveLocation(int objective, ref Vector position, ref uint system)
    {
        int key = Player.GetObjectiveHash(objective);
        if (key == _cachedObjectiveHash)
        {
            position = _cachedObjectivePosition;
            system = _cachedObjectiveSystem;
            return true;
        }

        bool named = false;
        for (FormattedText.Argument? textValue = Player.GetObjective(objective)!.Text.Arguments; textValue != null; textValue = textValue.Next)
        {
            switch (textValue.Type)
            {
                case 'B':
                {
                    uint @base = ValueId(textValue);
                    Universe.StarSystem? candidate = named ? Universe.GetSystem(system) : null;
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
                    system = candidate.GetId();
                    _cachedObjectivePosition = position;
                    _cachedObjectiveSystem = system;
                    _cachedObjectiveHash = key;
                    return true;
                }
                case 'N':
                {
                    FormattedText.NavigationMarker marker = (FormattedText.NavigationMarker)textValue.Value!;
                    system = marker.System;
                    position = marker.Position;
                    _cachedObjectivePosition = marker.Position;
                    _cachedObjectiveSystem = system;
                    _cachedObjectiveHash = key;
                    return true;
                }
                case 'S':
                    named = true;
                    system = ValueId(textValue);
                    break;
            }
        }
        return false;
    }

    private void CollectObjectiveZones()
    {
        _zoneShapeRecountTime = RecountTime;
        _objectiveZones.Clear();
        int count = Player.GetObjectiveCount();
        for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            for (FormattedText.Argument? textValue = Player.GetObjective(objectiveIndex)!.Text.Arguments; textValue != null; textValue = textValue.Next)
            {
                if (textValue.Type == 'Z')
                {
                    _objectiveZones.Add(ValueId(textValue));
                }
            }
        }
        if (_view != ViewUniverse && !_moving)
        {
            bool none = _objectiveZones.Count == 0;
            _missionButton!.SetShown(!none);
            if (none && s_mapMode == ModeMissions)
            {
                SetMode(ModePhysical);
            }
        }
    }

    private void CollectZones()
    {
        _shownFieldCount = 0;
        _fieldRecountTime = RecountTime;
        _fieldZones.Clear();
        int texturedStart = 0;
        int texturedEnd = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            if (pass == 1)
            {
                texturedStart = _fieldZones.Count;
            }
            if (pass == 2)
            {
                texturedEnd = _fieldZones.Count;
            }
            foreach (Universe.StarSystem.ZoneEntry entry in _shownSystem!.GetZones()!)
            {
                Universe.Zone? zone = entry.Zone;
                ZoneProperties properties = zone!.GetProperties();
                if (pass == 0)
                {
                    if ((properties & ZoneProperties.Nebula) != 0 && (properties & ZoneProperties.Exclusion) == 0)
                    {
                        _fieldZones.Add(zone);
                    }
                }
                else if (pass == 1)
                {
                    if ((properties & (ZoneProperties.Nebula | ZoneProperties.Exclusion)) == 0 && (properties & ZoneProperties.Density) != 0)
                    {
                        _fieldZones.Add(zone);
                    }
                }
                else if ((properties & ZoneProperties.Exclusion) != 0)
                {
                    _fieldZones.Add(zone);
                }
            }
        }
        List<Universe.Zone?> textured = [.. _fieldZones.GetRange(texturedStart, texturedEnd - texturedStart)
            .OrderBy(zone => zone!.GetProperties() & ZoneProperties.Density)];
        for (int zoneIndex = 0; zoneIndex < textured.Count; zoneIndex++)
        {
            _fieldZones[texturedStart + zoneIndex] = textured[zoneIndex];
        }
    }

    private bool HasVisitedSystem()
    {
        Universe.StarSystem.SystemObject systemObject = new();
        uint count = _shownSystem!.GetObjectCount();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (!_shownSystem.GetObject((int)objectIndex, systemObject))
            {
                continue;
            }
            Archetype.Solar? solar = Archetype.GetSolar(systemObject.ArchetypeId);
            if (solar != null && (solar.Type & (ObjectType.TradelaneRing | ObjectType.Sun)) != 0)
            {
                continue;
            }
            VisitFlags state = VisitFlags.None;
            Player.GetVisitedState(NicknameId.Create(systemObject.Nickname), ref state);
            state |= systemObject.Visit;
            if ((state & VisitFlags.Seen) != 0)
            {
                return true;
            }
        }
        foreach (Universe.Zone? zone in _fieldZones)
        {
            if ((GetZoneVisit(zone) & VisitFlags.Seen) != 0)
            {
                return true;
            }
        }
        return false;
    }

    private void ShowMission()
    {
        string text = "";
        MissionObjectives? first = Player.GetObjectives();
        if (first == null)
        {
            SetHidden([_abortButton, _abortText], true);
            text = " ";
            _missionTitle!.ReplaceText(text);
            _missionText!.Visible = false;
            SetRichText(_missionText, text);
            return;
        }
        first.Title.Format(ref text, NeuroNet.BufferSize);
        _missionTitle!.ReplaceText(text);
        first.Text.Format(ref text, NeuroNet.BufferSize);
        _missionText!.Visible = true;
        SetRichText(_missionText, text);
        bool hide = true;
        MissionObjectives? mission = Player.GetObjectives();
        if (mission != null && mission.MissionType != 7 && mission.MissionType != 8)
        {
            hide = false;
        }
        SetHidden([_abortButton, _abortText], hide);
    }

    private void ShowAbortQuestion()
    {
        SetHidden([_abortButton, _abortText], true);
        MissionObjectives? first = Player.GetObjectives();
        if (first == null)
        {
            return;
        }
        string text = "";
        first.Title.Format(ref text, NeuroNet.BufferSize);
        text += "\n\n";
        string buffer = "";
        ResourceStrings.Load(GameMode.IsSinglePlayer() ? IdsAbortSingle : IdsAbortMulti, ref buffer,
            NeuroNet.BufferSize);
        text += buffer;
        _missionText!.Visible = true;
        SetRichText(_missionText, text);
        SetHidden([_abortYesButton, _abortYesText, _abortNoButton, _abortNoText], false);
    }

    private void AbortMission()
    {
        SetHidden([_abortYesButton, _abortYesText, _abortNoButton, _abortNoText], true);
        string text = "";
        SetRichText(_missionText, text);
        _missionText!.Visible = false;
        foreach (TextControl? row in _rowTexts)
        {
            row!.ReplaceText(text);
        }
        _rowScroll!.Active = false;

        MissionObjectives? mission = Player.GetObjectives();
        if (mission == null || mission.MissionType == 7 || mission.MissionType == 8)
        {
            return;
        }
        ClientMain.Server!.AbortMission(Player.ClientId);
        NeuroNetStoryStar.ClearObjectives();
        if (_isBriefingMap)
        {
            MissionBriefing.SetDone();
            HandleCommand(WindowCommand.Hide, null, 0);
        }
        else
        {
            NeuroNet.CloseWindow();
        }
    }

    private void ListRows()
    {
        ObjectivesChanged = false;
        string text = "";
        string buffer = "";
        int row = 0;
        int listed = 0;
        if (!_showObjectives)
        {
            listed = Player.GetWaypointCount();
            _rowScroll!.SetScrollRange(0, listed - 1);
            _rowScroll.Active = listed > 3;
            if (_firstRowEntry >= listed)
            {
                _firstRowEntry = 0;
            }
            for (int waypointIndex = _firstRowEntry; waypointIndex < listed && row < 3; waypointIndex++)
            {
                text = "";
                PlayerWaypoint? waypoint = Player.GetWaypoint(waypointIndex);
                if (waypoint != null)
                {
                    ResourceStrings.Load(IdsWaypointNumber, ref buffer, NeuroNet.BufferSize);
                    text = ResourceFormat.FormatWide(buffer, waypoint.Number);
                    string square = "";
                    GetGridSquare(waypoint.Position, ref square);
                    Universe.StarSystem? system = Universe.GetSystem(waypoint.SystemId);
                    if (system != null)
                    {
                        ResourceStrings.Load(IdsWaypointSystem, ref buffer, NeuroNet.BufferSize);
                        string name = "";
                        ResourceStrings.Load(system.GetName(), ref name, 256);
                        text += "\n" + ResourceFormat.FormatWide(buffer, name);
                    }
                    text += "\n" + square;
                }
                _rowTexts[row]!.ReplaceText(text);
                SetTextColor(_rowTexts[row], InterfaceColors.LightBlue, true);
                _rowTexts[row]!.Show();
                _rowFrames[row]!.Show();
                row++;
            }
            if (row >= 3)
            {
                return;
            }
        }
        else
        {
            int count = Player.GetObjectiveCount();
            int number = 1;
            for (int objectiveIndex = 0; objectiveIndex < count * 5; objectiveIndex++)
            {
                MissionObjective? objective = Player.GetObjective(objectiveIndex);
                if (objective == null)
                {
                    continue;
                }
                uint state = objective.State & Player.ObjectiveStateMask;
                if (state != Player.ObjectiveHidden)
                {
                    listed++;
                }
                if (objectiveIndex < _firstRowEntry)
                {
                    if (state == Player.ObjectiveStep)
                    {
                        number++;
                    }
                    continue;
                }
                if (state == Player.ObjectiveHidden || row >= 3)
                {
                    continue;
                }
                if (state == Player.ObjectiveStep)
                {
                    ResourceStrings.Load(IdsObjectiveStep, ref buffer, NeuroNet.BufferSize);
                    text = ResourceFormat.FormatWide(buffer, number++);
                }
                else
                {
                    ResourceStrings.Load(IdsObjective, ref text, NeuroNet.BufferSize);
                }
                objective.Text.Format(ref buffer, NeuroNet.BufferSize);
                text += buffer;
                _rowTexts[row]!.ReplaceText(text);
                _rowTexts[row]!.Show();
                _rowFrames[row]!.Show();
                row++;
            }
        }
        for (; row < 3; row++)
        {
            _rowTexts[row]!.Hide();
            _rowFrames[row]!.Hide();
        }
        if (_showObjectives)
        {
            _rowScroll!.SetScrollRange(0, listed - 1);
            _rowScroll.Active = listed > 3;
            if (_firstRowEntry >= listed)
            {
                _firstRowEntry = 0;
            }
        }
    }

    private void PlaceGridLabels()
    {
        float fromScale = 1.0f;
        float toScale = 1.0f;
        float progress = 0.0f;
        float fromX = 0.0f;
        float toX = 0.0f;
        float fromY = 0.0f;
        float toY = 0.0f;
        if (_moving)
        {
            progress = _moveProgress;
            if (_view == ViewZoomed)
            {
                fromX = 0.027f - _moveDelta.X;
                fromY = -0.0115f - _moveDelta.Y;
                fromScale = ZoomedScale;
            }
            else
            {
                toX = _moveDelta.X + 0.027f;
                toY = _moveDelta.Y - 0.0115f;
                fromX = 0.027f;
                fromY = -0.0115f;
                toScale = ZoomedScale;
            }
        }
        else if (_view == ViewZoomed)
        {
            fromX = _pan.X + 0.027f;
            fromY = _pan.Y - 0.0115f;
            fromScale = ZoomedScale;
            toScale = ZoomedScale;
        }

        for (int columnIndex = 0; columnIndex < 8; columnIndex++)
        {
            float step = columnIndex * 0.07f;
            float from = (fromX + step - 0.279f) * fromScale;
            float columnX = ((step + toX - 0.279f) * toScale - from) * progress + from;
            if (columnX > 0.23f || columnX < -0.31f)
            {
                _gridColumns[columnIndex]!.Hide();
            }
            else
            {
                _gridColumns[columnIndex]!.Show();
                Vector offset = new(columnX, -0.294f, 0.0f);
                _gridColumns[columnIndex]!.SetModelOffset(offset);
            }
        }
        for (int rowIndex = 0; rowIndex < 8; rowIndex++)
        {
            float step = 0.252f - rowIndex * 0.07f;
            float from = (fromY + step) * fromScale;
            float rowY = ((step + toY) * toScale - from) * progress + from;
            if (rowY > 0.274f || rowY < -0.257f)
            {
                _gridRows[rowIndex]!.Hide();
            }
            else
            {
                _gridRows[rowIndex]!.Show();
                Vector offset = new(-0.309f, rowY, 0.0f);
                _gridRows[rowIndex]!.SetModelOffset(offset);
            }
        }
    }

    private void UpdatePanels()
    {
        if (((IButtonMover)this).IsActive())
        {
            return;
        }
        bool shown = false;
        WindowControl?[] buttons = new WindowControl?[]
        {
            _clearWaypointsButton, _clearWaypointsText, _abortButton, _abortText, _abortYesButton, _abortYesText, _abortNoButton,
            _abortNoText
        };
        foreach (WindowControl? button in buttons)
        {
            if (button!.Visible)
            {
                shown = true;
                break;
            }
        }
        for (int rowIndex = 0; rowIndex < 3 && !shown; rowIndex++)
        {
            if ((_rowFrames[rowIndex] != null && _rowFrames[rowIndex]!.Visible) || (_rowTexts[rowIndex] != null && _rowTexts[rowIndex]!.Visible))
            {
                shown = true;
            }
        }
        if (!shown && _missionText!.Visible)
        {
            shown = true;
        }
        if (shown != _panelsShown)
        {
            SlidePanels(shown);
        }
    }

    public class PanelSlide
    {
        public WindowControl? Window;

        public Vector Out;

        public Vector Inside;
    }

    private void SlidePanels(bool shown)
    {
        if (shown == _panelsShown)
        {
            return;
        }
        InterfaceSound.PlayOrRestart(InterfaceSound.NavMapExpand);
        ((IButtonMover)this).Begin(0.4f);
        _panelsShown = shown;

        PanelSlide[] slides = new PanelSlide[]
        {
            new() { Window = _leftWindow, Out = new Vector(1.045f, -0.23f, -0.22f), Inside = new Vector(0.657f, -0.23f, -0.22f) },
            new() { Window = _rightWindow, Out = new Vector(0.19f, -0.23f, -0.22f), Inside = new Vector(0.585f, -0.23f, -0.22f) },
            new()
            {
                Window = _clearWaypointsButton, Out = new Vector(PanelRight - 0.516f, -0.237f, 0.0f),
                Inside = new Vector(-0.516f, -0.237f, 0.0f)
            },
            new()
            {
                Window = _clearWaypointsText, Out = new Vector(PanelRight - 0.659f, -0.209f, 0.0f),
                Inside = new Vector(-0.659f, -0.209f, 0.0f)
            },
            new()
            {
                Window = _missionText, Out = new Vector(PanelLeft + 0.93f, -0.06f, 0.0f),
                Inside = new Vector(0.93f - 0.033f, -0.06f, 0.0f)
            },
            new()
            {
                Window = _missionTitle, Out = new Vector(PanelLeft + 0.36f, 0.256f, 0.0f),
                Inside = new Vector(0.36f - 0.033f, 0.256f, 0.0f)
            },
            new()
            {
                Window = _abortButton, Out = new Vector(PanelLeft + 0.53f, -0.23f, 0.0f),
                Inside = new Vector(0.53f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                Window = _abortText, Out = new Vector(PanelLeft + 0.397f, -0.206f, 0.0f),
                Inside = new Vector(0.397f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                Window = _abortYesButton, Out = new Vector(PanelLeft + 0.447f, -0.23f, 0.0f),
                Inside = new Vector(0.447f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                Window = _abortYesText, Out = new Vector(PanelLeft + 0.381f, -0.206f, 0.0f),
                Inside = new Vector(0.381f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                Window = _abortNoButton, Out = new Vector(PanelLeft + 0.617f, -0.23f, 0.0f),
                Inside = new Vector(0.617f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                Window = _abortNoText, Out = new Vector(PanelLeft + 0.55f, -0.206f, 0.0f),
                Inside = new Vector(0.55f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                Window = _rowFrames[0], Out = new Vector(PanelRight - 0.547f, 0.181f, 0.0f),
                Inside = new Vector(0.03f - 0.547f, 0.181f, 0.0f)
            },
            new()
            {
                Window = _rowFrames[1], Out = new Vector(PanelRight - 0.547f, 0.046f, 0.0f),
                Inside = new Vector(0.03f - 0.547f, 0.046f, 0.0f)
            },
            new()
            {
                Window = _rowFrames[2], Out = new Vector(PanelRight - 0.547f, -0.089f, 0.0f),
                Inside = new Vector(0.03f - 0.547f, -0.089f, 0.0f)
            },
            new()
            {
                Window = _rowScroll, Out = new Vector(PanelRight + 0.3261f, -0.058f, 0.0f),
                Inside = new Vector(0.3261f, -0.058f, 0.0f)
            },
            new()
            {
                Window = _rowTexts[0], Out = new Vector(PanelRight - 0.686f, s_rowTextY[0], 0.0f),
                Inside = new Vector(0.03f - 0.686f, s_rowTextY[0], 0.0f)
            },
            new()
            {
                Window = _rowTexts[1], Out = new Vector(PanelRight - 0.686f, s_rowTextY[1], 0.0f),
                Inside = new Vector(0.03f - 0.686f, s_rowTextY[1], 0.0f)
            },
            new()
            {
                Window = _rowTexts[2], Out = new Vector(PanelRight - 0.686f, s_rowTextY[2], 0.0f),
                Inside = new Vector(0.03f - 0.686f, s_rowTextY[2], 0.0f)
            }
        };
        foreach (PanelSlide slide in slides)
        {
            if (shown)
            {
                ((IButtonMover)this).Add(slide.Window, slide.Out, slide.Inside);
            }
            else
            {
                ((IButtonMover)this).Add(slide.Window, slide.Inside, slide.Out);
            }
        }
    }

    private void BuildList()
    {
        if (_listBuilt)
        {
            return;
        }
        _listBuilt = true;
        _entries.Clear();
        _entryNames.Clear();
        _entrySystemNames.Clear();
        string text = "";
        int index = 0;
        int systemIndex = -1;
        for (Universe.StarSystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            VisitFlags state = VisitFlags.None;
            Player.GetVisitedState(system.GetId(), ref state);
            state |= system.GetVisit();
            if ((state & VisitFlags.Seen) == 0)
            {
                continue;
            }
            ResourceStrings.Load(system.GetName(), ref text, NeuroNet.BufferSize);
            _entrySystemNames.Add(new WString(text));
            systemIndex++;

            Universe.StarSystem.SystemObject systemObject = new();
            uint count = system.GetObjectCount();
            for (uint objectIndex = 0; objectIndex < count; objectIndex++)
            {
                if (!system.GetObject((int)objectIndex, systemObject) || systemObject.BaseId == 0)
                {
                    continue;
                }
                VisitFlags visit = VisitFlags.None;
                Player.GetVisitedState(NicknameId.Create(systemObject.Nickname), ref visit);
                visit |= systemObject.Visit;
                if ((visit & VisitFlags.Seen) == 0)
                {
                    continue;
                }
                if (!IsListedName(systemObject.IdsName))
                {
                    continue;
                }
                _entries.Add(new NavMapEntry { SystemId = system.GetId(), Position = systemObject.Position, NameIndex = index++, SystemNameIndex = systemIndex });
                ResourceStrings.Load(systemObject.IdsName, ref text, NeuroNet.BufferSize);
                _entryNames.Add(new WString(text));
            }
        }
        SortList(true);
    }

    private void SortList(bool sortByName)
    {
        _listSortedByName = sortByName;
        _entries = [.. _entries.Order(Comparer<NavMapEntry>.Create((left, right) =>
        {
            int order = 0;
            if (!_listSortedByName)
            {
                order = AsciiLowerCaseComparer.Instance.Compare(_entrySystemNames[left.SystemNameIndex].Value, _entrySystemNames[right.SystemNameIndex].Value);
            }
            if (order == 0)
            {
                order = AsciiLowerCaseComparer.Instance.Compare(_entryNames[left.NameIndex].Value, _entryNames[right.NameIndex].Value);
            }
            return order;
        }))];
    }

    private void ListEntries()
    {
        int count = _entries.Count;
        for (int rowIndex = 0; rowIndex < 15; rowIndex++)
        {
            int index = _firstListEntry + rowIndex;
            if (index >= count)
            {
                _listNameTexts[rowIndex]!.Hide();
                _listSystemTexts[rowIndex]!.Hide();
                continue;
            }
            _listNameTexts[rowIndex]!.Show();
            _listSystemTexts[rowIndex]!.Show();
            NavMapEntry entry = _entries[index];
            _listNameTexts[rowIndex]!.ReplaceText(_entryNames[entry.NameIndex].Value);
            _listSystemTexts[rowIndex]!.ReplaceText(_entrySystemNames[entry.SystemNameIndex].Value);
        }
        int extra = count - 15;
        if (extra <= 0)
        {
            _listScroll!.Active = false;
            _listScroll.Visible = false;
        }
        else
        {
            _listScroll!.Active = true;
            _listScroll.Visible = true;
            _listScroll.SetScrollRange(0, extra);
        }
    }

    private MapFrame GetFrame()
    {
        MapFrame frame = new();
        Vector half = _mapSize * 0.5f;
        frame.Corner = -half - half * (_zoom - 1.0f) + _pan * _zoom;
        frame.Size = _mapSize * _zoom;
        return frame;
    }

    private Vector ToMap(MapFrame frame, in Vector point)
    {
        float across = (point.X + MapReach) / (MapReach + MapReach);
        float down = 1.0f - (point.Z + MapReach) / (MapReach + MapReach);
        return frame.Corner + new Vector(frame.Size.X * across, frame.Size.Y * down, frame.Size.Z);
    }

    private void DrawJumps()
    {
        SetOverlayTransform(Matrix3.Identity, 0.0f);
        SetOverlayStates();
        OpenGl.Begin(OpenGl.Triangles);
        Rgba edge = InterfaceColors.Waypoint;
        edge.A = 0;
        foreach (NavMapJump? jump in _jumps)
        {
            Vector from = jump!._from!.Model.GetPosition();
            Vector destination = jump._destination!.Model.GetPosition();
            if (jump.Route == 0)
            {
                DrawBand(from, destination, new Rgba(0x00, 0x40, 0x80, 0xFF), new Rgba(0x00, 0x10, 0x20, 0x00), 0.005f, false);
            }
            else
            {
                DrawBand(from, destination, InterfaceColors.Waypoint, edge, 0.005f, false);
            }
        }
        OpenGl.End();
    }

    public class MarkRoute
    {
        internal NavMapObject?[]? _marks;

        public int Count;

        public bool PlayerSystemOnly;

        public float Width;
    }

    private void DrawRoutes()
    {
        if (!_drawn || _view == ViewUniverse)
        {
            return;
        }
        SetOverlayTransform(Matrix3.Identity, 0.0f);
        SetOverlayStates();
        OpenGl.BindTexture(_waypathShape!.GetPipelineHandle(0));
        OpenGl.Color3ub(0xFF, 0xFF, 0xFF);
        OpenGl.Begin(OpenGl.Triangles);
        Rgba edge = InterfaceColors.Waypoint;
        edge.A = 0;
        MarkRoute[] routes = new MarkRoute[]
        {
            new() { _marks = _waypointMarks, Count = Player.GetWaypointCount(), PlayerSystemOnly = true, Width = 0.0035f },
            new()
            {
                _marks = _objectiveMarks, Count = global::System.Math.Min(Player.GetObjectiveCount(), Player.MaxWaypoints),
                PlayerSystemOnly = false, Width = 0.005f
            }
        };
        foreach (MarkRoute route in routes)
        {
            for (int markIndex = -1; markIndex < route.Count - 1; markIndex++)
            {
                Vector from;
                Vector destination;
                if (markIndex == -1)
                {
                    NavMapObject? first = route._marks![0];
                    if (first == null || !first.Shown || _playerMarker == null)
                    {
                        continue;
                    }
                    if (route.PlayerSystemOnly && Player.GetSystem() != _shownSystem!.GetId())
                    {
                        continue;
                    }
                    from = _playerMarker.Model.GetPosition();
                    destination = first.Model.GetPosition();
                }
                else
                {
                    NavMapObject? mark = route._marks![markIndex];
                    NavMapObject? next = route._marks[markIndex + 1];
                    if (mark == null || next == null || !mark.Shown || !next.Shown)
                    {
                        continue;
                    }
                    from = mark.Model.GetPosition();
                    destination = next.Model.GetPosition();
                }
                DrawBand(from, destination, InterfaceColors.Waypoint, edge, route.Width, true);
            }
        }
        OpenGl.End();
    }

    private void DrawLanes()
    {
        _laneTime += (float)FrameTiming.GetDelta();
        if (_laneTime > 1.0f / 15.0f)
        {
            _laneTime -= 1.0f / 15.0f;
            if (++_laneFrame >= 16)
            {
                _laneFrame = 0;
            }
        }
        bool rebuilt = BuildLanesMesh();
        if (_laneVertexCount == 0)
        {
            return;
        }

        SetOverlayTransform(Matrix3.Identity, OverlayDepth);
        SetOverlayStates();
        Shape? shape = _laneFrameShapes[_laneFrame];
        RenderHost.Pipeline.SetTexture(0, shape!.GetPipelineHandle(0));
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);
        using ScopedRenderState lighting = new(RenderHost.Pipeline, global::Liberty.Graphics.RenderState.Lighting, 0u);
        uint start = 0;
        if (!SelectMesh(ref s_laneBuffer, ref _laneVertexStart, rebuilt, _laneVertices, _laneVertexCount, _laneIndices, _laneIndexCount, true,
            ref start))
        {
            return;
        }
        s_drawPipeline!.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, start, (uint)_laneIndexCount);
        RenderHost.Pipeline.SetTexture(0, 0);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
    }

    private static ushort[] s_laneQuadCorners = new ushort[] { 0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5 };

    private bool BuildLanesMesh()
    {
        int count = _lanes.Count;
        if (_pan.X == _lanePan.X && _pan.Y == _lanePan.Y && _pan.Z == _lanePan.Z && _laneZoom == _zoom &&
            _laneSystem == _shownSystem!.GetId() && _laneCount == count)
        {
            return false;
        }
        _lanePan = _pan;
        _laneZoom = _zoom;
        _laneSystem = _shownSystem!.GetId();
        _laneCount = count;
        int vertex = 0;
        int index = 0;
        _laneVertexCount = 0;
        _laneIndexCount = 0;

        MapFrame frame = GetFrame();
        float width = (_zoom - 1.0f) * (1.0f / 7.6f) * 0.002f + 0.003f;
        foreach (NavMapLane lane in _lanes)
        {
            if (_laneVertexCount + 8 > MaxLaneVertices)
            {
                break;
            }
            Vector from = ToMap(frame, lane.Start);
            Vector destination = ToMap(frame, lane.End);
            double angle = global::System.MathF.Atan2(destination.X - from.X, destination.Y - from.Y) + MathConstants.Pi / 2;
            float sideX = (float)global::System.Math.Sin(angle) * width;
            float sideY = (float)global::System.Math.Cos(angle) * width;

            foreach (ushort corner in s_laneQuadCorners)
            {
                _laneIndices![index] = (ushort)(_laneVertexCount + corner);
                index++;
            }
            _laneIndexCount += 12;
            _laneVertexCount += 8;

            for (int side = 0; side < 2; side++)
            {
                Vector fromEdge = new(from.X + sideX, from.Y + sideY, from.Z);
                Vector destinationEdge = new(destination.X + sideX, destination.Y + sideY, destination.Z);
                _laneVertices![vertex] = new NavMapVertex { Position = from, Color = 0xFFFFFFFF, TextureU = 0.5f, TextureV = 0.0f };
                vertex++;
                _laneVertices[vertex] = new NavMapVertex { Position = fromEdge, Color = 0x00FFFFFF, TextureU = 1.0f, TextureV = 0.0f };
                vertex++;
                _laneVertices[vertex] = new NavMapVertex { Position = destination, Color = 0xFFFFFFFF, TextureU = 0.5f, TextureV = 1.0f };
                vertex++;
                _laneVertices[vertex] = new NavMapVertex { Position = destinationEdge, Color = 0x00FFFFFF, TextureU = 1.0f, TextureV = 1.0f };
                vertex++;
                sideX = -sideX;
                sideY = -sideY;
            }
        }
        return true;
    }

    private void DrawFields()
    {
        bool rebuilt = BuildFields();
        if (_fieldVertexCount == 0)
        {
            return;
        }
        SetOverlayTransform(Matrix3.Identity, OverlayDepth);
        OpenGl.Disable(OpenGl.DepthTest);
        OpenGl.Disable(OpenGl.CullFace);
        OpenGl.Enable(OpenGl.Blend);
        OpenGl.BlendFunction(OpenGl.SourceAlpha, OpenGl.OneMinusSourceAlpha);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);
        using ScopedRenderState lighting = new(RenderHost.Pipeline, global::Liberty.Graphics.RenderState.Lighting, 0u);
        uint start = 0;
        if (!SelectMesh(ref s_fieldBuffer, ref _fieldVertexStart, rebuilt, _fieldVertices, _fieldVertexCount, _fieldIndices,
            _fieldIndexCount, true, ref start))
        {
            return;
        }
        for (int batchIndex = 0; batchIndex < _fieldBatchCount; batchIndex++)
        {
            Shape? shape = _fieldShapes[_fieldBatchTexture[batchIndex]];
            RenderHost.Pipeline.SetTexture(0, shape!.GetPipelineHandle(0));
            RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
            RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
            RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
            s_drawPipeline!.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, (uint)_fieldBatchStart[batchIndex] + start, (uint)_fieldBatchIndexCount[batchIndex]);
        }
        RenderHost.Pipeline.SetTexture(0, 0);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
    }

    private struct FieldTexture
    {
        public ZoneProperties Property;

        public int Texture;

        public FieldTexture(ZoneProperties property, int texture)
        {
            this.Property = property;
            this.Texture = texture;
        }
    }

    private static FieldTexture[] s_fieldTextures = new FieldTexture[]
    {
        new(ZoneProperties.Rock, 0), new(ZoneProperties.Debris, 1), new(ZoneProperties.Ice, 5), new(ZoneProperties.Lava, 6), new(ZoneProperties.Nomad, 7),
        new(ZoneProperties.Crystal, 8), new(ZoneProperties.Mines, 3), new(ZoneProperties.Badlands, 4),
        new(ZoneProperties.Nebula, 2)
    };

    private bool BuildFields()
    {
        if (_pan.X == _fieldPan.X && _pan.Y == _fieldPan.Y && _pan.Z == _fieldPan.Z && _fieldZoom == _zoom &&
            _fieldSystem == _shownSystem!.GetId())
        {
            _fieldRecountTime += (float)FrameTiming.GetDelta();
            if (_fieldRecountTime < RecountTime)
            {
                return false;
            }
            _fieldRecountTime -= RecountTime;
            int visible = 0;
            foreach (Universe.Zone? zone in _fieldZones)
            {
                if ((zone!.GetProperties() & ZoneProperties.Fields) == 0)
                {
                    continue;
                }
                if ((GetZoneVisit(zone) & VisitFlags.Seen) == 0)
                {
                    continue;
                }
                visible++;
            }
            if (visible == _shownFieldCount)
            {
                return false;
            }
            _shownFieldCount = visible;
        }
        _fieldPan = _pan;
        _fieldZoom = _zoom;
        _fieldSystem = _shownSystem!.GetId();
        _fieldVertexCount = 0;
        _fieldIndexCount = 0;

        MapFrame frame = GetFrame();
        int lastTexture = -1;
        _fieldBatchCount = 0;
        int vertex = 0;
        global::System.Span<Vector> points = stackalloc Vector[33];
        foreach (Universe.Zone? zone in _fieldZones)
        {
            ZoneProperties properties = zone!.GetProperties();
            if ((properties & ZoneProperties.Fields) == 0)
            {
                continue;
            }
            if ((GetZoneVisit(zone) & VisitFlags.Seen) == 0)
            {
                continue;
            }

            int texture = -1;
            foreach (FieldTexture field in s_fieldTextures)
            {
                if ((properties & field.Property) != 0)
                {
                    texture = field.Texture;
                    break;
                }
            }
            bool plain = false;
            Vector color = new(0.0f, 0.0f, 0.0f);
            if (texture == 2)
            {
                color = zone.GetFogColor() * 1.5f;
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
            if ((properties & ZoneProperties.Exclusion) != 0)
            {
                texture = 2;
                color = new Vector(0.0f, 0.0f, 0.0f);
                plain = true;
            }
            else if (texture == -1)
            {
                continue;
            }
            if (_fieldShapes[texture] == null)
            {
                continue;
            }
            ZoneShape shape = zone.GetShape();
            if (shape != ZoneShape.Ellipsoid && shape != ZoneShape.Sphere)
            {
                continue;
            }

            int alpha = 0xFF;
            if (_moving)
            {
                alpha = FloatToInt(191.0f / _zoom + 64.0f);
            }
            else if (_view == ViewZoomed)
            {
                alpha = 0x56;
            }
            if (_fieldVertexCount + 33 > MaxFieldVertices || (texture != lastTexture && _fieldBatchCount == MaxFieldBatches))
            {
                break;
            }
            if (texture != lastTexture)
            {
                _fieldBatchTexture[_fieldBatchCount] = texture;
                _fieldBatchStart[_fieldBatchCount] = _fieldIndexCount;
                _fieldBatchIndexCount[_fieldBatchCount] = 0;
                lastTexture = texture;
                _fieldBatchCount++;
            }
            uint rgba = (uint)alpha << 24 | 0xFFFFFF;
            if (texture == 2)
            {
                rgba = (uint)alpha << 24 | (uint)((FloatToInt(color.X * 255.0f) & 0xFF) << 16) |
                    (uint)((FloatToInt(color.Y * 255.0f) & 0xFF) << 8) | (uint)(FloatToInt(color.Z * 255.0f) & 0xFF);
            }

            Vector size = zone.GetSize() * _navMapScale;
            Transform zoneTransform = GetZoneTransform(zone, _navMapScale);
            float angle = 0.0f;
            for (int pointIndex = 0; pointIndex < 32; pointIndex++, angle += MathConstants.Pi / 16)
            {
                if (shape == ZoneShape.Ellipsoid)
                {
                    points[pointIndex] = EdgePoint(zone, zoneTransform, _navMapScale, angle);
                }
                else
                {
                    points[pointIndex] = CirclePoint(zoneTransform, size.X, angle);
                }
            }
            points[32] = zoneTransform.Translation;
            if (!plain)
            {
                for (int pointIndex = 0; pointIndex < 33; pointIndex++)
                {
                    ScatterPoint(ref points[pointIndex]);
                }
            }
            for (int pointIndex = 0; pointIndex < 33; pointIndex++)
            {
                points[pointIndex] = ToMap(frame, points[pointIndex]);
            }

            float texels = 1.0f / (_zoom * 0.09f);
            int @base = _fieldVertexCount;
            _fieldVertexCount += 33;
            for (int pointIndex = 0; pointIndex < 32; pointIndex++)
            {
                _fieldVertices![vertex] = new NavMapVertex
                {
                    Position = points[pointIndex], Color = rgba, TextureU = (points[pointIndex].X - points[32].X) * texels + 0.5f,
                    TextureV = (points[pointIndex].Y - points[32].Y) * texels + 0.5f
                };
                vertex++;
            }
            _fieldVertices![vertex] = new NavMapVertex { Position = points[32], Color = rgba, TextureU = 0.5f, TextureV = 0.5f };
            vertex++;

            _fieldBatchIndexCount[_fieldBatchCount - 1] += 96;
            for (int pointIndex = 0; pointIndex < 32; pointIndex++)
            {
                _fieldIndices![_fieldIndexCount++] = (ushort)(@base + pointIndex);
                _fieldIndices[_fieldIndexCount++] = (ushort)(@base + (pointIndex + 1) % 32);
                _fieldIndices[_fieldIndexCount++] = (ushort)(@base + 32);
            }
        }
        return true;
    }

    private void DrawZoneShapes()
    {
        if (s_mapMode != ModePolitical && s_mapMode != ModePatrol && s_mapMode != ModeMissions && s_mapMode != ModeMineable)
        {
            return;
        }
        bool rebuilt = BuildZoneShapes();
        if (_zoneShapeVertexCount == 0)
        {
            return;
        }
        SetOverlayTransform(Matrix3.Identity, OverlayDepth);
        SetOverlayStates();
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.DisabledStage);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
        using ScopedRenderState lighting = new(RenderHost.Pipeline, global::Liberty.Graphics.RenderState.Lighting, 0u);
        uint start = 0;
        if (!SelectMesh(ref s_zoneShapeBuffer, ref _zoneShapeVertexStart, rebuilt, _zoneShapeVertices, _zoneShapeVertexCount, _zoneShapeIndices,
            _zoneShapeIndexCount, false, ref start))
        {
            return;
        }
        s_drawPipeline!.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, start, (uint)_zoneShapeIndexCount);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
    }

    private bool IsZoneShown(Universe.Zone? zone, int objectiveZoneCount)
    {
        uint factions = zone!.GetFactionCount();
        if (s_mapMode == ModePolitical)
        {
            if (factions == 0 || zone.HasPathLabel())
            {
                return false;
            }
        }
        else if (s_mapMode == ModePatrol)
        {
            if (factions == 0 || !zone.HasPathLabel())
            {
                return false;
            }
        }
        else if (s_mapMode == ModeMineable)
        {
            if ((GetZoneVisit(zone) & VisitFlags.ZoneMineable) == 0)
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
            uint id = zone.GetId();
            bool listed = false;
            for (int objectiveZoneIndex = 0; objectiveZoneIndex < objectiveZoneCount; objectiveZoneIndex++)
            {
                if (_objectiveZones[objectiveZoneIndex] == id)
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
        if ((GetZoneVisit(zone) & VisitFlags.Seen) == 0)
        {
            return false;
        }
        return true;
    }

    private static ushort[] s_zoneShapeQuadCorners = new ushort[] { 0, 1, 2, 0, 2, 3 };

    private bool BuildZoneShapes()
    {
        int objectiveZoneCount = _objectiveZones.Count;
        List<Universe.StarSystem.ZoneEntry> systemZones = _shownSystem!.GetZones()!;
        if (_pan.X == _zoneShapePan.X && _pan.Y == _zoneShapePan.Y && _pan.Z == _zoneShapePan.Z && _zoneShapeZoom == _zoom &&
            _zoneShapeSystem == _shownSystem.GetId() && _zoneShapeFilter == s_reputationFilter && _zoneShapeMode == s_mapMode)
        {
            _zoneShapeRecountTime += (float)FrameTiming.GetDelta();
            if (_zoneShapeRecountTime < RecountTime)
            {
                return false;
            }
            _zoneShapeRecountTime -= RecountTime;
            int shown = 0;
            foreach (Universe.StarSystem.ZoneEntry entry in systemZones)
            {
                if (IsZoneShown(entry.Zone, objectiveZoneCount))
                {
                    shown++;
                }
            }
            if (shown == _shownZoneShapeCount)
            {
                return false;
            }
            _shownZoneShapeCount = shown;
        }
        _zoneShapePan = _pan;
        _zoneShapeZoom = _zoom;
        _zoneShapeSystem = _shownSystem.GetId();
        _zoneShapeFilter = s_reputationFilter;
        _zoneShapeMode = s_mapMode;
        int vertex = 0;
        int index = 0;
        _zoneShapeVertexCount = 0;
        _zoneShapeIndexCount = 0;

        MapFrame frame = GetFrame();
        int reputation = Player.GetReputation();
        global::System.Span<Vector> points = stackalloc Vector[38];
        foreach (Universe.StarSystem.ZoneEntry entry in systemZones)
        {
            Universe.Zone? zone = entry.Zone;
            if (!IsZoneShown(zone, objectiveZoneCount))
            {
                continue;
            }

            float attitude = 0.0f;
            float total = 0.0f;
            uint factions = zone!.GetFactionCount();
            for (uint factionIndex = 0; factionIndex < factions; factionIndex++)
            {
                uint faction = 0;
                float weight = 0.0f;
                if (!zone.GetFaction((int)factionIndex, ref faction, ref weight))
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
            if (s_mapMode == ModePolitical || s_mapMode == ModePatrol)
            {
                if (s_reputationFilter == ReputationAll)
                {
                    if (!(attitude > Reputation.HostileReputation && attitude < Reputation.FriendlyReputation))
                    {
                        continue;
                    }
                }
                else if (s_reputationFilter == ReputationHostile)
                {
                    if (attitude > Reputation.HostileReputation)
                    {
                        continue;
                    }
                }
                else if (s_reputationFilter == ReputationFriendly)
                {
                    if (attitude < Reputation.FriendlyReputation)
                    {
                        continue;
                    }
                }
            }
            Rgba color = NeuroNet.GetReputationColor(attitude);
            if (s_mapMode == ModeMineable)
            {
                color = InterfaceColors.Yellow;
            }
            if (s_mapMode != ModePatrol && s_mapMode != ModePolitical)
            {
                color.A = (byte)FloatToInt(color.A * 0.5f);
            }

            Vector size = zone.GetSize() * _navMapScale;
            Transform zoneTransform = GetZoneTransform(zone, _navMapScale);
            int count;
            ZoneShape shape = zone.GetShape();
            switch (shape)
            {
                case ZoneShape.Box:
                    count = 4;
                    BoxCorners(zoneTransform, size, points);
                    break;
                case ZoneShape.Sphere:
                case ZoneShape.Ellipsoid:
                {
                    float angle = 0.0f;
                    for (int segmentIndex = 0; segmentIndex < 16; segmentIndex++, angle += MathConstants.Pi / 8)
                    {
                        if (shape == ZoneShape.Sphere)
                        {
                            points[segmentIndex] = CirclePoint(zoneTransform, size.X, angle);
                        }
                        else
                        {
                            points[segmentIndex] = EdgePoint(zone, zoneTransform, _navMapScale, angle);
                        }
                    }
                    points[16] = zoneTransform.Translation;
                    count = 17;
                    break;
                }
                case ZoneShape.Cylinder:
                {
                    size.Y *= 0.5f;
                    if (_moving || _view == ViewZoomed)
                    {
                        float fraction = (_zoom - 1.0f) * (1.0f / 7.6f);
                        size.X /= fraction * 2.0f + 1.0f;
                    }
                    CylinderCorners(zoneTransform, size, points);
                    Transform first = Transform.Identity;
                    Transform second = Transform.Identity;
                    Vector offset = zoneTransform.Orientation.GetJ() * size.Y;
                    first.Translation = zoneTransform.Translation + offset;
                    second.Translation = zoneTransform.Translation - offset;
                    float angle = 0.0f;
                    for (int segmentIndex = 0; segmentIndex < 16; segmentIndex++, angle += MathConstants.Pi / 8)
                    {
                        points[4 + segmentIndex] = CirclePoint(first, size.X, angle);
                        points[21 + segmentIndex] = CirclePoint(second, size.X, angle);
                    }
                    points[20] = first.Translation;
                    points[37] = second.Translation;
                    count = 38;
                    break;
                }
                default:
                    continue;
            }
            for (int pointIndex = 0; pointIndex < count; pointIndex++)
            {
                points[pointIndex] = ToMap(frame, points[pointIndex]);
            }

            uint rgba = (uint)color.A << 24 | (uint)(color.R << 16) | (uint)(color.G << 8) | (uint)color.B;
            if (_zoneShapeVertexCount + count >= MaxZoneShapeVertices)
            {
                break;
            }
            for (int pointIndex = 0; pointIndex < count; pointIndex++)
            {
                _zoneShapeVertices![vertex] = new NavMapColorVertex { Position = points[pointIndex], Color = rgba };
                vertex++;
            }

            var addTriangleFan = (int firstPoint, int pointCount, int centerPoint) =>
            {
                for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
                {
                    _zoneShapeIndices![index] = (ushort)(_zoneShapeVertexCount + firstPoint + pointIndex);
                    index++;
                    _zoneShapeIndices[index] = (ushort)(_zoneShapeVertexCount + firstPoint + (pointIndex + 1) % pointCount);
                    index++;
                    _zoneShapeIndices[index] = (ushort)(_zoneShapeVertexCount + centerPoint);
                    index++;
                }
                _zoneShapeIndexCount += pointCount * 3;
            };
            if (count == 4 || shape == ZoneShape.Cylinder)
            {
                foreach (ushort corner in s_zoneShapeQuadCorners)
                {
                    _zoneShapeIndices![index] = (ushort)(_zoneShapeVertexCount + corner);
                    index++;
                }
                _zoneShapeIndexCount += 6;
                if (shape == ZoneShape.Cylinder)
                {
                    addTriangleFan(4, 16, 20);
                    addTriangleFan(21, 16, 37);
                }
            }
            else
            {
                addTriangleFan(0, count - 1, count - 1);
            }
            _zoneShapeVertexCount += count;
        }
        return true;
    }

    private void DrawGroup()
    {
        if (_view == ViewUniverse || GameMode.IsSinglePlayer())
        {
            return;
        }
        if (s_groupPositions.Count == 0)
        {
            return;
        }
        if (_groupMarker.Instance == -1)
        {
            _groupMarker.Load("Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\NAV_playership.3db", null, false);
            _groupMarker.SetColor(InterfaceColors.Green);
        }
        MapFrame frame = GetFrame();
        float reach = MarkerReach(_markerRadius, _moving, _zoom, MapReach, _moveStartReach, _moveDelta.Z, _moveProgress);
        float markerScale = reach / (MapReach + MapReach) * frame.Size.X * 60.0f;
        foreach (GroupPosition member in s_groupPositions)
        {
            if (member.System != _shownSystem!.GetId())
            {
                continue;
            }
            Vector position = ToMap(frame, member.Position * _navMapScale);
            position.Z = OverlayDepth;
            Transform markerTransform = Transform.Identity;
            markerTransform.Orientation.SetZRotation(0.0f);
            markerTransform.Orientation.Scale(markerScale);
            markerTransform.Translation = position;
            EngineHost.Engine.SetTransform(_groupMarker.Instance, markerTransform);
            EngineHost.Engine.UpdateInstance(_groupMarker.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
            RenderHost.Renderer.RenderInstance(_mapCamera, _groupMarker.Instance, 1.0f, ObjectRenderFlags, null, null);
        }
    }

    private void DrawLabels()
    {
        if (s_mapMode == ModeLegend || s_mapMode == ModeInfocard || s_mapMode == ModeBases)
        {
            return;
        }
        _labels.Clear();
        OpenGl.Disable(OpenGl.Lighting);
        OpenGl.Disable(OpenGl.DepthTest);

        IFont? font;
        if (DisplayManager.ScreenWidth >= 1600)
        {
            font = Font.FindFont("NavMap1600");
        }
        else if (DisplayManager.ScreenWidth == 1024)
        {
            font = Font.FindFont("NavMap1024");
        }
        else if (DisplayManager.ScreenWidth == 1280 || DisplayManager.ScreenWidth == 1152)
        {
            font = Font.FindFont("NavMap1280");
        }
        else
        {
            font = Font.FindFont("NavMap800");
        }

        Rgba color = InterfaceColors.LightBlue;
        if (_moving && (_nextView == ViewUniverse || _view == _nextView))
        {
            color.A = (byte)DoubleToInt((1.0 - _moveProgress) * 255.0);
        }
        Font.SetColor(color);

        if ((_view != ViewSystem && _view != ViewUniverse) || (_moving && _nextView == ViewZoomed))
        {
            foreach (NavMapObject? @object in _objects)
            {
                @object!.Marked = false;
            }
        }

        LabelObjects(font, ObjectType.Planet);
        LabelObjects(font, ObjectType.JumpGate | ObjectType.AirlockGate | ObjectType.JumpHole);
        LabelObjects(font, ObjectType.Moon | ObjectType.Station | ObjectType.Capital);
    }

    private void LabelObjects(IFont? font, ObjectType types)
    {
        foreach (NavMapObject? @object in _objects)
        {
            if (@object!.NameIds != 0 && @object.Shown && @object.Kind == ObjectKindSolar && (@object.Type & types) != 0)
            {
                MakeLabel(font, @object);
                DrawLabel(font, @object);
            }
        }
    }

    private void MakeLabel(IFont? font, NavMapObject? @object)
    {
        string name = "";
        if (@object!.Label == null)
        {
            @object.Label = new TextBlock();
            @object.Label.SetFont(font);
            @object.Label.SetSize(1.0f, _labelPlace.Z);
            if (ResourceStrings.Load((uint)@object.NameIds, ref name, 128) == 0)
            {
                name = "";
            }
            @object.Label.SetText(name);
            @object.LabelWidth = (float)font!.GetSize(name, -1).Width;
            return;
        }
        if (@object.Marked == @object.LabelMarked)
        {
            return;
        }
        @object.LabelMarked = @object.Marked;
        if (ResourceStrings.Load((uint)@object.NameIds, ref name, 128) == 0)
        {
            name = "";
        }
        string text;
        if (@object.LabelMarked)
        {
            text = "*" + name;
        }
        else
        {
            text = name;
        }
        @object.Label.SetText(text);
        @object.LabelWidth = (float)font!.GetSize(text, -1).Width;
    }

    private void DrawLabel(IFont? font, NavMapObject? @object)
    {
        float height = font!.GetFixedHeight() * LabelHeightScale * 0.018f;
        bool zoomed = (_view != ViewSystem && _view != ViewUniverse) || (_moving && _nextView == ViewZoomed);
        Vector position = default;
        if (zoomed)
        {
            Vector place = ToMap(GetFrame(), @object!.Position);
            Vector half = _mapSize * 0.5f;
            position.X = place.X / half.X;
            position.Z = -(place.Y / half.Y);
        }
        else
        {
            position.X = @object!.Position.X / MapReach;
            position.Z = @object.Position.Z / MapReach;
        }
        position.X *= LabelScaleX;
        position.Z *= LabelScaleY;
        float width = @object.LabelWidth / DisplayManager.ScreenWidth;
        float labelX = position.X - width * 0.5f;
        float labelY = -position.Z;
        if (!PlaceLabel(ref labelX, ref labelY, width, height, @object))
        {
            if (zoomed)
            {
                return;
            }
            float left = labelX * 0.9f;
            float scaledWidth = width * 1.2f;
            foreach (NavMapLabel label in _labels)
            {
                if (label.X + label.Width < left || left + scaledWidth < label.X || label.Height + label.Y < labelY ||
                    labelY + height < label.Y)
                {
                    continue;
                }
                if (label._object != null)
                {
                    label._object.Marked = true;
                }
            }
            return;
        }

        Vector point = new(labelX, labelY + 0.05f, _labelPlace.Z);
        TextBox box = new()
        {
            X = 0.0f, Y = 0.0f, Width = 0.0f, Height = 0.0f, HorizontalAlign = TextBox.AlignNear, VerticalAlign = TextBox.AlignNear
        };
        ScreenPoint extent = Font.SizeToScreen(1.0f, 0.03f, _labelPlace.Z);
        box.Width = extent.X;
        box.Height = extent.Y;
        if (zoomed)
        {
            Vector front = point;
            front.Z -= 0.05f;
            ScreenPoint left = Font.ToScreen(front);
            point.Z += 0.1f;
            ScreenPoint top = Font.ToScreen(point);
            box.X = left.X;
            box.Y = top.Y;
        }
        else
        {
            ScreenPoint place = Font.ToScreen(point);
            box.X = place.X;
            box.Y = place.Y;
        }
        box.Draw(@object.Label, 0.0f, 0.0f);
    }

    private bool LabelFits(float labelX, float labelY, float width, float height)
    {
        labelX *= 0.9f;
        width *= 1.2f;
        if (labelX + width > 0.21f || labelX < -0.21f || height - labelY > 0.192f || -labelY < -0.198f)
        {
            return false;
        }
        foreach (NavMapLabel label in _labels)
        {
            if (label.X + label.Width < labelX || label.X > labelX + width || label.Height + label.Y < labelY || labelY + height < label.Y)
            {
                continue;
            }
            return false;
        }
        return true;
    }

    private bool PlaceLabel(ref float labelX, ref float labelY, float width, float height, NavMapObject? @object)
    {
        bool fits = LabelFits(labelX, labelY, width, height);
        if (!fits)
        {
            float stepX = 1.0f / DisplayManager.ScreenWidth;
            float stepY = 1.0f / DisplayManager.ScreenHeight;
            for (int pixelDistance = 0; pixelDistance < 15 && !fits; pixelDistance++)
            {
                float deltaX = pixelDistance * stepX;
                float deltaY = pixelDistance * stepY;
                float[][] moves = new float[][]
                {
                    new float[] { 0.0f, deltaY }, new float[] { 0.0f, -deltaY }, new float[] { deltaX, 0.0f }, new float[] { -deltaX, 0.0f },
                    new float[] { deltaX, deltaY }, new float[] { -deltaX, -deltaY }, new float[] { deltaX, -deltaY }, new float[] { -deltaX, deltaY }
                };
                foreach (float[] move in moves)
                {
                    if (LabelFits(labelX + move[0], labelY + move[1], width, height))
                    {
                        labelX += move[0];
                        labelY += move[1];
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
        _labels.Add(new NavMapLabel { X = labelX, Y = labelY, Width = width * 1.4f, Height = height * 1.4f, _object = @object });
        return true;
    }

    public static void SetGroupPositions(IEnumerable<GroupPosition> positions)
    {
        s_groupPositions.Clear();
        foreach (GroupPosition element in positions)
        {
            GroupPosition member = element;
            if (member.Base != 0)
            {
                member.Position = GetBasePosition(member.Base, member.System);
            }
            if (!IsNearOrigin(member.Position))
            {
                s_groupPositions.Add(member);
            }
        }
    }

    public static void GetGridSquare(in Vector position, ref string text)
    {
        float scale = 1.0f;
        Universe.StarSystem? system = Universe.GetSystem(Player.GetSystem());
        if (system != null)
        {
            scale = system.GetNavMapScale();
        }
        float scaledZ = scale * position.Z + 2700.0f;
        float scaledX = scale * position.X;

        string format = "";
        ResourceStrings.Load(IdsGridSquare, ref format, 64);

        int row = 0;
        for (float line = -99999.0f; row < 8 && scaledZ >= line; line += 33333.0f)
        {
            row++;
        }
        int column = 0;
        for (float line = -99999.0f; column < 8 && scaledX >= line; line += 33333.0f)
        {
            column++;
        }

        string rowText = "";
        ResourceStrings.Load((uint)(IdsGridRow + row), ref rowText, 16);
        string columnText = "";
        ResourceStrings.Load((uint)(FormattedStringIds.IdsGridLetters + column), ref columnText, 16);
        text = ResourceFormat.FormatWide(format, rowText, columnText);
    }

    public static Universe.Zone? FindZone(Universe.StarSystem? system, in Vector position, bool requireName, bool requireInfocard)
    {
        SpatialPartition? tree = system!.GetZoneTree();
        if (tree == null)
        {
            return null;
        }

        Universe.Zone? best = null;
        SpatialPartition.QueryResult found = new();
        if (tree.Query(new Geometry.Sphere(position, 0.1f), found) > 0)
        {
            float smallest = 1e20f;
            for (uint resultIndex = 0; resultIndex < found.Count; resultIndex++)
            {
                Universe.Zone? zone = (Universe.Zone?)found[resultIndex];
                if (requireName && zone!.GetName() == 0)
                {
                    continue;
                }
                if (requireInfocard && zone!.GetIdsInfo() == 0)
                {
                    continue;
                }
                VisitFlags visit = GetZoneVisit(zone);
                if ((visit & VisitFlags.Seen) == 0)
                {
                    continue;
                }
                if (requireInfocard && (visit & VisitFlags.ZoneDescribed) == 0)
                {
                    continue;
                }
                if (!zone!.InZoneXz(position, 0.0f))
                {
                    continue;
                }
                float radius = zone.GetRadius();
                if (radius < smallest)
                {
                    smallest = radius;
                    best = zone;
                }
            }
        }
        return best;
    }

    internal static uint[] s_unlistedNames = new uint[] { 0, 0x3FC27, 0x3FC2E, 0x3FC28, 0xEB41, 0xEB3F, 0x300EA, 0x30052, 0x3009C, 0x3009D, 0x300BF };

    public static bool IsListedName(uint name)
    {
        foreach (uint id in s_unlistedNames)
        {
            if (name == id)
            {
                return false;
            }
        }
        return true;
    }

    public static void OpenPending()
    {
        if (s_pendingSystem != 0)
        {
            KeyMap.SendEvent(UserCommand.NavMap, false);
        }
    }

    public static void SetPendingSystem(int id, bool isZone)
    {
        uint wanted = (uint)id;
        for (Universe.StarSystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            if (isZone)
            {
                foreach (Universe.StarSystem.ZoneEntry entry in system.GetZones()!)
                {
                    if (entry.Zone!.GetId() == wanted)
                    {
                        s_pendingPosition = entry.Zone.GetPosition();
                        s_hasPendingPosition = true;
                        s_pendingSystem = system.GetId();
                        return;
                    }
                }
                continue;
            }

            if (system.GetId() == wanted)
            {
                s_pendingSystem = system.GetId();
                return;
            }
            Universe.StarSystem.SystemObject systemObject = new();
            uint count = system.GetObjectCount();
            for (uint objectIndex = 0; objectIndex < count; objectIndex++)
            {
                if (system.GetObject((int)objectIndex, systemObject) && NicknameId.Create(systemObject.Nickname) == wanted)
                {
                    s_pendingPosition = systemObject.Position;
                    s_hasPendingPosition = true;
                    s_pendingSystem = system.GetId();
                    return;
                }
            }
        }
    }

    public static bool IsOpen()
    {
        return WindowManager.Find("NeuroNetNavMap") != null;
    }

    public const int ViewUniverse = 0;

    public const int ViewSystem = 1;

    public const int ViewZoomed = 2;

    public const int ModePhysical = 0;

    public const int ModePolitical = 1;

    public const int ModePatrol = 2;

    public const int ModeMissions = 3;

    public const int ModeLegend = 4;

    public const int ModeMineable = 5;

    public const int ModeInfocard = 6;

    public const int ModeBases = 7;

    public const int ReputationAll = 0;

    public const int ReputationHostile = 1;

    public const int ReputationFriendly = 2;

    public const int ObjectKindSolar = 0;

    public const int ObjectKindPlayer = 2;

    public const int ObjectKindWaypoint = 3;

    public const int ObjectKindObjective = 4;

    internal const float MapDepth = -0.71f;

    internal const float OverlayDepth = -0.5499999523162842f;

    internal const float MapReach = 112000.0f;

    internal const float ZoomedScale = 8.6f;

    internal const float FadeTime = 0.4f;

    internal const float PanTime = 1.5f;

    internal const float RecountTime = 1.0f;

    internal const float PanelLeft = -0.434f;

    internal const float PanelRight = 0.421f;

    internal static float[] s_rowTextY = new float[] { (float)(0.046f + 0.135f + 0.07f), (float)(0.046f + 0.07f), (float)(-0.089f + 0.07f) };

    internal const float DigitOffset = 0.008f;

    internal const float SmallestDrawnRadius = 550.0f;

    internal const float LabelHeightScale = 33.333336f;

    internal const float LabelScaleX = 0.2f;

    internal const float LabelScaleY = 0.18f;

    internal const uint IdsHiddenSystem = 0x62A;

    internal const uint IdsUniverse = 0x505;

    internal const uint IdsGridSquare = 0x54D;

    internal const uint IdsGridRow = 1301;

    internal const uint IdsWaypointNumber = 0x54B;

    internal const uint IdsWaypointSystem = 0x54C;

    internal const uint IdsObjectiveStep = 0x4DF;

    internal const uint IdsObjective = 0x331C;

    internal const uint IdsAbortSingle = 0x4DB;

    internal const uint IdsAbortMulti = 0x689;

    internal const uint IdsPlayerPosition = 0x219A;

    internal const uint IdsWaypointMark = 0x219B;

    internal static uint[] s_modeTitles = new uint[] { 0x53A, 0x53B, 0x53C, 0x53D, 0x550, 0x551, 1, 0x3C8 };

    internal static string?[] s_fieldShapeNames = new string?[] { "asteroidtest", "nav_terrain_debris", "dustcloud", "nav_terrain_mines", "nav_terrain_badlands", "nav_terrain_ice", "nav_terrain_lava", "nav_terrain_nomadast", "nav_terrain_ice" };

    internal const string SpaceObjectsFolder = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\";

    internal const string SpaceObjectsMaterial = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\spaceobjects.mat";

    internal const int MaxLaneVertices = 1024;

    internal const int MaxLaneIndices = 3072;

    internal const int MaxFieldVertices = 1536;

    internal const int MaxFieldIndices = 4608;

    internal const int MaxFieldBatches = 16;

    internal const int MaxZoneShapeVertices = 6000;

    internal const int MaxZoneShapeIndices = 18000;

    internal const global::Liberty.Rendering.Meshes.RenderFlags MapRenderFlags = global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum | global::Liberty.Rendering.Meshes.RenderFlags.DontCullFaces;

    internal const global::Liberty.Rendering.Meshes.RenderFlags ObjectRenderFlags = MapRenderFlags | global::Liberty.Rendering.Meshes.RenderFlags.RelativeLod;

    public class NavMapObject
    {
        public NavMapObject()
        {
            Label = null;
            LabelMarked = false;
            Marked = false;
        }

        protected virtual void Destruct()
        {
            Label?.Delete();
            Model.Delete();
        }

        public void Delete() => Destruct();

        public int Kind;

        public ObjectType Type;
        public Object3D Model = new();
        public Vector Position;
        public float Radius;

        public float BaseRadius;

        public float Angle;
        public bool Shown;

        public int NameIds;

        public int InfocardIds;

        public int ColorKind;

        public int WaypointNumber;

        public Universe.StarSystem? System;

        public float PulseSpeed;

        public float Pulse;

        public uint Id;
        public VisitFlags Visit;
        public TextBlock? Label;

        public float LabelWidth;

        public bool LabelMarked;

        public bool Marked;

        public void SetPulseColor(int value, int alpha)
        {
            float level = (byte)value * (1.0f / 255.0f);
            float opacity = (byte)alpha * (1.0f / 255.0f);
            switch (ColorKind)
            {
                case 0:
                    Model.Color.R = 1.0f;
                    Model.Color.G = level;
                    Model.Color.B = level;
                    Model.Color.Alpha = opacity;
                    break;
                case 1:
                    Model.Color.G = 1.0f;
                    Model.Color.R = level;
                    Model.Color.B = level;
                    Model.Color.Alpha = opacity;
                    break;
                case 2:
                    Model.Color.B = 1.0f;
                    Model.Color.R = level;
                    Model.Color.G = level;
                    Model.Color.Alpha = opacity;
                    break;
                case 3:
                    Model.Color.R = level;
                    Model.Color.G = 1.0f;
                    Model.Color.B = 1.0f;
                    Model.Color.Alpha = opacity;
                    break;
                case 4:
                    Model.SetColor(new Rgba(0xFF, (byte)value, 0xFF, (byte)alpha));
                    break;
                case 5:
                    Model.SetColor(new Rgba(0xFF, 0xFF, (byte)value, (byte)alpha));
                    break;
                case 6:
                    Model.SetColor(new Rgba((byte)value, (byte)value, (byte)value, (byte)alpha));
                    break;
            }
        }
    }

    public class NavMapEntry
    {
        public uint SystemId;
        public Vector Position;

        public int NameIndex;

        public int SystemNameIndex;
    }

    public class NavMapLabel
    {
        public float X;
        public float Y;

        public float Width;
        public float Height;
        internal NavMapObject? _object;
    }

    public class NavMapRing
    {
        public string Nickname = "";
        public Vector Position;
        public string NextRing = "";
        public string PreviousRing = "";
    }

    public class NavMapLane
    {
        public Vector Start;
        public Vector End;
    }

    public class NavMapJump
    {
        internal NavMapObject? _from;
        internal NavMapObject? _destination;

        public int Route;
    }

    public struct NavMapVertex
    {
        public Vector Position;
        public uint Color;
        public float TextureU;
        public float TextureV;
    }

    public struct NavMapColorVertex
    {
        public Vector Position;
        public uint Color;
    }

    public class MapFrame
    {
        public Vector Corner;
        public Vector Size;
    }

    internal static int s_mapMode = ModePhysical;

    internal static int s_reputationFilter = ReputationAll;

    internal static bool s_labelsShown = true;

    internal static global::Liberty.Graphics.RenderPipeline? s_vertexBufferPipeline;

    internal static global::Liberty.Graphics.RenderPipeline? s_indexBufferPipeline;

    internal static global::Liberty.Graphics.RenderPipeline? s_drawPipeline;

    internal static uint s_fieldBuffer = 0;

    internal static uint s_zoneShapeBuffer = 0;

    internal static uint s_laneBuffer = 0;

    internal static uint s_pendingSystem = 0;

    internal static bool s_hasPendingPosition = false;

    internal static Vector s_pendingPosition;

    internal static List<GroupPosition> s_groupPositions = [];

    internal static uint ValueId(FormattedText.Argument? textValue)
    {
        return textValue!.Value is uint bits ? bits : 0;
    }

    internal static VisitFlags GetZoneVisit(Universe.Zone? zone)
    {
        VisitFlags state = VisitFlags.None;
        Player.GetVisitedState(zone!.GetId(), ref state);
        return state | zone.GetVisit();
    }

    internal static void SetTextColor(WindowControl? text, in Rgba color, bool used)
    {
        text!.SetCustomColor(color, used);
    }

    internal static void SetHidden(global::System.ReadOnlySpan<WindowControl?> controls, bool hidden)
    {
        foreach (WindowControl? control in controls)
        {
            control!.SetShown(!hidden);
        }
    }

    internal static void ScaleModel(WindowControl? control, float factor)
    {
        Liberty.Engine.Mathematics.Transform modelTransform = EngineHost.Engine.GetTransform(control!.Object.Instance);
        modelTransform.Orientation.Scale(factor);
        EngineHost.Engine.SetTransform(control.Object.Instance, modelTransform);
    }

    internal static void SetRichText(RichTextWindow? window, RenderDisplayList list)
    {
        window!.Clear();
        window.Append(list);
        window.SetScroll(0, 0);
    }

    internal static void SetRichText(RichTextWindow? window, string? text)
    {
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        RichText.Read(text, (uint)text!.Length, list, false);
        SetRichText(window, list);
        list.Delete();
    }

    internal static void RequestTip(ToolTipInfo tip)
    {
        tip.Position = WindowManager.GetMousePosition() - new Vector(0.0f, 0.03f, 0.0f);
        tip.Offset = new Vector(0.0f, 0.0f, 0.0f);
        tip.HasPosition = true;
        using ToolTipInfo current = new();
        if (Liberty.Client.Screens.ToolTip.GetShownTip(current) && current.TextId == tip.TextId)
        {
            tip.Position = current.Position;
        }
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }

    internal static string SpaceObjectFile(string? model)
    {
        return SpaceObjectsFolder + model + ".3db";
    }

    internal static bool LoadSpaceObject(NavMapObject? @object, string? model)
    {
        string file = SpaceObjectFile(model);
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
        if (!Path.Exists(path))
        {
            return false;
        }
        @object!.Model.Load(file, SpaceObjectsMaterial, true);
        return true;
    }

    internal static float CenterAngle(ObjectType type, float pointX, float pointZ)
    {
        if ((type & (ObjectType.Moon | ObjectType.Planet)) == 0)
        {
            return 0.0f;
        }
        float deltaX = -pointX;
        float deltaZ = -pointZ;
        float length = global::System.MathF.Sqrt(deltaX * deltaX + deltaZ * deltaZ);
        if (length <= 0.0f)
        {
            return 0.0f;
        }
        deltaX /= length;
        deltaZ /= length;
        float angle = global::System.MathF.Acos(deltaX) * (180.0f / MathConstants.Pi);
        if (deltaZ > 0.0f)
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

    internal static void DrawBand(in Vector from, in Vector destination, in Rgba center, in Rgba edge, float width, bool textured)
    {
        double angle = global::System.MathF.Atan2(destination.X - from.X, destination.Y - from.Y) + MathConstants.Pi / 2;
        float sideX = (float)global::System.Math.Sin(angle) * width;
        float sideY = (float)global::System.Math.Cos(angle) * width;
        for (int side = 0; side < 2; side++)
        {
            Vector fromEdge = from;
            Vector destinationEdge = destination;
            fromEdge.X += sideX;
            fromEdge.Y += sideY;
            destinationEdge.X += sideX;
            destinationEdge.Y += sideY;

            OpenGl.Color4ub(center.R, center.G, center.B, center.A);
            if (textured)
            {
                OpenGl.TexCoord2f(0.5f, 0.0f);
            }
            OpenGl.Vertex3fv(from);
            OpenGl.Color4ub(edge.R, edge.G, edge.B, edge.A);
            if (textured)
            {
                OpenGl.TexCoord2f(1.0f, 0.0f);
            }
            OpenGl.Vertex3fv(fromEdge);
            OpenGl.Color4ub(center.R, center.G, center.B, center.A);
            if (textured)
            {
                OpenGl.TexCoord2f(0.5f, 1.0f);
            }
            OpenGl.Vertex3fv(destination);
            if (textured)
            {
                OpenGl.TexCoord2f(0.5f, 1.0f);
            }
            OpenGl.Vertex3fv(destination);
            OpenGl.Color4ub(edge.R, edge.G, edge.B, edge.A);
            if (textured)
            {
                OpenGl.TexCoord2f(1.0f, 1.0f);
            }
            OpenGl.Vertex3fv(destinationEdge);
            if (textured)
            {
                OpenGl.TexCoord2f(1.0f, 0.0f);
            }
            OpenGl.Vertex3fv(fromEdge);

            sideX = -sideX;
            sideY = -sideY;
        }
    }

    internal static bool SelectMesh(ref uint buffer, ref uint vertexStart, bool rebuilt, NavMapColorVertex[]? vertices, int vertexCount, ushort[]? indices, int indexCount, bool textured, ref uint start)
    {
        if (rebuilt || s_vertexBufferPipeline!.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            if (buffer != 0)
            {
                s_vertexBufferPipeline!.DestroyVertexBuffer(buffer);
                buffer = 0;
            }
            global::Liberty.Graphics.VertexFormat format = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse;
            if (textured)
            {
                format |= global::Liberty.Graphics.VertexFormat.Texture1;
            }
            if (s_vertexBufferPipeline.CreateVertexBuffer(format, (uint)vertexCount, 0, out buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }

            global::Liberty.Graphics.VertexBufferDescription vertexDescription = new();
            vertexDescription.Flags = global::Liberty.Graphics.VertexDescriptionFlags.ArrayOfStructures;
            vertexDescription.Positions = vertexDescription.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, 0) };
            vertexDescription.Positions = vertexDescription.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            vertexDescription.Positions = vertexDescription.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapColorVertex>() };
            vertexDescription.Colors = vertexDescription.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            vertexDescription.Colors = vertexDescription.Colors with { Size = sizeof(uint) };
            vertexDescription.Colors = vertexDescription.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapColorVertex>() };
            vertexDescription.Format = format;
            vertexDescription.VertexCount = vertexCount;
            vertexStart = 0;
            if (s_vertexBufferPipeline.CopyVertices(buffer, ref vertexStart, vertexDescription, 0, (uint)vertexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
            if (s_vertexBufferPipeline.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
        }
        start = 0;
        if (s_indexBufferPipeline!.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref start, indices, (uint)indexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        return s_indexBufferPipeline.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, vertexStart) == global::Liberty.Graphics.GraphicsResult.Ok;
    }

    internal static bool SelectMesh(ref uint buffer, ref uint vertexStart, bool rebuilt, NavMapVertex[]? vertices, int vertexCount, ushort[]? indices, int indexCount, bool textured, ref uint start)
    {
        if (rebuilt || s_vertexBufferPipeline!.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            if (buffer != 0)
            {
                s_vertexBufferPipeline!.DestroyVertexBuffer(buffer);
                buffer = 0;
            }
            global::Liberty.Graphics.VertexFormat format = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse;
            if (textured)
            {
                format |= global::Liberty.Graphics.VertexFormat.Texture1;
            }
            if (s_vertexBufferPipeline.CreateVertexBuffer(format, (uint)vertexCount, 0, out buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }

            global::Liberty.Graphics.VertexBufferDescription vertexDescription = new();
            vertexDescription.Flags = global::Liberty.Graphics.VertexDescriptionFlags.ArrayOfStructures;
            vertexDescription.Positions = vertexDescription.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, 0) };
            vertexDescription.Positions = vertexDescription.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            vertexDescription.Positions = vertexDescription.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            vertexDescription.Colors = vertexDescription.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            vertexDescription.Colors = vertexDescription.Colors with { Size = sizeof(uint) };
            vertexDescription.Colors = vertexDescription.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            vertexDescription.MapCoordinates[0] = vertexDescription.MapCoordinates[0] with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() + sizeof(uint))
            };
            vertexDescription.MapCoordinates[0] = vertexDescription.MapCoordinates[0] with { Size = 2 * sizeof(float) };
            vertexDescription.MapCoordinates[0] = vertexDescription.MapCoordinates[0] with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            vertexDescription.Format = format;
            vertexDescription.VertexCount = vertexCount;
            vertexStart = 0;
            if (s_vertexBufferPipeline.CopyVertices(buffer, ref vertexStart, vertexDescription, 0, (uint)vertexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
            if (s_vertexBufferPipeline.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
        }
        start = 0;
        if (s_indexBufferPipeline!.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref start, indices, (uint)indexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        return s_indexBufferPipeline.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, vertexStart) == global::Liberty.Graphics.GraphicsResult.Ok;
    }

    internal static bool FindDockingObject(Universe.StarSystem? system, uint @base, ref Vector position)
    {
        Universe.StarSystem.SystemObject systemObject = new();
        uint count = system!.GetObjectCount();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (system.GetObject((int)objectIndex, systemObject) && systemObject.DockWith == @base)
            {
                position = systemObject.Position;
                return true;
            }
        }
        return false;
    }

    internal static Vector GetBasePosition(uint @base, uint systemId)
    {
        Universe.StarSystem? system = Universe.GetSystem(systemId);
        if (system != null)
        {
            Vector position = default;
            if (FindDockingObject(system, @base, ref position))
            {
                return position;
            }
            int infocard = 0;
            if (NeuroNetHelp.FindMissionSolar(@base, ref position, ref infocard))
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

    internal static readonly Vector s_paneOffset = new(0.005f, 0.048f, 0.0f);

    internal static void RequestGroupPositions()
    {
        ClientMain.Server!.RequestGroupPositions(Player.ClientId);
    }

    internal static float MarkerReach(float reach, bool panning, float zoom, float mapReach, float moveStartReach, float moveReachChange, float moveProgress)
    {
        if (!panning)
        {
            return ZoomedReach(reach, zoom);
        }
        float from = ZoomedReach(reach, mapReach / moveStartReach);
        float endReach = ZoomedReach(reach, mapReach / (moveReachChange + moveStartReach));
        return (endReach - from) * moveProgress + from;
    }

    internal static bool IsPlayerSystem(NavMapObject? @object)
    {
        return Player.GetSystem() == @object!.System!.GetId();
    }

    internal static bool OnWaypointRoute(NavMapObject? @object)
    {
        if (IsPlayerSystem(@object))
        {
            return true;
        }
        int count = Player.GetWaypointCount();
        for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
        {
            if (Player.GetWaypoint(waypointIndex)!.SystemId == @object!.System!.GetId())
            {
                return true;
            }
        }
        return false;
    }

    internal static void SetOverlayStates()
    {
        OpenGl.Disable(OpenGl.Lighting);
        OpenGl.Disable(OpenGl.DepthTest);
        OpenGl.Disable(OpenGl.CullFace);
        OpenGl.Disable(OpenGl.Texture2D);
        OpenGl.Enable(OpenGl.Blend);
        OpenGl.BlendFunction(OpenGl.SourceAlpha, OpenGl.OneMinusSourceAlpha);
    }

    internal static void SetOverlayTransform(in Matrix3 orientation, float depth)
    {
        OpenGl.WorldTransform(null, new Liberty.Engine.Mathematics.Transform(orientation, new Vector(0.0f, 0.0f, depth)));
    }

    internal static Liberty.Engine.Mathematics.Transform GetZoneTransform(Universe.Zone? zone, float scale)
    {
        Liberty.Engine.Mathematics.Transform zoneTransform = zone!.GetTransform();
        zoneTransform.Translation.X *= scale;
        zoneTransform.Translation.Z *= scale;
        zoneTransform.Translation.Y = 0.0f;
        return zoneTransform;
    }

    internal static Vector CirclePoint(in Liberty.Engine.Mathematics.Transform circleTransform, float radius, float angle)
    {
        return circleTransform * new Vector(global::System.MathF.Sin(angle) * radius, 0.0f, global::System.MathF.Cos(angle) * radius);
    }

    internal static Vector EdgePoint(Universe.Zone? zone, in Liberty.Engine.Mathematics.Transform zoneTransform, float scale, float angle)
    {
        Vector direction = new(global::System.MathF.Sin(angle), 0.0f, global::System.MathF.Cos(angle));
        direction *= zone!.GetEdgeDistance(direction) * scale;
        return direction + zoneTransform.Translation;
    }

    internal static void BoxCorners(in Liberty.Engine.Mathematics.Transform zoneTransform, Vector size, global::System.Span<Vector> points)
    {
        size *= 0.5f;
        points[0] = zoneTransform * size;
        points[1] = zoneTransform * new Vector(-size.X, size.Y, size.Z);
        points[2] = zoneTransform * new Vector(-size.X, size.Y, -size.Z);
        points[3] = zoneTransform * new Vector(size.X, size.Y, -size.Z);
    }

    internal static void CylinderCorners(in Liberty.Engine.Mathematics.Transform zoneTransform, in Vector size, global::System.Span<Vector> points)
    {
        points[0] = zoneTransform * new Vector(size.X, size.Y, 0.0f);
        points[1] = zoneTransform * new Vector(-size.X, size.Y, 0.0f);
        points[2] = zoneTransform * new Vector(-size.X, -size.Y, 0.0f);
        points[3] = zoneTransform * new Vector(size.X, -size.Y, 0.0f);
    }

    internal static void ScatterPoint(ref Vector point)
    {
        int bits = FloatToInt(point.X);
        point.X += (float)(((bits & 0xFF) - 0x80) * 32);
        point.Y += (float)((((bits >> 8) & 0xFF) - 0x80) * 32);
    }
}
