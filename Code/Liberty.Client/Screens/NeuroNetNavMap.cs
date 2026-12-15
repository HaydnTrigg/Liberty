using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Files.Text;
using Liberty.Game.Common;
using Liberty.Game.Content;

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

    private List<NavMapObject> _objects = [];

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

    private NavMapView _nextView;

    private ObjectTypeSet _shownTypes;
    private NavMapObject? _playerMarker;

    private NavMapObject?[] _waypointMarks = new NavMapObject?[Player.MaxWaypoints];

    private NavMapObject?[] _objectiveMarks = new NavMapObject?[MaxObjectiveMarks];

    private NavMapView _view;

    private bool _dragging;

    private bool _dragged;
    private int _dragX;
    private int _dragY;

    private Universe.StarSystem? _shownSystem;

    private Universe.StarSystem ShownSystem => _shownSystem ?? throw new InvalidOperationException("The map shows no star system.");

    private float _markerRadius;

    private float _routeMarkHalfRadius;
    private List<NavMapJump> _jumps = [];

    private Vector _mapModelPosition;

    private Vector _zoomedViewMapPosition;
    private bool _resourcesLoaded;

    private BaseId? _cachedPositionBase;

    private Vector _cachedBasePosition;
    private List<NavMapLane> _lanes = [];
    private List<NavMapRing> _rings = [];
    private List<NavMapLabel> _labels = [];

    private Universe.StarSystem? _requestedSystem;

    private bool _layoutPending;

    private bool _drawn;
    private ShapeMap _shapes = new();

    private Object3D _groupMarker = new();

    private bool _fading;

    private Vector _popupSystemPoint;

    private Vector _popupWindowPoint;

    private float _zoomTargetAcross;

    private float _zoomTargetDown;
    private bool _popupOpen;

    private Object3D[] _digitModels = Arrays.New<Object3D>(DigitCount);

    private int _hoveredRow;

    private int _firstRowEntry;


    private List<uint> _objectiveZones = [];

    private Shape?[] _fieldShapes = new Shape?[FieldShapeCount];

    private List<Universe.Zone> _fieldZones = [];

    private int _cachedObjectiveHash;

    private Vector _cachedObjectivePosition;

    private SystemId _cachedObjectiveSystem;
    private float _blinkTime;

    private bool _blink;

    private bool _panelsShown;

    private float _unlitPickTime;

    private int _unlitSystemIndex;

    private bool _showObjectives;
    private Shape? _waypathShape;

    private Shape?[] _laneFrameShapes = new Shape?[LaneFrameCount];

    private Object3D _legendModel = new();


    private bool _markerHeld;

    private float _noBestPathTime;

    private float _groupRequestTime;

    private int _laneFrame;
    private float _laneTime;

    private int _listedWaypointCount;

    private EngineCamera _mapCamera = new();
    private readonly NavMapVertex[] _laneVertices = new NavMapVertex[MaxLaneVertices];
    private readonly ushort[] _laneIndices = new ushort[MaxLaneIndices];
    private int _laneVertexCount;
    private int _laneIndexCount;
    private uint _laneVertexStart;

    private Vector _lanePan;
    private float _laneZoom;
    private SystemId _laneSystem;
    private int _laneCount;
    private readonly NavMapVertex[] _fieldVertices = new NavMapVertex[MaxFieldVertices];
    private readonly ushort[] _fieldIndices = new ushort[MaxFieldIndices];
    private int _fieldVertexCount;

    private int[] _fieldBatchStart = new int[MaxFieldBatches];

    private int[] _fieldBatchIndexCount = new int[MaxFieldBatches];

    private int[] _fieldBatchTexture = new int[MaxFieldBatches];
    private int _fieldBatchCount;
    private int _fieldIndexCount;

    private float _fieldRecountTime;

    private int _shownFieldCount;
    private uint _fieldVertexStart;

    private Vector _fieldPan;
    private float _fieldZoom;
    private SystemId _fieldSystem;
    private readonly NavMapColorVertex[] _zoneShapeVertices = new NavMapColorVertex[MaxZoneShapeVertices];
    private readonly ushort[] _zoneShapeIndices = new ushort[MaxZoneShapeIndices];
    private int _zoneShapeVertexCount;
    private int _zoneShapeIndexCount;

    private Vector _zoneShapePan;
    private float _zoneShapeZoom;
    private SystemId _zoneShapeSystem;
    private NavMapReputationFilter _zoneShapeFilter;
    private NavMapMode _zoneShapeMode;

    private float _zoneShapeRecountTime;

    private int _shownZoneShapeCount;
    private uint _zoneShapeVertexStart;

    private bool _isBriefingMap;

    private SystemId[] _hiddenSystems = new SystemId[4];


    private NavMapMode _previousMode;

    private float _navMapScale;




    private bool _listSortedByName;

    private List<NavMapEntry> _entries = [];

    private List<WString> _entryNames = [];

    private List<WString> _entrySystemNames = [];
    private bool _listBuilt;

    private int _firstListEntry;


    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The navigation map has no controls."); set; }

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
        _nextView = NavMapView.Universe;
        _shownTypes = ObjectTypeSet.Solars.Except([ObjectType.NonTargetable]).Union([ObjectType.Capital, ObjectType.Asteroid]);
        _playerMarker = null;
        _view = NavMapView.System;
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
        _cachedPositionBase = null;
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
        _cachedObjectiveSystem = SystemId.None;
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
        _laneSystem = SystemId.None;
        _laneCount = 0;
        _fieldVertexCount = 0;
        _fieldBatchCount = 0;
        _fieldIndexCount = 0;
        _fieldRecountTime = RecountTime;
        _shownFieldCount = 0;
        _fieldVertexStart = 0;
        _fieldPan = new Vector(0.0f, 0.0f, 0.0f);
        _fieldZoom = -1.0f;
        _fieldSystem = SystemId.None;
        _zoneShapeVertexCount = 0;
        _zoneShapeIndexCount = 0;
        _zoneShapePan = new Vector(0.0f, 0.0f, 0.0f);
        _zoneShapeZoom = -1.0f;
        _zoneShapeSystem = SystemId.None;
        _zoneShapeFilter = NavMapReputationFilter.None;
        _zoneShapeMode = NavMapMode.None;
        _zoneShapeRecountTime = RecountTime;
        _shownZoneShapeCount = 0;
        _zoneShapeVertexStart = 0;
        _isBriefingMap = false;
        _previousMode = NavMapMode.Physical;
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
            ClientMain.Server.RequestGroupPositions(Player.ClientId);
        }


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
        foreach (NavMapObject @object in _objects)
        {
            @object.Delete();
        }
        _objects.Clear();
        global::System.Array.Clear(_waypointMarks);
        global::System.Array.Clear(_objectiveMarks);
    }

    private void RefreshVisit(NavMapObject @object)
    {
        if (@object.VisitId == 0)
        {
            return;
        }
        VisitState state = default;
        Player.GetVisitedState(@object.VisitId, ref state);
        @object.Visit |= state;
        @object.Shown = @object.Visit.HasFlag(VisitState.Seen);
    }

    private bool IsHidden(Universe.StarSystem? system)
    {
        if (system == null)
        {
            return true;
        }
        SystemId id = system.GetId();
        foreach (SystemId hidden in _hiddenSystems)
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
            Controls.SystemTitle.ReplaceTextIds(IdsHiddenSystem);
            return;
        }
        string text = "";
        ResourceStrings.Load(ShownSystem.GetName(), ref text, NeuroNet.BufferSize);
        text = text.ToUpperInvariant();
        Controls.SystemTitle.ReplaceText(text);
    }

    private static float[] s_rowFrameY = new float[] { 0.181f, 0.046f, -0.089f };

    private static string[] s_legendLabelNames = new string[] { "NavMapHostileLabel", "NavMapFriendlyLabel", "NavMapNeutralLabel", "NavMapPlayerShipLabel", "NavMapMissionWaypointsLabel" };

    private static float[] s_legendLabelY = new float[] { 0.194f, 0.09f, 0.14f, -0.047f, -0.198f };

    private static StringId[] s_legendLabelIds = [(StringId)0x553, (StringId)0x555, (StringId)0x556, (StringId)0x557, (StringId)0x3AF];

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        _isBriefingMap = MissionBriefing.IsOpeningMap();
        SetModel("Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp", null);
        Controls = new ControlSet(this);
        UpdateRouteButtons();
        ListRows();
        UpdateJumps();
        ClosePopup();
        ShowMission();
        ListRows();
        if (Player.GetObjectiveCount() > 0)
        {
            s_mapMode = NavMapMode.Missions;
        }
        else if (s_mapMode == NavMapMode.Infocard || s_mapMode == NavMapMode.Bases)
        {
            s_mapMode = NavMapMode.Physical;
        }
        Controls.LabelButton.SetSelected(s_labelsShown);
        SetMode(s_mapMode);
        SelectReputationFilter(s_reputationFilter);
        Hide();
        SetOffset(new Vector(0.624f, -0.23f, -0.22f));
        MoveTo(Transform.Translation);
        return base.Setup(parent, setup);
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
        EngineHost.Engine.UpdateInstance(_systemViewMap.Instance, 0.0f);

        EngineHost.Engine.SetPosition(_zoomedViewMap.Instance, _mapModelPosition);
        EngineHost.Engine.UpdateInstance(_zoomedViewMap.Instance, 0.0f);

        EngineHost.Engine.SetPosition(_universeMap.Instance, _mapModelPosition);
        mapTransform = EngineHost.Engine.GetTransform(_universeMap.Instance);
        mapTransform.Orientation[0, 0] *= 1.175f;
        mapTransform.Orientation[1, 1] *= 1.5f;
        EngineHost.Engine.SetTransform(_universeMap.Instance, mapTransform);
        EngineHost.Engine.UpdateInstance(_universeMap.Instance, 0.0f);

        _shapes.Load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NavMapTextures.ini", global::Liberty.Files.FileSystems.DataFolder.Files);
        for (int shapeIndex = 0; shapeIndex < FieldShapeCount; shapeIndex++)
        {
            _fieldShapes[shapeIndex] = _shapes.FindShape(s_fieldShapeNames[shapeIndex]);
        }
        _waypathShape = _shapes.FindShape("nav_waypathtexture");
        for (int frameIndex = 0; frameIndex < LaneFrameCount; frameIndex++)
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
        if (_view != NavMapView.Universe)
        {
            if (s_pendingSystem != SystemId.None)
            {
                _shownSystem = Universe.GetSystem(s_pendingSystem);
                s_pendingSystem = SystemId.None;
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
        SetHidden([Controls.UniverseButton, Controls.LabelButton, Controls.PhysicalButton, Controls.PoliticalButton,
            Controls.PatrolButton, Controls.MissionButton, Controls.MineableButton, Controls.ModeTitle,
            Controls.LegendButton, Controls.BasesButton, Controls.ReputationButtons[0], Controls.ReputationButtons[1],
            Controls.ReputationButtons[2]], true);
        Update();
    }

    private void AddPlayerMarker()
    {
        Vector position = default;
        float heading = 0.0f;
        GetPlayerPlace(ref position, ref heading);
        _playerMarker = AddObject(NavMapObjectKind.Player, ObjectType.None, position, _markerRadius, "NNM_SM_INFO_POSITION", IdsPlayerPosition, StringId.None,
            heading, ObjectId.None, default);
        if (_playerMarker != null)
        {
            _playerMarker.Pulse = -1.0f;
            if (_view != NavMapView.Universe && ShownSystem.GetId() != Player.GetSystem())
            {
                _playerMarker.Shown = false;
            }
        }

        for (int digitIndex = 0; digitIndex < DigitCount; digitIndex++)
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

            NavMapObject? @object = AddObject(NavMapObjectKind.Solar, ObjectType.Sun, position, radius, "NAV_star", system.GetName(),
                system.GetIdsInfo(), 0.0f, ObjectId.None, system.GetVisit());
            if (@object == null)
            {
                continue;
            }
            @object.System = system;
            @object.PulseColor = (PulseColor)GameRandom.Next(7);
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
        uint count = ShownSystem.GetObjectCount();
        if (IsHidden(_shownSystem))
        {
            count = 0;
        }
        _navMapScale = ShownSystem.GetNavMapScale();

        Universe.StarSystem.SystemObject systemObject = new();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (!ShownSystem.GetObject((int)objectIndex, systemObject))
            {
                continue;
            }
            Archetype.Solar? solar = Archetype.GetSolar(systemObject.ArchetypeId);
            if (solar == null)
            {
                continue;
            }

            ObjectType type = solar.Type;
            if (type == ObjectType.TradelaneRing)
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
            if (!_shownTypes.Contains(type) || type == ObjectType.Asteroid)
            {
                continue;
            }

            ArchetypeClient.Solar cli = solar.RequireClientObject<ArchetypeClient.Solar>();
            float angle = CenterAngle(type, systemObject.Position.X, systemObject.Position.Z);
            NavMapObject? mapObject = AddObject(NavMapObjectKind.Solar, type, systemObject.Position * _navMapScale, solar.SolarRadius,
                cli.ShapeName, systemObject.IdsName, systemObject.IdsInfo, angle, ObjectId.FromNickname(systemObject.Nickname), systemObject.Visit);
            if (mapObject == null)
            {
                continue;
            }
            if (type == ObjectType.Sun)
            {
                mapObject.Model.Color.Alpha = 0.99f;
            }
            if (systemObject.GotoSystem != SystemId.None)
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
        if (_view == NavMapView.Universe)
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

    private Vector GetBasePosition(BaseId @base, Universe.StarSystem? system)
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
            StringId solarInfocard = StringId.None;
            if (NeuroNetHelp.FindMissionSolar(@base, ref position, ref solarInfocard))
            {
                return position;
            }
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    private NavMapObject? AddObject(NavMapObjectKind kind, ObjectType type, in Vector position, float radius, string model, StringId ids, StringId infocardIds, float angle, ObjectId objectId, VisitState visit)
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
        @object.MarkNumber = 0;
        @object.WaypointNumber = 0;
        @object.System = null;
        @object.ObjectId = objectId;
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
        if (_view == NavMapView.System || _view == NavMapView.Universe)
        {
            point.X = mouse.X / (_mapSize.X * 0.5f) * MapReach;
            point.Z = -(mouse.Y / (_mapSize.Y * 0.5f)) * MapReach;
            point.Y = 0.0f;
            return true;
        }
        if (_view == NavMapView.Zoomed)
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
        WindowControl[] panels =
        [
            Controls.RightWindow, Controls.LeftWindow, Controls.MissionTitle, Controls.MissionText,
            Controls.ClearWaypointsButton, Controls.ClearWaypointsText, Controls.AbortButton, Controls.AbortText,
            Controls.AbortYesButton, Controls.AbortYesText, Controls.AbortNoButton, Controls.AbortNoText,
            Controls.RowScroll
        ];
        foreach (WindowControl window in panels)
        {
            if (window.Visible)
            {
                window.Draw();
            }
        }
        if (Controls.Briefing is { } briefing)
        {
            briefing.Text.Draw();
            briefing.ContinueButton.Draw();
            briefing.ContinueText.Draw();
        }
        for (int rowIndex = 0; rowIndex < InfoRowCount; rowIndex++)
        {
            if (Controls.RowFrames[rowIndex].Visible && rowIndex != _hoveredRow)
            {
                Controls.RowFrames[rowIndex].Draw();
            }
            if (Controls.RowTexts[rowIndex].Visible)
            {
                Controls.RowTexts[rowIndex].Draw();
            }
        }
        for (int rowIndex = 0; rowIndex < InfoRowCount; rowIndex++)
        {
            if (Controls.RowFrames[rowIndex].Visible && rowIndex == _hoveredRow)
            {
                Controls.RowFrames[rowIndex].Draw();
            }
        }
        WireControls.ShareSides(Controls.RowFrames, InfoRowCount);
        if (((IButtonMover)this).IsActive() || (!_panelsShown && Controls.ClearWaypointsButton.Visible))
        {
            NeuroNet.FlushControls();
        }
        DrawModel();

        global::System.Span<int> viewport = stackalloc int[4];
        OpenGl.GetViewport(viewport);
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

        if (s_mapMode != NavMapMode.Infocard && s_mapMode != NavMapMode.Bases && s_mapMode != NavMapMode.Legend)
        {
            if (_view == NavMapView.Universe)
            {
                RenderHost.Renderer.RenderInstance(_mapCamera, _universeMap.Instance, 1.0f, MapRenderOptions, null, null);
            }
            if (_view == NavMapView.System || (_nextView == NavMapView.System && _view != NavMapView.Universe))
            {
                RenderHost.Renderer.RenderInstance(_mapCamera, _systemViewMap.Instance, 1.0f, MapRenderOptions, null, null);
            }
            if (_view == NavMapView.Zoomed || _nextView == NavMapView.Zoomed)
            {
                RenderHost.Renderer.RenderInstance(_mapCamera, _zoomedViewMap.Instance, 1.0f, MapRenderOptions, null, null);
            }
            if (_view == NavMapView.Universe)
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
            EngineHost.Engine.UpdateInstance(_systemViewMap.Instance, 0.0f);
            RenderHost.Renderer.RenderInstance(_mapCamera, _systemViewMap.Instance, 1.0f, MapRenderOptions, null, null);
            EngineHost.Engine.SetTransform(_systemViewMap.Instance, saved);
            EngineHost.Engine.UpdateInstance(_systemViewMap.Instance, 0.0f);
            if (s_mapMode == NavMapMode.Legend)
            {
                if (_legendModel.Instance == -1)
                {
                    _legendModel.Load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legend.3db", null, false);
                    EngineHost.Engine.SetPosition(_legendModel.Instance, _mapModelPosition);
                    Transform scaled = EngineHost.Engine.GetTransform(_legendModel.Instance);
                    scaled.Orientation[0, 0] *= 1.175f;
                    scaled.Orientation[1, 1] *= 1.5f;
                    EngineHost.Engine.SetTransform(_legendModel.Instance, scaled);
                    EngineHost.Engine.UpdateInstance(_legendModel.Instance, 0.0f);
                }
                RenderHost.Renderer.RenderInstance(_mapCamera, _legendModel.Instance, 1.0f, MapRenderOptions, null, null);
            }
        }
        if (_fading)
        {
            _systemViewMap.SetColor(new Rgba(255, 255, 255, (byte)FloatToInt(_moveProgress * 255.0f)));
            RenderHost.Renderer.RenderInstance(_mapCamera, _systemViewMap.Instance, 1.0f, MapRenderOptions, null, null);
            _systemViewMap.SetColor(new Rgba(255, 255, 255, 255));
        }

        OpenGl.SetViewport(viewport[0], viewport[1], viewport[2], viewport[3]);
        OpenGl.SetCamera(WindowManager.Camera);
        if (_view != NavMapView.Universe && s_labelsShown)
        {
            DrawLabels();
        }
        if (Controls.PopupBridge.Visible)
        {
            NeuroNet.FlushControls();
        }
        _drawn = true;

        WindowControl[] controls =
        [
            Controls.UniverseButton, Controls.LabelButton, Controls.ShipButton, Controls.CloseButton,
            Controls.NoBestPathText, Controls.PhysicalButton, Controls.LegendButton, Controls.BasesButton,
            Controls.PoliticalButton, Controls.HouseLabels[0], Controls.HouseLabels[1], Controls.HouseLabels[2],
            Controls.HouseLabels[3], Controls.PatrolButton, Controls.MissionButton, Controls.MineableButton,
            Controls.ModeTitle, Controls.ReputationButtons[0], Controls.ReputationButtons[1],
            Controls.ReputationButtons[2], Controls.ZoomInButton, Controls.ZoomOutButton, Controls.InfoButton,
            Controls.ClearWaypointButton, Controls.PopupBridge, Controls.SetWaypointButton, Controls.BestPathButton,
            Controls.JumpToSystemButton, Controls.SelectObjectButton, Controls.Infocard, Controls.CloseInfocardButton,
            Controls.CloseInfocardText
        ];
        foreach (WindowControl window in controls)
        {
            if (window.Visible)
            {
                window.Draw();
            }
        }
        foreach (WindowControl label in Controls.GridColumns)
        {
            if (label.Visible)
            {
                label.Draw();
            }
        }
        foreach (WindowControl label in Controls.GridRows)
        {
            if (label.Visible)
            {
                label.Draw();
            }
        }

        if (s_mapMode == NavMapMode.Bases)
        {
            Vector direction = MouseRay.PixelToWorld(WindowManager.Camera, Mouse.Position.X, Mouse.Position.Y);
            direction.Normalize();
            for (int rowIndex = 0; rowIndex < ListRowCount; rowIndex++)
            {
                if (!Controls.ListNameTexts[rowIndex].Visible || !Controls.ListSystemTexts[rowIndex].Visible)
                {
                    continue;
                }
                Rgba color = InterfaceColors.LightBlue;
                if (Controls.ListNameTexts[rowIndex].HitTest(direction) || Controls.ListSystemTexts[rowIndex].HitTest(direction))
                {
                    color = InterfaceColors.Blink();
                }
                SetTextColor(Controls.ListNameTexts[rowIndex], color, true);
                SetTextColor(Controls.ListSystemTexts[rowIndex], color, true);
                Controls.ListNameTexts[rowIndex].Draw();
                Controls.ListSystemTexts[rowIndex].Draw();
            }
            if (Controls.ListScroll.Visible)
            {
                Controls.ListScroll.Draw();
            }
            for (int headerIndex = 0; headerIndex < 2; headerIndex++)
            {
                if (!Controls.ListHeaders[headerIndex].Visible)
                {
                    continue;
                }
                Rgba color = InterfaceColors.LightBlue;
                if (_listSortedByName == (headerIndex == 0))
                {
                    color = InterfaceColors.Yellow;
                }
                else if (Controls.ListHeaders[headerIndex].HitTest(direction))
                {
                    color = InterfaceColors.Blink();
                }
                SetTextColor(Controls.ListHeaders[headerIndex], color, true);
                Controls.ListHeaders[headerIndex].Draw();
            }
        }
        if (s_mapMode == NavMapMode.Legend)
        {
            foreach (TextControl label in Controls.LegendLabels)
            {
                label.Draw();
            }
        }
        else if (s_mapMode != NavMapMode.Infocard && s_mapMode != NavMapMode.Bases && Controls.SystemTitle.Visible)
        {
            Controls.SystemTitle.Draw();
        }
    }

    private void DrawObjects()
    {
        ObjectId target = ObjectId.None;
        if (!Player.IsDocked())
        {
            ClientGameObject? player = Space.GetPlayer();
            if (player != null)
            {
                SpaceObject? targeted = ((ClientShip)player).CommonShip().GetTarget();
                if (targeted != null)
                {
                    target = targeted.GetId();
                }
            }
        }

        foreach (NavMapObject @object in _objects)
        {
            if (!@object.Shown)
            {
                continue;
            }
            if (!_moving)
            {
                if (_view == NavMapView.System)
                {
                    if (@object.Radius * _navMapScale < SmallestDrawnRadius)
                    {
                        continue;
                    }
                }
                else if (_view == NavMapView.Zoomed)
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
            if (_drawn && _blink && @object.Kind == NavMapObjectKind.Player)
            {
                continue;
            }
            if (_drawn && _blink && @object.Kind == NavMapObjectKind.Solar && target != ObjectId.None && @object.ObjectId == target)
            {
                continue;
            }
            if (_drawn && @object.Kind == NavMapObjectKind.Objective && @object.MarkNumber == null)
            {
                continue;
            }

            int instance = @object.Model.Instance;
            if (!_drawn || (@object.Kind != NavMapObjectKind.Waypoint && @object.Kind != NavMapObjectKind.Objective))
            {
                RenderHost.Renderer.RenderInstance(_mapCamera, instance, 1.0f, ObjectRenderOptions, null, null);
                continue;
            }

            int number = @object.MarkNumber ?? 0;
            if (number == 0)
            {
                Transform saved = EngineHost.Engine.GetTransform(instance);
                Transform scaled = saved;
                scaled.Orientation.Scale(0.4f);
                EngineHost.Engine.SetTransform(instance, scaled);
                EngineHost.Engine.UpdateInstance(instance, 0.0f);
                RenderHost.Renderer.RenderInstance(_mapCamera, instance, 1.0f, ObjectRenderOptions, null, null);
                EngineHost.Engine.SetTransform(instance, saved);
                EngineHost.Engine.UpdateInstance(instance, 0.0f);
                continue;
            }

            RenderHost.Renderer.RenderInstance(_mapCamera, instance, 1.0f, ObjectRenderOptions, null, null);
            Vector position = EngineHost.Engine.GetPosition(instance);
            if (number < 10)
            {
                int digit = _digitModels[number].Instance;
                EngineHost.Engine.SetPosition(digit, position);
                EngineHost.Engine.UpdateInstance(digit, 0.0f);
                RenderHost.Renderer.RenderInstance(_mapCamera, digit, 1.0f, ObjectRenderOptions, null, null);
            }
            else
            {
                int tens = _digitModels[number / 10].Instance;
                EngineHost.Engine.SetPosition(tens, new Vector(position.X - DigitOffset, position.Y, position.Z));
                EngineHost.Engine.UpdateInstance(tens, 0.0f);
                RenderHost.Renderer.RenderInstance(_mapCamera, tens, 1.0f, ObjectRenderOptions, null, null);
                int ones = _digitModels[number % 10].Instance;
                EngineHost.Engine.SetPosition(ones, new Vector(position.X + DigitOffset, position.Y, position.Z));
                EngineHost.Engine.UpdateInstance(ones, 0.0f);
                RenderHost.Renderer.RenderInstance(_mapCamera, ones, 1.0f, ObjectRenderOptions, null, null);
            }
        }
    }

    public override void Update()
    {
        base.Update();
        ((IButtonMover)this).UpdateMoves();
        UpdatePanels();

        bool shown = ShownSystem.GetId() != Player.GetSystem() || _view == NavMapView.Universe;
        if (_moving)
        {
            shown = false;
        }
        if (shown != Controls.ShipButton.Visible)
        {
            Controls.ShipButton.SetShown(shown);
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
            if (_requestedSystem == _shownSystem && (_view == NavMapView.Zoomed || _view == NavMapView.System))
            {
                _requestedSystem = null;
            }
            else if (_view == NavMapView.System || _view == NavMapView.Zoomed)
            {
                SetMode(NavMapMode.Physical);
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
                foreach (NavMapObject @object in _objects)
                {
                    if (@object.System == _requestedSystem)
                    {
                        _shownSystem = @object.System;
                        BeginFade(NavMapView.System);
                        InterfaceSound.PlayOrRestart(InterfaceSoundId.NavMapFade);
                        break;
                    }
                }
            }
        }

        bool moved = false;
        float deltaTime = (float)FrameTiming.GetDelta();

        if (!Liberty.Client.Screens.ToolTip.IsRequested() && s_mapMode != NavMapMode.Legend && s_mapMode != NavMapMode.Infocard && s_mapMode != NavMapMode.Bases)
        {
            Vector point = default;
            if (GetMousePoint(ref point))
            {
                NavMapObject? @object = FindObject(point, false);
                if (@object != null)
                {
                    using ToolTipInfo tip = new();
                    tip.TextId = @object.NameIds;
                    tip.Id = ToolTipObjectId(@object);
                    if (tip.TextId != StringId.None)
                    {
                        RequestTip(tip);
                    }
                }
                else if (_view != NavMapView.Universe)
                {
                    int reputation = FindGroupMember(point);
                    if (reputation != -1)
                    {
                        ReputationGroupId affiliation = default;
                        if (!Reputation.Vibe.GetAffiliation(reputation, ref affiliation, false) ||
                            affiliation == ReputationGroupId.None)
                        {
                            FormattedText first = new();
                            FormattedText last = new();
                            string? name = null;
                            if (Reputation.Vibe.GetName(reputation, first, last, ref name))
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
                        Universe.Zone? zone = FindZone(ShownSystem, point / _navMapScale, true, false);
                        if (zone != null)
                        {
                            using ToolTipInfo tip = new();
                            tip.TextId = zone.GetName();
                            tip.Id = ToolTipObjectId(zone);
                            if (tip.TextId != StringId.None)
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
            if (!_moving && Mouse.LeftDown)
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

        if (_view != NavMapView.Universe)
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
                if (_nextView == NavMapView.Universe)
                {
                    _fading = false;
                    if (_view == NavMapView.Universe)
                    {
                        SetViewTextColor(InterfaceColors.LightBlue, false);
                        ShowMission();
                    }
                    else
                    {
                        _zoom = 1.0f;
                        ToUniverseView();
                        BeginFade(NavMapView.Universe);
                    }
                    return;
                }
                if (_nextView == NavMapView.System && _view != NavMapView.Zoomed)
                {
                    _fading = false;
                    if (_view == NavMapView.System)
                    {
                        SetViewTextColor(InterfaceColors.LightBlue, false);
                        ShowMission();
                    }
                    else
                    {
                        ToSystemView();
                        ShowSystemTitle();
                        BeginFade(NavMapView.System);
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
                if (_nextView != NavMapView.Universe)
                {
                    if (_view == NavMapView.Zoomed)
                    {
                        PlaceZoomedMap(_view, 1.0f - easedProgress);
                        PlaceZoomedMap(_nextView, easedProgress);
                    }
                    else if (_view == NavMapView.System)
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
            Controls.NoBestPathText.Show();
            _noBestPathTime = 8.0f;
        }
        if (_noBestPathTime > 0.0f)
        {
            _noBestPathTime -= (float)FrameTiming.GetDelta();
            if (_noBestPathTime <= 0.0f)
            {
                Controls.NoBestPathText.Hide();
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
        SetTextColor(Controls.SystemTitle, color, used);
        foreach (WindowControl label in Controls.HouseLabels)
        {
            SetTextColor(label, color, used);
        }
        foreach (WindowControl label in Controls.GridColumns)
        {
            SetTextColor(label, color, used);
        }
        foreach (WindowControl label in Controls.GridRows)
        {
            SetTextColor(label, color, used);
        }
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
            case ControlNotification.Clicked:
                if (message == ControlNotification.ScrollChanged)
                {
                    if (sender == Controls.RowScroll)
                    {
                        _firstRowEntry = value;
                        ListRows();
                        return true;
                    }
                    if (sender == Controls.ListScroll)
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
                for (int rowIndex = 0; rowIndex < InfoRowCount; rowIndex++)
                {
                    if (sender == Controls.RowFrames[rowIndex])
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
        if (control == Controls.UniverseButton)
        {
            if (_moving)
            {
                return false;
            }
            BeginFade(NavMapView.Universe);
            InterfaceSound.PlayOrRestart(InterfaceSoundId.NavMapFade);
            return false;
        }
        if (control == Controls.AbortButton)
        {
            ShowAbortQuestion();
            return false;
        }
        if (control == Controls.AbortYesButton)
        {
            AbortMission();
            return false;
        }
        if (control == Controls.AbortNoButton)
        {
            SetHidden([Controls.AbortYesButton, Controls.AbortYesText, Controls.AbortNoButton, Controls.AbortNoText],
                true);
            ShowMission();
            return false;
        }
        if (control == Controls.CloseInfocardButton)
        {
            SetMode(_previousMode);
            return false;
        }
        if (control == Controls.LabelButton)
        {
            s_labelsShown = !s_labelsShown;
            Controls.LabelButton.SetSelected(s_labelsShown);
            return false;
        }
        if (control == Controls.InfoButton)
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
        if (control == Controls.SetWaypointButton)
        {
            if (Player.HasMissionText())
            {
                return true;
            }
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            if (@object != null && @object.Kind != NavMapObjectKind.Waypoint && @object.Kind != NavMapObjectKind.Objective)
            {
                _popupSystemPoint = @object.Position;
            }
            Player.AddWaypoint(_popupSystemPoint / _navMapScale, ShownSystem.GetId(), ObjectId.None);
            InterfaceSound.PlayOrRestart(InterfaceSoundId.Waypoint);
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
        if (control == Controls.BestPathButton)
        {
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            ObjectId target = ObjectId.None;
            if (@object != null && @object.Kind != NavMapObjectKind.Waypoint && @object.Kind != NavMapObjectKind.Objective)
            {
                _popupSystemPoint = @object.Position;
                target = @object.ObjectId;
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
            Player.RequestBestPath(position * (1.0f / playerScale), _popupSystemPoint / _navMapScale, target, ShownSystem.GetId());
            InterfaceSound.PlayOrRestart(InterfaceSoundId.Waypoint);
            ClosePopup();
            UpdateRouteButtons();
            ListRows();
            UpdateJumps();
            return true;
        }
        if (control == Controls.ClearWaypointButton)
        {
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            if (@object != null && @object.Kind == NavMapObjectKind.Waypoint)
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
                        InterfaceSound.PlayOrRestart(InterfaceSoundId.Waypoint);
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
        if (control == Controls.ClearWaypointsButton)
        {
            _showObjectives = true;
            Player.ClearWaypoints();
            UpdateRouteButtons();
            ListRows();
            UpdateJumps();
            return false;
        }
        if (control == Controls.CloseButton)
        {
            NeuroNet.CloseWindow();
            return true;
        }
        if (control == Controls.Briefing?.ContinueButton)
        {
            MissionBriefing.SetDone();
            HandleCommand(WindowCommand.Hide, null, 0);
            return true;
        }
        if (control == Controls.ShipButton)
        {
            _requestedSystem = Universe.GetSystem(Player.GetSystem());
            return false;
        }
        if (control == Controls.BasesButton)
        {
            BuildList();
            ListEntries();
            SetMode(NavMapMode.Bases);
            return false;
        }

        (WindowControl Button, NavMapMode Mode)[] modes =
        [
            (Controls.LegendButton, NavMapMode.Legend), (Controls.PhysicalButton, NavMapMode.Physical), (Controls.PoliticalButton, NavMapMode.Political),
            (Controls.PatrolButton, NavMapMode.Patrol), (Controls.MissionButton, NavMapMode.Missions), (Controls.MineableButton, NavMapMode.Mineable)
        ];
        foreach ((WindowControl button, NavMapMode mode) in modes)
        {
            if (control == button)
            {
                SetMode(mode);
                return false;
            }
        }
        for (int buttonIndex = 0; buttonIndex < ReputationFilterCount; buttonIndex++)
        {
            if (control == Controls.ReputationButtons[buttonIndex])
            {
                SelectReputationFilter((NavMapReputationFilter)buttonIndex);
                return false;
            }
        }

        if (control == Controls.SelectObjectButton)
        {
            ClosePopup();
            if (_view != NavMapView.System && _view != NavMapView.Zoomed)
            {
                return false;
            }
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            if (@object == null)
            {
                return false;
            }
            if (@object.Kind == NavMapObjectKind.Waypoint)
            {
                if (@object.MarkNumber == 1)
                {
                    HudContactList.ShowWaypoint(0);
                }
                return true;
            }
            if (@object.Kind == NavMapObjectKind.Objective)
            {
                if (@object.MarkNumber == 1)
                {
                    HudContactList.ShowObjective(0);
                }
                return true;
            }
            Hud.TargetObject(@object.ObjectId, SubObjectIds.None);
            return true;
        }
        if (control == Controls.JumpToSystemButton)
        {
            ClosePopup();
            if (_view != NavMapView.System && _view != NavMapView.Zoomed)
            {
                return false;
            }
            NavMapObject? @object = FindObject(_popupSystemPoint, false);
            if (@object == null)
            {
                return false;
            }
            if (@object.Kind == NavMapObjectKind.Solar && @object.System != null)
            {
                _requestedSystem = @object.System;
                return true;
            }
            if (@object.Kind == NavMapObjectKind.Waypoint)
            {
                PlayerWaypoint? waypoint = Player.GetWaypoint(@object.WaypointNumber - 1);
                if (waypoint != null && waypoint.ObjectId != ObjectId.None)
                {
                    foreach (NavMapObject waypointObject in _objects)
                    {
                        if (waypointObject.Shown && waypointObject.ObjectId == waypoint.ObjectId)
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
            if (@object.Kind != NavMapObjectKind.Objective)
            {
                return false;
            }
            NavMapObject? other = FindObject(_popupSystemPoint, true);
            if (other == null || other.Kind != NavMapObjectKind.Solar || other.System == null)
            {
                return false;
            }
            _requestedSystem = other.System;
            return true;
        }
        if (control == Controls.ZoomInButton || control == Controls.ZoomOutButton)
        {
            ClosePopup();
            switch (_view)
            {
                case NavMapView.Universe:
                    {
                        NavMapObject? @object = FindObject(_popupSystemPoint, false);
                        if (@object == null)
                        {
                            return true;
                        }
                        if (@object.Kind == NavMapObjectKind.Solar)
                        {
                            _shownSystem = @object.System;
                            BeginFade(NavMapView.System);
                            InterfaceSound.PlayOrRestart(InterfaceSoundId.NavMapFade);
                        }
                        break;
                    }
                case NavMapView.System:
                    BeginPan();
                    break;
                case NavMapView.Zoomed:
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
                        _nextView = NavMapView.System;
                        _moveTime = 0.0f;
                        _moveDuration = PanTime;
                        Liberty.Client.Screens.ToolTip.HideWindow();
                        InterfaceSound.PlayOrRestart(InterfaceSoundId.ZoomOut);
                        break;
                    }
            }
            return true;
        }
        if (control == Controls.ListHeaders[0] || control == Controls.ListHeaders[1])
        {
            SortList(control == Controls.ListHeaders[0]);
            ListEntries();
            return true;
        }
        for (int rowIndex = 0; rowIndex < InfoRowCount; rowIndex++)
        {
            if (control != Controls.RowFrames[rowIndex])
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
                _requestedSystem = Universe.GetSystem(Player.RequireWaypoint(index).SystemId);
            }
            return true;
        }
        for (int rowIndex = 0; rowIndex < ListRowCount; rowIndex++)
        {
            if (control != Controls.ListNameTexts[rowIndex] && control != Controls.ListSystemTexts[rowIndex])
            {
                continue;
            }
            NavMapEntry entry = _entries[_firstListEntry + rowIndex];
            SetMode(NavMapMode.Physical);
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

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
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
            if (_view != NavMapView.Universe)
            {
                Controls.UniverseButton.Show();
                UpdateModeButtons(false);
                if (_objectiveZones.Count == 0 && s_mapMode == NavMapMode.Missions)
                {
                    SetMode(NavMapMode.Physical);
                }
                SetHidden([Controls.HouseLabels[0], Controls.HouseLabels[1], Controls.HouseLabels[2],
                    Controls.HouseLabels[3]], true);
            }
            Controls.NoBestPathText.Hide();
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

    public virtual bool Handle(UserCommand @event)
    {
        if (@event == UserCommand.Cancel && _isBriefingMap)
        {
            MissionBriefing.SetDone();
            HandleCommand(WindowCommand.Hide, null, 0);
            return true;
        }
        return false;
    }

    public override bool OnMouseButton(WindowEvent @event)
    {
        if (@event.Key != KeyMap.KeyButton0 && @event.Key != KeyMap.KeyButton1)
        {
            return false;
        }
        Liberty.Client.Screens.ToolTip.HideWindow();
        if (s_mapMode == NavMapMode.Legend || s_mapMode == NavMapMode.Infocard || s_mapMode == NavMapMode.Bases)
        {
            return true;
        }
        float pixelX = Mouse.Position.X - _mapPixelCorner.X;
        float pixelY = Mouse.Position.Y - _mapPixelCorner.Y;
        if (!(pixelX >= 0.0f && pixelY >= 0.0f && pixelX < _mapPixelSize.X && pixelY < _mapPixelSize.Y))
        {
            return true;
        }

        if (@event.Type == WindowEventType.Pressed && _view == NavMapView.Zoomed)
        {
            _dragging = true;
            _dragged = false;
            _dragX = Mouse.Position.X;
            _dragY = Mouse.Position.Y;
        }

        if (@event.Type == WindowEventType.DoubleClicked)
        {
            Vector point = default;
            if (!GetMousePoint(ref point))
            {
                return true;
            }
            NavMapObject? @object = FindObject(point, false);
            if (@object != null)
            {
                if (@object.Kind == NavMapObjectKind.Solar)
                {
                    ShowInformation(@object);
                }
                return true;
            }
            ShowZoneInformation(point);
            return true;
        }

        if (@event.Type == WindowEventType.Released && !_dragged)
        {
            OpenPopup();
        }
        return true;
    }

    private void BeginFade(NavMapView next)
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
        _nextView = NavMapView.Zoomed;
        _moveDuration = PanTime;
        _moveStartPan = _pan;
        float reach = MapReach / _zoom;
        _moveDelta.Z = MapReach / ZoomedScale - reach;
        _moveStartReach = reach;
        InterfaceSound.PlayOrRestart(InterfaceSoundId.ZoomIn);
    }

    private void UpdateModeButtons(bool hidden)
    {
        SetHidden([Controls.LabelButton, Controls.PhysicalButton, Controls.PoliticalButton, Controls.PatrolButton,
            Controls.MineableButton, Controls.ModeTitle, Controls.LegendButton, Controls.BasesButton], hidden);
        Controls.MissionButton.SetShown(!(_objectiveZones.Count == 0 || hidden));
        bool filter = s_mapMode == NavMapMode.Political || s_mapMode == NavMapMode.Patrol;
        SetHidden([Controls.ReputationButtons[0], Controls.ReputationButtons[1], Controls.ReputationButtons[2]],
            !filter || hidden);
    }

    private void ToSystemView()
    {
        if (s_mapMode == NavMapMode.Infocard)
        {
            SetMode(_previousMode);
        }
        _view = NavMapView.System;
        _cachedPositionBase = null;
        DeleteObjects();
        AddSystemObjects();
        AddPlayerMarker();
        Controls.UniverseButton.Show();
        UpdateModeButtons(IsHidden(_shownSystem));
        SetHidden([Controls.HouseLabels[0], Controls.HouseLabels[1], Controls.HouseLabels[2], Controls.HouseLabels[3]],
            true);
        _pan = new Vector(0.0f, 0.0f, 0.0f);
        PlaceZoomedMap(_view, 1.0f);
        PlaceObjects();
        PlaceGridLabels();
        foreach (WindowControl label in Controls.GridColumns)
        {
            label.Show();
        }
        foreach (WindowControl label in Controls.GridRows)
        {
            label.Show();
        }
    }

    private void ToUniverseView()
    {
        _view = NavMapView.Universe;
        if (s_mapMode == NavMapMode.Legend || s_mapMode == NavMapMode.Bases)
        {
            SetMode(NavMapMode.Physical);
        }
        else if (s_mapMode == NavMapMode.Infocard)
        {
            SetMode(_previousMode);
        }
        DeleteObjects();
        AddSystems();
        AddPlayerMarker();
        foreach (NavMapObject @object in _objects)
        {
            if (_playerMarker != null && @object.Kind == NavMapObjectKind.Solar && @object.RequiredSystem.GetId() == Player.GetSystem())
            {
                _playerMarker.Position = @object.Position;
                break;
            }
        }
        SetHidden([Controls.LabelButton, Controls.UniverseButton, Controls.PhysicalButton, Controls.PoliticalButton,
            Controls.PatrolButton, Controls.MissionButton, Controls.MineableButton, Controls.LegendButton,
            Controls.BasesButton, Controls.ReputationButtons[0], Controls.ReputationButtons[1],
            Controls.ReputationButtons[2], Controls.ModeTitle], true);
        SetHidden([Controls.HouseLabels[0], Controls.HouseLabels[1], Controls.HouseLabels[2], Controls.HouseLabels[3]],
            false);
        _pan = new Vector(0.0f, 0.0f, 0.0f);
        PlaceObjects();
        foreach (WindowControl label in Controls.GridColumns)
        {
            label.Hide();
        }
        foreach (WindowControl label in Controls.GridRows)
        {
            label.Hide();
        }
        Controls.SystemTitle.ReplaceTextIds(IdsUniverse);
    }

    private void SetMode(NavMapMode mode)
    {
        bool list = mode == NavMapMode.Bases;
        for (int rowIndex = 0; rowIndex < ListRowCount; rowIndex++)
        {
            Controls.ListNameTexts[rowIndex].SetClickable(list);
            Controls.ListSystemTexts[rowIndex].SetClickable(list);
        }
        Controls.ListHeaders[0].SetClickable(list);
        Controls.ListHeaders[1].SetClickable(list);

        WindowControl[] modeButtons = new WindowControl[]
        {
            Controls.PhysicalButton, Controls.PoliticalButton, Controls.PatrolButton, Controls.LegendButton,
            Controls.BasesButton, Controls.MineableButton, Controls.LabelButton
        };
        if (s_mapMode == NavMapMode.Infocard || s_mapMode == NavMapMode.Bases)
        {
            Controls.Infocard.Hide();
            Controls.CloseInfocardButton.Hide();
            Controls.CloseInfocardText.Hide();
            if (_view == NavMapView.Universe)
            {
                SetHidden([Controls.HouseLabels[0], Controls.HouseLabels[1], Controls.HouseLabels[2],
                    Controls.HouseLabels[3]], false);
            }
            else
            {
                foreach (WindowControl button in modeButtons)
                {
                    button.Show();
                }
                if (_objectiveZones.Count != 0)
                {
                    Controls.MissionButton.Show();
                }
            }
        }

        s_mapMode = mode;
        Controls.PhysicalButton.SetSelected(s_mapMode == NavMapMode.Physical);
        Controls.PoliticalButton.SetSelected(s_mapMode == NavMapMode.Political);
        Controls.PatrolButton.SetSelected(s_mapMode == NavMapMode.Patrol);
        Controls.MissionButton.SetSelected(s_mapMode == NavMapMode.Missions);
        Controls.LegendButton.SetSelected(s_mapMode == NavMapMode.Legend);
        Controls.BasesButton.SetSelected(s_mapMode == NavMapMode.Bases);
        Controls.MineableButton.SetSelected(s_mapMode == NavMapMode.Mineable);
        bool filter = s_mapMode == NavMapMode.Political || s_mapMode == NavMapMode.Patrol;
        SetHidden([Controls.ReputationButtons[0], Controls.ReputationButtons[1], Controls.ReputationButtons[2]],
            !filter);
        if (s_mapMode == NavMapMode.Infocard)
        {
            foreach (WindowControl button in modeButtons)
            {
                button.Hide();
            }
            Controls.MissionButton.Hide();
        }
        Controls.ModeTitle.ReplaceTextIds(s_modeTitles[(int)s_mapMode]);
    }

    private void SelectReputationFilter(NavMapReputationFilter filter)
    {
        s_reputationFilter = filter;
        for (int buttonIndex = 0; buttonIndex < ReputationFilterCount; buttonIndex++)
        {
            Controls.ReputationButtons[buttonIndex].SetSelected(s_reputationFilter == (NavMapReputationFilter)buttonIndex);
        }
    }

    private void UpdateRouteButtons()
    {
        bool hide = Player.GetWaypointCount() == 0 || _showObjectives;
        SetHidden([Controls.ClearWaypointsButton, Controls.ClearWaypointsText], hide);
    }

    private void ClosePopup()
    {
        SetHidden([Controls.ZoomInButton, Controls.ZoomOutButton, Controls.InfoButton, Controls.SetWaypointButton,
            Controls.BestPathButton, Controls.JumpToSystemButton, Controls.SelectObjectButton,
            Controls.ClearWaypointButton, Controls.PopupBridge], true);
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
        if ((s_mapMode == NavMapMode.Political || s_mapMode == NavMapMode.Patrol) && across > 0.81f && down < -0.0133f)
        {
            return;
        }

        Vector buttonPlace = place;
        buttonPlace.X -= 0.038f;
        Controls.ZoomInButton.SetModelOffset(buttonPlace);
        Controls.ZoomOutButton.SetModelOffset(buttonPlace);
        Controls.JumpToSystemButton.SetModelOffset(buttonPlace);
        buttonPlace = place;
        buttonPlace.X += 0.038f;
        Controls.SetWaypointButton.SetModelOffset(buttonPlace);
        Controls.SelectObjectButton.SetModelOffset(buttonPlace);
        buttonPlace = place;
        buttonPlace.Y += 0.038f;
        Controls.InfoButton.SetModelOffset(buttonPlace);
        buttonPlace = place;
        buttonPlace.Y -= 0.038f;
        Controls.ClearWaypointButton.SetModelOffset(buttonPlace);
        Controls.BestPathButton.SetModelOffset(buttonPlace);

        NavMapObject? endWaypoint = null;
        bool waypoint = false;
        bool information = false;
        bool jumpable = false;
        NavMapObject? @object = FindObject(point, false);
        if (@object != null)
        {
            if (@object.Kind == NavMapObjectKind.Waypoint)
            {
                waypoint = true;
                int count = Player.GetWaypointCount();
                int last = -1;
                int first = int.MaxValue;
                for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
                {
                    int number = Player.RequireWaypoint(waypointIndex).Number;
                    if (number > last)
                    {
                        last = number;
                    }
                    if (number < first)
                    {
                        first = number;
                    }
                }
                if (@object.MarkNumber == last || @object.MarkNumber == first)
                {
                    endWaypoint = @object;
                }
                PlayerWaypoint? mark = Player.GetWaypoint(@object.WaypointNumber - 1);
                if (mark != null && mark.ObjectId != ObjectId.None)
                {
                    foreach (NavMapObject other in _objects)
                    {
                        if (other.Shown && other.ObjectId == mark.ObjectId)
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
            else if (@object.Kind == NavMapObjectKind.Objective)
            {
                NavMapObject? other = FindObject(point, true);
                if (other != null && _view != NavMapView.Universe && other.System != null)
                {
                    information = true;
                    jumpable = true;
                }
            }
            else if (@object.Kind == NavMapObjectKind.Solar)
            {
                information = true;
                if (_view != NavMapView.Universe && @object.System != null)
                {
                    jumpable = true;
                }
            }
            if (@object.Kind == NavMapObjectKind.Waypoint || @object.Kind == NavMapObjectKind.Objective)
            {
                NavMapObject? other = FindObject(point, true);
                if (other != null && other.Kind == NavMapObjectKind.Solar)
                {
                    information = true;
                }
            }
        }
        if (_view == NavMapView.Universe && !information)
        {
            return;
        }
        bool zone = false;
        if (!information && FindZone(ShownSystem, point / _navMapScale, false, true) != null)
        {
            information = true;
            zone = true;
        }

        _popupSystemPoint = point;
        _popupWindowPoint = place;
        _zoomTargetAcross = across;
        _zoomTargetDown = down;
        _popupOpen = true;
        Controls.PopupBridge.Show();
        place += Controls.PopupBridge.HardpointTransform.Translation;
        Controls.PopupBridge.SetModelOffset(place);
        if (_view == NavMapView.Zoomed)
        {
            Controls.ZoomOutButton.SetShown(!jumpable);
        }
        else
        {
            Controls.ZoomInButton.SetShown(!jumpable);
        }

        bool full = Player.GetLastWaypointNumber() >= Player.MaxWaypoints;
        bool selectable = false;
        if (information || endWaypoint != null)
        {
            selectable = true;
            if (_view == NavMapView.Universe || Player.IsDocked())
            {
                selectable = false;
            }
            if (ShownSystem.GetId() != Player.GetSystem())
            {
                selectable = false;
            }
            if (_view == NavMapView.System && endWaypoint == null && @object != null && _navMapScale * @object.Radius < 700.0f)
            {
                selectable = false;
            }
            if (endWaypoint is { MarkNumber: not 1 })
            {
                selectable = false;
            }
        }
        Controls.ClearWaypointButton.SetShown(endWaypoint != null && _view != NavMapView.Universe);
        Controls.InfoButton.SetShown(information);
        bool mission = Player.GetObjectiveCount() > 0 && Player.HasMissionText();
        if (zone)
        {
            selectable = false;
            information = false;
        }
        bool blocked = full || endWaypoint != null || _view == NavMapView.Universe || waypoint || mission;
        Controls.SetWaypointButton.SetShown(!(blocked || information));
        Controls.BestPathButton.SetShown(!blocked);
        Controls.JumpToSystemButton.SetShown(jumpable);
        Controls.SelectObjectButton.SetShown(selectable);
        InterfaceSound.PlayOrRestart(InterfaceSoundId.NavMapSubMenu);
    }

    private void ShowInformation(NavMapObject @object)
    {
        RefreshVisit(@object);
        VisitState visit = default;
        Player.GetVisitedState(@object.VisitId, ref visit);
        visit |= @object.Visit;
        ShowInformationPanel(@object.NameIds, @object.InfocardIds, visit, GetObjectBase(@object.ObjectId));
    }

    private void ShowZoneInformation(in Vector point)
    {
        Universe.Zone? zone = FindZone(ShownSystem, point / _navMapScale, false, true);
        if (zone != null)
        {
            ShowInformationPanel(zone.GetName(), zone.GetIdsInfo(), GetZoneVisit(zone), BaseId.None);
        }
    }

    private void ShowInformationPanel(StringId title, StringId infocardIds, VisitState visit, BaseId @base)
    {
        if (title == StringId.None && infocardIds == StringId.None)
        {
            return;
        }

        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Heading)));
        string text = "";
        if (title != StringId.None)
        {
            ResourceStrings.Load(title, ref text, NeuroNet.BufferSize);
            text = text.ToUpperInvariant();
            text += "\n\n";
            RichText.Read(text, (uint)text.Length, list, false);
        }
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        text = "";
        if (infocardIds != StringId.None)
        {
            RichText.ReadInfocard(infocardIds, list);
            InfocardMapEntry? entry = null;
            if (InfocardMap.Find(infocardIds, ref entry))
            {
                if (@base != BaseId.None)
                {
                    bool goods = visit.HasFlag(VisitState.Commodities) && entry.TradesGoods != 0;
                    bool equipment = visit.HasFlag(VisitState.Equipment) && entry.TradesEquipment != 0;
                    bool ships = visit.HasFlag(VisitState.Ships) && entry.TradesShips != 0;
                    NeuroNetHelp.AppendBaseTrade(list, @base, goods, equipment, ships);
                }
                if (visit.HasFlag(VisitState.Infocard) && entry.Infocard != StringId.None)
                {
                    RichText.Read(RichText.Paragraph, (uint)RichText.Paragraph.Length, list, false);
                    RichText.ReadInfocard(entry.Infocard, list);
                }
            }
        }
        Controls.Infocard.Show();
        Controls.CloseInfocardButton.Show();
        Controls.CloseInfocardText.Show();
        SetRichText(Controls.Infocard, list);
        _previousMode = s_mapMode;
        SetMode(NavMapMode.Infocard);
        SetHidden([Controls.HouseLabels[0], Controls.HouseLabels[1], Controls.HouseLabels[2], Controls.HouseLabels[3]],
            true);
        ClosePopup();
        list.Delete();
    }

    private BaseId GetObjectBase(ObjectId id)
    {
        Universe.StarSystem.SystemObject systemObject = new();
        uint count = ShownSystem.GetObjectCount();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (ShownSystem.GetObject((int)objectIndex, systemObject) && ObjectId.FromNickname(systemObject.Nickname) == id)
            {
                return systemObject.BaseId;
            }
        }
        return BaseId.None;
    }

    private NavMapObject? FindObject(in Vector point, bool solarsOnly)
    {
        foreach (NavMapObject @object in _objects)
        {
            if (solarsOnly && (@object.Kind == NavMapObjectKind.Waypoint || @object.Kind == NavMapObjectKind.Objective))
            {
                continue;
            }
            if (!@object.Shown)
            {
                continue;
            }
            float deltaX = point.X - @object.Position.X;
            float deltaZ = point.Z - @object.Position.Z;
            float distance = deltaX * deltaX + deltaZ * deltaZ;
            float reach = @object.Radius;
            if (@object.Type == ObjectType.Sun)
            {
                reach *= 1.5f;
            }
            if (@object.Kind != NavMapObjectKind.Player && @object.Kind != NavMapObjectKind.Waypoint && @object.Kind != NavMapObjectKind.Objective)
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
            if (member.System == ShownSystem.GetId() &&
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
        foreach (NavMapObject @object in _objects)
        {
            if ((@object.Kind == NavMapObjectKind.Solar) && !_shownTypes.Contains(@object.Type))
            {
                continue;
            }

            if (@object.Kind == NavMapObjectKind.Player)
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
            if (@object.Kind != NavMapObjectKind.Player && @object.Kind != NavMapObjectKind.Waypoint && @object.Kind != NavMapObjectKind.Objective)
            {
                size *= _navMapScale;
            }
            else
            {
                size = MarkerReach(size, _moving && !_fading, _zoom, MapReach, _moveStartReach, _moveDelta.Z, _moveProgress);
            }
            size = size / (MapReach + MapReach) * frame.Size.X;
            if (@object.Type == ObjectType.Sun)
            {
                size *= 1.2f;
            }
            size *= 60.0f;
            Transform modelTransform = EngineHost.Engine.GetTransform(@object.Model.Instance);
            modelTransform.Orientation.SetZRotation(@object.Angle * (MathConstants.Pi / 180.0f));
            modelTransform.Orientation.Scale(size);
            EngineHost.Engine.SetTransform(@object.Model.Instance, modelTransform);
            EngineHost.Engine.SetPosition(@object.Model.Instance, place);
            EngineHost.Engine.UpdateInstance(@object.Model.Instance, 0.0f);

            RefreshVisit(@object);
        }
    }

    private void PlaceZoomedMap(NavMapView which, float alpha)
    {
        Object3D map = which == NavMapView.Zoomed ? _zoomedViewMap : _systemViewMap;
        Vector position = which == NavMapView.Zoomed ? _zoomedViewMapPosition : _mapModelPosition;
        float size = which == NavMapView.Zoomed ? _zoom * (1.0f / ZoomedScale) : _zoom * 1.5f;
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
            NavMapObject? mark = _waypointMarks[waypointIndex];
            if (mark == null)
            {
                mark = AddObject(NavMapObjectKind.Waypoint, ObjectType.None, new Vector(0.0f, 0.0f, 0.0f), _routeMarkHalfRadius + _routeMarkHalfRadius,
                    "NAV_waypointdiamond", IdsWaypointMark, StringId.None, 0.0f, ObjectId.None, default);
                if (mark == null)
                {
                    continue;
                }
                mark.MarkNumber = waypointIndex + 1;
                mark.WaypointNumber = waypointIndex + 1;
                mark.Shown = true;
                mark.Model.SetColor(InterfaceColors.Waypoint);
                _waypointMarks[waypointIndex] = mark;
            }
            PlayerWaypoint? waypoint = Player.GetWaypoint(waypointIndex);
            if (waypoint == null || waypoint.SystemId != ShownSystem.GetId())
            {
                mark.Shown = false;
                continue;
            }
            int markNumber = waypoint.Number;
            if (waypointIndex > 0 && waypointIndex < count - 1)
            {
                markNumber = 0;
            }
            mark.Shown = true;
            mark.WaypointNumber = waypoint.Number;
            Vector position = waypoint.Position * _navMapScale;
            if (mark.Position.X != position.X || mark.Position.Y != position.Y || mark.Position.Z != position.Z ||
                mark.MarkNumber != markNumber)
            {
                mark.Position = position;
                mark.MarkNumber = markNumber;
                changed = true;
            }
        }
        for (int markIndex = count; markIndex < Player.MaxWaypoints; markIndex++)
        {
            NavMapObject? unused = _waypointMarks[markIndex];
            if (unused != null)
            {
                unused.Shown = false;
            }
        }

        bool zonesChanged = false;
        count = global::System.Math.Min(Player.GetObjectiveCount(), Player.MaxWaypoints);
        int number = 1;
        for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            NavMapObject? mark = _objectiveMarks[objectiveIndex];
            if (mark == null)
            {
                mark = AddObject(NavMapObjectKind.Objective, ObjectType.None, new Vector(0.0f, 0.0f, 0.0f), _routeMarkHalfRadius + _routeMarkHalfRadius,
                    "NAV_waypointdiamond", IdsWaypointMark, StringId.None, 0.0f, ObjectId.None, default);
                if (mark == null)
                {
                    continue;
                }
                mark.Shown = false;
                mark.Model.SetColor(InterfaceColors.Waypoint);
                _objectiveMarks[objectiveIndex] = mark;
                zonesChanged = true;
            }
            MissionObjective objective = Player.RequireObjective(objectiveIndex);
            ObjectiveKind kind = objective.State.Kind;
            if (kind == ObjectiveKind.Step)
            {
                mark.MarkNumber = number++;
            }
            else if (kind == ObjectiveKind.Hidden)
            {
                mark.MarkNumber = 0;
            }
            else
            {
                mark.MarkNumber = null;
            }

            Vector position = default;
            SystemId system = SystemId.None;
            bool found = objective.GetLocation(ref position, ref system);
            if (!found)
            {
                found = GetObjectiveLocation(objectiveIndex, ref position, ref system);
            }
            if (!found || system != ShownSystem.GetId())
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
            NavMapObject? unused = _objectiveMarks[markIndex];
            if (unused != null)
            {
                unused.Shown = false;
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
        foreach (NavMapObject @object in _objects)
        {
            if (@object.Shown && @object.Kind == NavMapObjectKind.Solar)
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
        if (_view != NavMapView.Universe)
        {
            return;
        }
        _jumps.Clear();
        foreach (NavMapObject @object in _objects)
        {
            if (!@object.Shown || @object.Type != ObjectType.Sun)
            {
                continue;
            }
            Universe.StarSystem system = @object.RequiredSystem;
            int count = system.GetConnectionCount();
            for (int connectionIndex = 0; connectionIndex < count; connectionIndex++)
            {
                Universe.StarSystem.Connection connection = new();
                system.GetConnection(connectionIndex, connection);
                VisitState state = default;
                Player.GetVisitedState(connection.Gate.Value, ref state);
                state |= connection.Visit;
                if (!state.HasFlag(VisitState.Seen))
                {
                    continue;
                }
                foreach (NavMapObject destination in _objects)
                {
                    if (destination.Shown && destination.Type == ObjectType.Sun && destination.RequiredSystem.GetId() == connection.DestinationSystem)
                    {
                        AddJump(@object, destination);
                    }
                }
            }
        }
    }

    private bool OnObjectiveRoute(NavMapObject @object)
    {
        if (IsPlayerSystem(@object))
        {
            return true;
        }
        int count = Player.GetObjectiveCount();
        for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            if (GetObjectiveSystem(objectiveIndex) == @object.System)
            {
                return true;
            }
        }
        return false;
    }

    private void AddJump(NavMapObject from, NavMapObject destination)
    {
        foreach (NavMapJump existing in _jumps)
        {
            if (existing.From == from && existing.Destination == destination)
            {
                return;
            }
            if (existing.From == destination && existing.Destination == from)
            {
                return;
            }
        }
        NavMapJump jump = new() { From = from, Destination = destination };
        jump.Route = JumpRoute.None;
        if (OnObjectiveRoute(from) && OnObjectiveRoute(destination))
        {
            jump.Route = JumpRoute.Objectives;
        }
        else if (OnWaypointRoute(from) && OnWaypointRoute(destination))
        {
            jump.Route = JumpRoute.Waypoints;
        }
        _jumps.Add(jump);
    }

    private Universe.StarSystem? GetObjectiveSystem(int objective)
    {
        for (FormattedText.Argument? textValue = Player.RequireObjective(objective).Text.Arguments; textValue != null; textValue = textValue.Next)
        {
            switch (textValue.Type)
            {
                case FormattedArgumentType.Base:
                {
                    BaseId @base = new BaseId(textValue.Number);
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
                case FormattedArgumentType.NavigationMarker:
                    return Universe.GetSystem(textValue.RequiredMarker.System);
                case FormattedArgumentType.System:
                    return Universe.GetSystem(new SystemId(textValue.Number));
            }
        }
        return null;
    }

    private bool GetObjectiveLocation(int objective, ref Vector position, ref SystemId system)
    {
        int key = Player.GetObjectiveHash(objective);
        if (key == _cachedObjectiveHash)
        {
            position = _cachedObjectivePosition;
            system = _cachedObjectiveSystem;
            return true;
        }

        bool named = false;
        for (FormattedText.Argument? textValue = Player.RequireObjective(objective).Text.Arguments; textValue != null; textValue = textValue.Next)
        {
            switch (textValue.Type)
            {
                case FormattedArgumentType.Base:
                {
                    BaseId @base = new BaseId(textValue.Number);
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
                case FormattedArgumentType.NavigationMarker:
                {
                    FormattedText.NavigationMarker marker = textValue.RequiredMarker;
                    system = marker.System;
                    position = marker.Position;
                    _cachedObjectivePosition = marker.Position;
                    _cachedObjectiveSystem = system;
                    _cachedObjectiveHash = key;
                    return true;
                }
                case FormattedArgumentType.System:
                    named = true;
                    system = new SystemId(textValue.Number);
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
            for (FormattedText.Argument? textValue = Player.RequireObjective(objectiveIndex).Text.Arguments; textValue != null; textValue = textValue.Next)
            {
                if (textValue.Type == FormattedArgumentType.Zone)
                {
                    _objectiveZones.Add(textValue.Number);
                }
            }
        }
        if (_view != NavMapView.Universe && !_moving)
        {
            bool none = _objectiveZones.Count == 0;
            Controls.MissionButton.SetShown(!none);
            if (none && s_mapMode == NavMapMode.Missions)
            {
                SetMode(NavMapMode.Physical);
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
            foreach (Universe.StarSystem.ZoneEntry entry in ShownSystem.GetZones())
            {
                Universe.Zone zone = entry.Zone;
                ZoneProperties properties = zone.GetProperties();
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
        List<Universe.Zone> textured = [.. _fieldZones.GetRange(texturedStart, texturedEnd - texturedStart)
            .OrderBy(zone => zone.GetProperties() & ZoneProperties.Density)];
        for (int zoneIndex = 0; zoneIndex < textured.Count; zoneIndex++)
        {
            _fieldZones[texturedStart + zoneIndex] = textured[zoneIndex];
        }
    }

    private bool HasVisitedSystem()
    {
        Universe.StarSystem.SystemObject systemObject = new();
        uint count = ShownSystem.GetObjectCount();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (!ShownSystem.GetObject((int)objectIndex, systemObject))
            {
                continue;
            }
            Archetype.Solar? solar = Archetype.GetSolar(systemObject.ArchetypeId);
            if (solar != null && solar.Type is ObjectType.TradelaneRing or ObjectType.Sun)
            {
                continue;
            }
            VisitState state = default;
            Player.GetVisitedState(NicknameId.Create(systemObject.Nickname), ref state);
            state |= systemObject.Visit;
            if (state.HasFlag(VisitState.Seen))
            {
                return true;
            }
        }
        foreach (Universe.Zone zone in _fieldZones)
        {
            if (GetZoneVisit(zone).HasFlag(VisitState.Seen))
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
            SetHidden([Controls.AbortButton, Controls.AbortText], true);
            text = " ";
            Controls.MissionTitle.ReplaceText(text);
            Controls.MissionText.Visible = false;
            SetRichText(Controls.MissionText, text);
            return;
        }
        first.Title.Format(ref text, NeuroNet.BufferSize);
        Controls.MissionTitle.ReplaceText(text);
        first.Text.Format(ref text, NeuroNet.BufferSize);
        Controls.MissionText.Visible = true;
        SetRichText(Controls.MissionText, text);
        bool hide = true;
        MissionObjectives? mission = Player.GetObjectives();
        if (mission != null && mission.MissionType != MissionKind.Story)
        {
            hide = false;
        }
        SetHidden([Controls.AbortButton, Controls.AbortText], hide);
    }

    private void ShowAbortQuestion()
    {
        SetHidden([Controls.AbortButton, Controls.AbortText], true);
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
        Controls.MissionText.Visible = true;
        SetRichText(Controls.MissionText, text);
        SetHidden([Controls.AbortYesButton, Controls.AbortYesText, Controls.AbortNoButton, Controls.AbortNoText],
            false);
    }

    private void AbortMission()
    {
        SetHidden([Controls.AbortYesButton, Controls.AbortYesText, Controls.AbortNoButton, Controls.AbortNoText], true);
        string text = "";
        SetRichText(Controls.MissionText, text);
        Controls.MissionText.Visible = false;
        foreach (TextControl row in Controls.RowTexts)
        {
            row.ReplaceText(text);
        }
        Controls.RowScroll.Active = false;

        MissionObjectives? mission = Player.GetObjectives();
        if (mission == null || mission.MissionType == MissionKind.Story)
        {
            return;
        }
        ClientMain.Server.AbortMission(Player.ClientId);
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
            Controls.RowScroll.SetScrollRange(0, listed - 1);
            Controls.RowScroll.Active = listed > InfoRowCount;
            if (_firstRowEntry >= listed)
            {
                _firstRowEntry = 0;
            }
            for (int waypointIndex = _firstRowEntry; waypointIndex < listed && row < InfoRowCount; waypointIndex++)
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
                Controls.RowTexts[row].ReplaceText(text);
                SetTextColor(Controls.RowTexts[row], InterfaceColors.LightBlue, true);
                Controls.RowTexts[row].Show();
                Controls.RowFrames[row].Show();
                row++;
            }
            if (row >= InfoRowCount)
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
                ObjectiveKind kind = objective.State.Kind;
                if (kind != ObjectiveKind.Hidden)
                {
                    listed++;
                }
                if (objectiveIndex < _firstRowEntry)
                {
                    if (kind == ObjectiveKind.Step)
                    {
                        number++;
                    }
                    continue;
                }
                if (kind == ObjectiveKind.Hidden || row >= InfoRowCount)
                {
                    continue;
                }
                if (kind == ObjectiveKind.Step)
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
                Controls.RowTexts[row].ReplaceText(text);
                Controls.RowTexts[row].Show();
                Controls.RowFrames[row].Show();
                row++;
            }
        }
        for (; row < InfoRowCount; row++)
        {
            Controls.RowTexts[row].Hide();
            Controls.RowFrames[row].Hide();
        }
        if (_showObjectives)
        {
            Controls.RowScroll.SetScrollRange(0, listed - 1);
            Controls.RowScroll.Active = listed > InfoRowCount;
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
            if (_view == NavMapView.Zoomed)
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
        else if (_view == NavMapView.Zoomed)
        {
            fromX = _pan.X + 0.027f;
            fromY = _pan.Y - 0.0115f;
            fromScale = ZoomedScale;
            toScale = ZoomedScale;
        }

        for (int columnIndex = 0; columnIndex < GridSize; columnIndex++)
        {
            float step = columnIndex * 0.07f;
            float from = (fromX + step - 0.279f) * fromScale;
            float columnX = ((step + toX - 0.279f) * toScale - from) * progress + from;
            if (columnX > 0.23f || columnX < -0.31f)
            {
                Controls.GridColumns[columnIndex].Hide();
            }
            else
            {
                Controls.GridColumns[columnIndex].Show();
                Vector offset = new(columnX, -0.294f, 0.0f);
                Controls.GridColumns[columnIndex].SetModelOffset(offset);
            }
        }
        for (int rowIndex = 0; rowIndex < GridSize; rowIndex++)
        {
            float step = 0.252f - rowIndex * 0.07f;
            float from = (fromY + step) * fromScale;
            float rowY = ((step + toY) * toScale - from) * progress + from;
            if (rowY > 0.274f || rowY < -0.257f)
            {
                Controls.GridRows[rowIndex].Hide();
            }
            else
            {
                Controls.GridRows[rowIndex].Show();
                Vector offset = new(-0.309f, rowY, 0.0f);
                Controls.GridRows[rowIndex].SetModelOffset(offset);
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
        WindowControl[] buttons = new WindowControl[]
        {
            Controls.ClearWaypointsButton, Controls.ClearWaypointsText, Controls.AbortButton, Controls.AbortText,
            Controls.AbortYesButton, Controls.AbortYesText, Controls.AbortNoButton, Controls.AbortNoText
        };
        foreach (WindowControl button in buttons)
        {
            if (button.Visible)
            {
                shown = true;
                break;
            }
        }
        for (int rowIndex = 0; rowIndex < InfoRowCount && !shown; rowIndex++)
        {
            if ((Controls.RowFrames[rowIndex].Visible) || (Controls.RowTexts[rowIndex].Visible))
            {
                shown = true;
            }
        }
        if (!shown && Controls.MissionText.Visible)
        {
            shown = true;
        }
        if (shown != _panelsShown)
        {
            SlidePanels(shown);
        }
    }

    private sealed class ControlSet
    {
        public readonly WindowControl RightWindow;
        public readonly WindowControl LeftWindow;
        public readonly WindowControl UniverseButton;
        public readonly WindowControl LabelButton;
        public readonly WindowControl CloseButton;
        public readonly WindowControl ShipButton;
        public readonly WindowControl SystemTitle;
        public readonly TextControl NoBestPathText;
        public readonly WindowControl LegendButton;
        public readonly WindowControl BasesButton;
        public readonly WindowControl PhysicalButton;
        public readonly WindowControl PoliticalButton;
        public readonly WindowControl PatrolButton;
        public readonly WindowControl MineableButton;
        public readonly WindowControl MissionButton;
        public readonly WindowControl ZoomInButton;
        public readonly WindowControl ZoomOutButton;
        public readonly WindowControl SetWaypointButton;
        public readonly WindowControl BestPathButton;
        public readonly WindowControl JumpToSystemButton;
        public readonly WindowControl SelectObjectButton;
        public readonly WindowControl InfoButton;
        public readonly WindowControl ClearWaypointButton;
        public readonly RichTextWindow MissionText;
        public readonly RichTextWindow Infocard;
        public readonly TextControl MissionTitle;
        public readonly WindowControl ClearWaypointsButton;
        public readonly WindowControl ClearWaypointsText;
        public readonly WindowControl AbortButton;
        public readonly WindowControl AbortText;
        public readonly WindowControl AbortYesButton;
        public readonly WindowControl AbortYesText;
        public readonly WindowControl AbortNoButton;
        public readonly WindowControl AbortNoText;
        public readonly WindowControl PopupBridge;
        public readonly UIScroll RowScroll;
        public readonly WindowControl ModeTitle;
        public readonly WindowControl CloseInfocardButton;
        public readonly WindowControl CloseInfocardText;
        public readonly UIScroll ListScroll;
        public readonly WireStaticControl[] RowFrames = new WireStaticControl[InfoRowCount];
        public readonly TextControl[] RowTexts = new TextControl[InfoRowCount];
        public readonly WindowControl[] HouseLabels = new WindowControl[4];
        public readonly WindowControl[] GridColumns = new WindowControl[GridSize];
        public readonly WindowControl[] GridRows = new WindowControl[GridSize];
        public readonly TextControl[] LegendLabels = new TextControl[LegendLabelCount];
        public readonly WindowControl[] ReputationButtons = new WindowControl[ReputationFilterCount];
        public readonly TextControl[] ListNameTexts = new TextControl[ListRowCount];
        public readonly TextControl[] ListSystemTexts = new TextControl[ListRowCount];
        public readonly TextControl[] ListHeaders = new TextControl[2];
        public readonly BriefingControls? Briefing;

        public ControlSet(NeuroNetNavMap window)
        {
            RightWindow = window.CreateStatic("NavMapRightWindow", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_right.cmp",
                new Vector(0.19f, -0.23f, -0.22f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            LeftWindow = window.CreateStatic("NavMapLeftWindow", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_left.cmp",
                new Vector(1.045f, -0.23f, -0.22f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            window.Size = new Vector(0.35f, 0.33f, 0.0f);

            Vector buttonSize = new(0.018f, 0.018f, 0.0f);
            UniverseButton = window.CreateButtonControl("NavMapUniverseButton",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_universebutton.3db", null, "ui_select_item", null,
                new Vector(-0.26f, 0.295f, 0.0f), null, buttonSize, false, false, IdsUniverseMapTip, StringId.None, UserCommand.None);
            LabelButton = window.CreateButtonControl("NavMapLabelButton", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_labels.3db",
                null, "ui_select_item", null, new Vector(-0.214f, 0.295f, 0.0f), null, buttonSize, false, false,
                IdsToggleLabelsTip, StringId.None, UserCommand.None);
            CloseButton = window.CreateButtonControl("NavMapCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.258f, 0.295f, 0.0f), null, buttonSize, false, false, ResourceStrings.IdsClose, StringId.None,
                UserCommand.None);
            if (window._isBriefingMap)
            {
                CloseButton.Hide();
                TextControl briefingText = window.CreateText("MissionBriefingText", "MissionObjective", new Vector(-0.76f, 0.47f, 0.0f), null, 1.48f,
                    0.06f, IdsMissionBriefing, TextAlignment.Center, StringId.None, true);
                WindowControl continueButton = window.CreateButton("NavMapContinueButton", "ui_select_item", new Vector(-0.004f, -0.443f, 0.0f),
                    new Vector(0.153f, 0.036f, 0.0f), false, IdsContinueMissionTip, UserCommand.None);
                WindowControl continueText = window.CreateText("NavMapContinueText", "ButtonText", new Vector(-0.76f, -0.418f, 0.0f), null, 1.51f,
                    0.03f, NeuroNetDealer.IdsContinue, TextAlignment.Center, StringId.None, true);
                Briefing = new BriefingControls(briefingText, continueButton, continueText);
                ((Event.IHandler)window).Add(UserCommand.Cancel);
            }
            ShipButton = window.CreateButtonControl("NavMapShipButton", "Interface\\neuronet\\inventory\\gotoship.3db", null,
                "ui_select_item", null, new Vector(0.212f, 0.295f, 0.0f), null, buttonSize, false, false, IdsPlayerLocationTip, StringId.None,
                UserCommand.None);
            SystemTitle = window.CreateText("NavMapSystemName", "SubHeader", new Vector(-0.274f, -0.252f, 0.0f), null, 0.549f, 0.06f,
                StringId.None, TextAlignment.Center, StringId.None, true);
            NoBestPathText = window.CreateText("NavMapNoBestPathText", "Normal", new Vector(-0.314f, -0.222f, 0.0f), null, 0.64f, 0.06f,
                IdsNoBestPath, TextAlignment.Center, StringId.None, true);
            SetTextColor(NoBestPathText, InterfaceColors.Yellow, true);
            LegendButton = window.CreateButtonControl("NavMapLegendFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legendtoggle.3db", null, "ui_filter_select", null,
                new Vector(0.092f, 0.295f, 0.0f), null, buttonSize, false, false, IdsLegendTip, StringId.None, UserCommand.None);
            BasesButton = window.CreateButtonControl("NavMapBaseListFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_knownbases.3db", null, "ui_filter_select", null,
                new Vector(0.138f, 0.295f, 0.0f), null, buttonSize, false, false, IdsBaseListTip, StringId.None, UserCommand.None);
            PhysicalButton = window.CreateButtonControl("NavMapPhysicalFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_physical.3db", null, "ui_filter_select", null,
                new Vector(-0.092f, 0.295f, 0.0f), null, buttonSize, false, false, IdsPhysicalMapTip, StringId.None, UserCommand.None);
            PhysicalButton.SetSelected(true);
            PoliticalButton = window.CreateButtonControl("NavMapPoliticalFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_political.3db", null, "ui_filter_select", null,
                new Vector(-0.046f, 0.295f, 0.0f), null, buttonSize, false, false, IdsPoliticalMapTip, StringId.None, UserCommand.None);
            PatrolButton = window.CreateButtonControl("NavMapPatrolFilter", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_patrol.3db",
                null, "ui_filter_select", null, new Vector(0.0f, 0.295f, 0.0f), null, buttonSize, false, false, IdsPatrolPathMapTip, StringId.None, UserCommand.None);
            MineableButton = window.CreateButtonControl("NavMapmineableFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_minablezonefilter.3db", null, "ui_filter_select", null,
                new Vector(0.046f, 0.295f, 0.0f), null, buttonSize, false, false, IdsMineableZonesMapTip, StringId.None, UserCommand.None);
            MissionButton = window.CreateButtonControl("NavMapMissionFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_missions.3db", null, "ui_filter_select", null,
                new Vector(-0.018f, 0.295f, 0.0f), null, buttonSize, false, false, IdsMissionZonesTip, StringId.None, UserCommand.None);

            ReputationButtons[(int)NavMapReputationFilter.All] = window.CreateButtonControl("NavMapAllFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_allzonefilter.3db", null, "ui_filter_select", null,
                new Vector(0.161f, 0.246f, 0.0f), null, buttonSize, false, false, IdsNeutralTip, StringId.None, UserCommand.None);
            ReputationButtons[(int)NavMapReputationFilter.Hostile] = window.CreateButtonControl("NavMapHostileFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_hostilezonefilter.3db", null, "ui_filter_select", null,
                new Vector(0.207f, 0.246f, 0.0f), null, buttonSize, false, false, IdsHostileTip, StringId.None, UserCommand.None);
            ReputationButtons[(int)NavMapReputationFilter.Friendly] = window.CreateButtonControl("NavMapFriendlyFilter",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_friendlyzonefilter.3db", null, "ui_filter_select", null,
                new Vector(0.253f, 0.246f, 0.0f), null, buttonSize, false, false, IdsFriendlyTip, StringId.None, UserCommand.None);
            SetHidden([ReputationButtons[0], ReputationButtons[1], ReputationButtons[2]], true);

            Vector popupSize = new(0.02f, 0.02f, 0.0f);
            Vector topRight = new(0.25f, 0.298f, 0.0f);
            Vector topLeft = new(-0.68f, 0.228f, 0.0f);
            ZoomInButton = window.CreateButtonControl("NavMapInZoom", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomin.cmp",
                null, "ui_select_item", null, topRight, null, popupSize, false, false, IdsZoomInTip, StringId.None, UserCommand.None);
            ScaleModel(ZoomInButton, 1.7f);
            ZoomOutButton = window.CreateButtonControl("NavMapOutZoom", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomout.cmp",
                null, "ui_select_item", null, topRight, null, popupSize, false, false, IdsZoomOutTip, StringId.None, UserCommand.None);
            ScaleModel(ZoomOutButton, 1.7f);
            SetWaypointButton = window.CreateButtonControl("NavMapSetWaypointButton",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_addwaypoint.cmp", null, "ui_select_item", null, topLeft,
                null, popupSize, false, false, IdsSetWaypointTip, StringId.None, UserCommand.None);
            ScaleModel(SetWaypointButton, 1.7f);
            BestPathButton = window.CreateButtonControl("NavMapBestPathButton",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_shortestpath.cmp", null, "ui_select_item", null, topLeft,
                null, popupSize, false, false, IdsSetBestPathTip, StringId.None, UserCommand.None);
            ScaleModel(BestPathButton, 1.7f);
            JumpToSystemButton = window.CreateButtonControl("NavMapJumpGateButton",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_jumptosystem.cmp", null, "ui_select_item", null, topLeft,
                null, popupSize, false, false, IdsSystemMapTip, StringId.None, UserCommand.None);
            ScaleModel(JumpToSystemButton, 1.7f);
            SelectObjectButton = window.CreateButtonControl("NavMapSelectObjectButton",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selectorhand.cmp", null, "ui_select_item", null, topLeft,
                null, popupSize, false, false, IdsTargetObjectTip, StringId.None, UserCommand.None);
            ScaleModel(SelectObjectButton, 1.7f);
            InfoButton = window.CreateButtonControl("NavMapInfo", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_info.cmp", null,
                "ui_select_item", null, topRight, null, popupSize, false, false, IdsInformationTip, StringId.None, UserCommand.None);
            ScaleModel(InfoButton, 1.7f);
            ClearWaypointButton = window.CreateButtonControl("NavMapClearWaypointButton",
                "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_subtractwaypoint.cmp", null, "ui_select_item", null, topLeft,
                null, popupSize, false, false, IdsClearWaypointTip, StringId.None, UserCommand.None);
            ScaleModel(ClearWaypointButton, 1.7f);

            MissionText = window.CreateRichText("NavMapInfoText", 0.27f, 0.33f, new Vector(PanelLeft + 0.93f, -0.06f, 0.0f), true);
            MissionText.Visible = false;
            Infocard = window.CreateRichText("NavMapInfoCard", 0.43f, 0.41f, new Vector(0.4f, -0.02f, 0.0f), true);
            Infocard.Visible = false;
            MissionTitle = window.CreateText("NavMapInfoTitle", "Normal", new Vector(PanelLeft + 0.36f, 0.256f, 0.0f), null, 0.32f,
                0.03f, StringId.None, TextAlignment.Center, StringId.None, true);
            ClearWaypointsButton = window.CreateButton("NavMapClearAllWaypointsButton", "ui_select_item",
                new Vector(PanelRight - 0.516f, -0.237f, 0.0f), new Vector(0.146f, 0.026f, 0.0f), false, IdsClearAllWaypointsTip, UserCommand.None);
            ClearWaypointsText = window.CreateText("NavMapClearAllWaypointsText", "ButtonText",
                new Vector(PanelRight - 0.659f, -0.209f, 0.0f), null, 0.288f, 0.03f, IdsClearAllWaypoints, TextAlignment.Center, StringId.None, true);
            AbortButton = window.CreateButton("NavMapAbortMissionButton", "ui_select_item", new Vector(PanelLeft + 0.53f, -0.23f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, IdsAbortMissionTip, UserCommand.None);
            AbortText = window.CreateText("NavMapAbortMissionText", "ButtonText", new Vector(PanelLeft + 0.397f, -0.206f, 0.0f), null,
                0.266f, 0.03f, IdsAbortMission, TextAlignment.Center, StringId.None, true);
            SetHidden([AbortButton, AbortText], true);
            AbortYesButton = window.CreateButton("NavMapAbortYesButton", "ui_select_item", new Vector(PanelLeft + 0.447f, -0.23f, 0.0f),
                new Vector(0.067f, 0.026f, 0.0f), false, IdsConfirmAbortTip, UserCommand.None);
            AbortYesText = window.CreateText("NavMapAbortYesText", "ButtonText", new Vector(PanelLeft + 0.381f, -0.206f, 0.0f), null,
                0.132f, 0.03f, ResourceStrings.IdsYes, TextAlignment.Center, StringId.None, true);
            AbortNoButton = window.CreateButton("NavMapAbortNoButton", "ui_select_item", new Vector(PanelLeft + 0.617f, -0.23f, 0.0f),
                new Vector(0.067f, 0.026f, 0.0f), false, IdsCancelAbortTip, UserCommand.None);
            AbortNoText = window.CreateText("NavMapAbortNoText", "ButtonText", new Vector(PanelLeft + 0.55f, -0.206f, 0.0f), null,
                0.132f, 0.03f, ResourceStrings.IdsNo, TextAlignment.Center, StringId.None, true);
            SetHidden([AbortYesButton, AbortYesText, AbortNoButton, AbortNoText], true);

            PopupBridge = window.CreateStatic("NavMapOptionBridge", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selector.3db",
                new Vector(0.0f, 0.0f, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            PopupBridge.Hide();

            for (int rowIndex = 0; rowIndex < InfoRowCount; rowIndex++)
            {
                string rowFrameName = $"NavMapMissionObjective{(rowIndex + 1)}";
                RowFrames[rowIndex] = window.CreateWireStatic(rowFrameName, new Vector(PanelRight - 0.547f, s_rowFrameY[rowIndex], 0.0f), new Vector(0.146f, 0.068f, 0.0f),
                    false, StringId.None);
            }
            RowScroll = window.CreateScroll("NavMapMissionObjectiveScroll", new Vector(PanelRight + 0.3261f, -0.058f, 0.0f), 0.019f,
                0.285f, 0, 5, InfoRowCount, false);
            for (int rowIndex = 0; rowIndex < InfoRowCount; rowIndex++)
            {
                string rowTextName = $"NavMapMissionObjectiveText{(rowIndex + 1)}";
                RowTexts[rowIndex] = window.CreateText(rowTextName, "NewsMission", new Vector(PanelRight - 0.686f, s_rowTextY[rowIndex], 0.0f), null, 0.285f,
                    0.03f, StringId.None, TextAlignment.Near, StringId.None, true);
                RowTexts[rowIndex].Block.SetWrap(true);
            }

            HouseLabels[0] = window.CreateText("NavMapLibertyLabel", "SubHeader", new Vector(-0.055f, -0.09f, 0.0f), null, 0.132f, 0.03f,
                NeuroNetArrivalText.IdsLiberty, TextAlignment.Near, StringId.None, true);
            HouseLabels[1] = window.CreateText("NavMapBretoniaLabel", "SubHeader", new Vector(-0.245f, -0.123f, 0.0f), null, 0.132f,
                0.03f, NeuroNetArrivalText.IdsBretonia, TextAlignment.Near, StringId.None, true);
            HouseLabels[2] = window.CreateText("NavMapKusariLabel", "SubHeader", new Vector(0.005f, 0.121f, 0.0f), null, 0.132f, 0.03f,
                NeuroNetArrivalText.IdsKusari, TextAlignment.Near, StringId.None, true);
            HouseLabels[3] = window.CreateText("NavMapRheinlandLabel", "SubHeader", new Vector(0.065f, -0.15f, 0.0f), null, 0.132f,
                0.03f, NeuroNetArrivalText.IdsRheinland, TextAlignment.Near, StringId.None, true);
            SetHidden([HouseLabels[0], HouseLabels[1], HouseLabels[2], HouseLabels[3]], true);
            ModeTitle = window.CreateText("NavMapFilterTitle", "Normal", new Vector(-0.274f, 0.266f, 0.0f), null, 0.547f, 0.03f, StringId.None,
                TextAlignment.Center, StringId.None, true);

            string name;
            for (int columnIndex = 0; columnIndex < GridSize; columnIndex++)
            {
                name = $"NavMapGridLetter{((char)('A' + columnIndex))}";
                GridColumns[columnIndex] = window.CreateText(name, "Normal", new Vector(columnIndex * 0.07f - 0.279f, -0.294f, 0.0f), null, 0.08f, 0.03f,
                    FormattedStringIds.IdsGridLetters + (uint)columnIndex, TextAlignment.Center, StringId.None, true);
            }
            for (int rowIndex = 0; rowIndex < GridSize; rowIndex++)
            {
                name = $"NavMapGridNumber{(rowIndex + 1)}";
                GridRows[rowIndex] = window.CreateText(name, "Normal", new Vector(-0.309f, 0.252f - rowIndex * 0.07f, 0.0f), null, 0.032f, 0.03f, FormattedStringIds.IdsDigits + 1 + (uint)rowIndex, TextAlignment.Center, StringId.None, true);
            }

            for (int labelIndex = 0; labelIndex < LegendLabelCount; labelIndex++)
            {
                LegendLabels[labelIndex] = window.CreateText(s_legendLabelNames[labelIndex], "Normal", new Vector(-0.159f, s_legendLabelY[labelIndex], 0.0f), null, 0.53f, 0.03f,
                    s_legendLabelIds[labelIndex], TextAlignment.Near, StringId.None, true);
                LegendLabels[labelIndex].Hide();
                SetTextColor(LegendLabels[labelIndex], InterfaceColors.LightBlue, true);
            }

            CloseInfocardButton = window.CreateButton("NavMapCloseInfocardButton", "ui_select_item", new Vector(0.0f, -0.254f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, NeuroNetPlayerInfo.IdsCloseInfocardToolTip, UserCommand.None);
            CloseInfocardText = window.CreateText("NavMapCloseInfocardText", "ButtonText", new Vector(-0.133f, -0.229f, 0.0f), null,
                0.266f, 0.03f, ResourceStrings.IdsCloseButton, TextAlignment.Center, StringId.None, true);
            CloseInfocardButton.Hide();
            CloseInfocardText.Hide();

            for (int rowIndex = 0; rowIndex < ListRowCount; rowIndex++)
            {
                float rowY = 0.171f - rowIndex * 0.03f;
                name = $"NavMapBaseText{rowIndex}";
                ListNameTexts[rowIndex] = window.CreateText(name, "ItemName", new Vector(-0.259f, rowY, 0.0f), null, 0.39f, 0.03f, StringId.None, TextAlignment.Near, StringId.None, true);
                name = $"NavMapBaseSystemText{rowIndex}";
                ListSystemTexts[rowIndex] = window.CreateText(name, "ItemName", new Vector(0.019f, rowY, 0.0f), null, 0.21f, 0.03f, StringId.None, TextAlignment.Near, StringId.None, true);
            }
            ListScroll = window.CreateScroll("NavMapBaseListScroll", new Vector(0.829f, -0.058f, 0.0f), 0.019f, 0.406f, 0, 5, 3, false);
            ListHeaders[0] = window.CreateText("NavMapBaseTitleText", "SubHeader", new Vector(-0.261f, 0.219f, 0.0f), null, 0.279f,
                0.03f, NeuroNetCommodityByBase.IdsBaseTitle, TextAlignment.Near, StringId.None, true);
            ListHeaders[1] = window.CreateText("NavMapSystemTitleText", "SubHeader", new Vector(0.016f, 0.219f, 0.0f), null, 0.219f,
                0.03f, NeuroNetCommodityByBase.IdsSystemTitle, TextAlignment.Near, StringId.None, true);
        }
    }

    private sealed record BriefingControls(TextControl Text, WindowControl ContinueButton, WindowControl ContinueText);

    public class PanelSlide
    {
        public required WindowControl Window;

        public Vector Out;

        public Vector Inside;
    }

    private void SlidePanels(bool shown)
    {
        if (shown == _panelsShown)
        {
            return;
        }
        InterfaceSound.PlayOrRestart(InterfaceSoundId.NavMapExpand);
        ((IButtonMover)this).Begin(0.4f);
        _panelsShown = shown;

        PanelSlide[] slides = new PanelSlide[]
        {
            new() { Window = Controls.LeftWindow, Out = new Vector(1.045f, -0.23f, -0.22f), Inside = new Vector(0.657f, -0.23f, -0.22f) },
            new() { Window = Controls.RightWindow, Out = new Vector(0.19f, -0.23f, -0.22f), Inside = new Vector(0.585f, -0.23f, -0.22f) },
            new()
            {
                Window = Controls.ClearWaypointsButton, Out = new Vector(PanelRight - 0.516f, -0.237f, 0.0f),
                Inside = new Vector(-0.516f, -0.237f, 0.0f)
            },
            new()
            {
                Window = Controls.ClearWaypointsText, Out = new Vector(PanelRight - 0.659f, -0.209f, 0.0f),
                Inside = new Vector(-0.659f, -0.209f, 0.0f)
            },
            new()
            {
                Window = Controls.MissionText, Out = new Vector(PanelLeft + 0.93f, -0.06f, 0.0f),
                Inside = new Vector(0.93f - 0.033f, -0.06f, 0.0f)
            },
            new()
            {
                Window = Controls.MissionTitle, Out = new Vector(PanelLeft + 0.36f, 0.256f, 0.0f),
                Inside = new Vector(0.36f - 0.033f, 0.256f, 0.0f)
            },
            new()
            {
                Window = Controls.AbortButton, Out = new Vector(PanelLeft + 0.53f, -0.23f, 0.0f),
                Inside = new Vector(0.53f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                Window = Controls.AbortText, Out = new Vector(PanelLeft + 0.397f, -0.206f, 0.0f),
                Inside = new Vector(0.397f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                Window = Controls.AbortYesButton, Out = new Vector(PanelLeft + 0.447f, -0.23f, 0.0f),
                Inside = new Vector(0.447f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                Window = Controls.AbortYesText, Out = new Vector(PanelLeft + 0.381f, -0.206f, 0.0f),
                Inside = new Vector(0.381f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                Window = Controls.AbortNoButton, Out = new Vector(PanelLeft + 0.617f, -0.23f, 0.0f),
                Inside = new Vector(0.617f - 0.033f, -0.23f, 0.0f)
            },
            new()
            {
                Window = Controls.AbortNoText, Out = new Vector(PanelLeft + 0.55f, -0.206f, 0.0f),
                Inside = new Vector(0.55f - 0.033f, -0.206f, 0.0f)
            },
            new()
            {
                Window = Controls.RowFrames[0], Out = new Vector(PanelRight - 0.547f, 0.181f, 0.0f),
                Inside = new Vector(0.03f - 0.547f, 0.181f, 0.0f)
            },
            new()
            {
                Window = Controls.RowFrames[1], Out = new Vector(PanelRight - 0.547f, 0.046f, 0.0f),
                Inside = new Vector(0.03f - 0.547f, 0.046f, 0.0f)
            },
            new()
            {
                Window = Controls.RowFrames[2], Out = new Vector(PanelRight - 0.547f, -0.089f, 0.0f),
                Inside = new Vector(0.03f - 0.547f, -0.089f, 0.0f)
            },
            new()
            {
                Window = Controls.RowScroll, Out = new Vector(PanelRight + 0.3261f, -0.058f, 0.0f),
                Inside = new Vector(0.3261f, -0.058f, 0.0f)
            },
            new()
            {
                Window = Controls.RowTexts[0], Out = new Vector(PanelRight - 0.686f, s_rowTextY[0], 0.0f),
                Inside = new Vector(0.03f - 0.686f, s_rowTextY[0], 0.0f)
            },
            new()
            {
                Window = Controls.RowTexts[1], Out = new Vector(PanelRight - 0.686f, s_rowTextY[1], 0.0f),
                Inside = new Vector(0.03f - 0.686f, s_rowTextY[1], 0.0f)
            },
            new()
            {
                Window = Controls.RowTexts[2], Out = new Vector(PanelRight - 0.686f, s_rowTextY[2], 0.0f),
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
            VisitState state = default;
            Player.GetVisitedState(system.GetId().Value, ref state);
            state |= system.GetVisit();
            if (!state.HasFlag(VisitState.Seen))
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
                if (!system.GetObject((int)objectIndex, systemObject) || systemObject.BaseId == BaseId.None)
                {
                    continue;
                }
                VisitState visit = default;
                Player.GetVisitedState(NicknameId.Create(systemObject.Nickname), ref visit);
                visit |= systemObject.Visit;
                if (!visit.HasFlag(VisitState.Seen))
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
        for (int rowIndex = 0; rowIndex < ListRowCount; rowIndex++)
        {
            int index = _firstListEntry + rowIndex;
            if (index >= count)
            {
                Controls.ListNameTexts[rowIndex].Hide();
                Controls.ListSystemTexts[rowIndex].Hide();
                continue;
            }
            Controls.ListNameTexts[rowIndex].Show();
            Controls.ListSystemTexts[rowIndex].Show();
            NavMapEntry entry = _entries[index];
            Controls.ListNameTexts[rowIndex].ReplaceText(_entryNames[entry.NameIndex].Value);
            Controls.ListSystemTexts[rowIndex].ReplaceText(_entrySystemNames[entry.SystemNameIndex].Value);
        }
        int extra = count - ListRowCount;
        if (extra <= 0)
        {
            Controls.ListScroll.Active = false;
            Controls.ListScroll.Visible = false;
        }
        else
        {
            Controls.ListScroll.Active = true;
            Controls.ListScroll.Visible = true;
            Controls.ListScroll.SetScrollRange(0, extra);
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
        OpenGl.Begin(PrimitiveMode.Triangles);
        Rgba edge = InterfaceColors.Waypoint;
        edge.A = 0;
        foreach (NavMapJump jump in _jumps)
        {
            Vector from = jump.From.Model.GetPosition();
            Vector destination = jump.Destination.Model.GetPosition();
            if (jump.Route == JumpRoute.None)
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
        public required NavMapObject?[] Marks;

        public int Count;

        public bool PlayerSystemOnly;

        public float Width;
    }

    private void DrawRoutes()
    {
        if (!_drawn || _view == NavMapView.Universe)
        {
            return;
        }
        SetOverlayTransform(Matrix3.Identity, 0.0f);
        SetOverlayStates();
        OpenGl.BindTexture(Require(_waypathShape).GetPipelineHandle(0));
        OpenGl.Color3ub(0xFF, 0xFF, 0xFF);
        OpenGl.Begin(PrimitiveMode.Triangles);
        Rgba edge = InterfaceColors.Waypoint;
        edge.A = 0;
        MarkRoute[] routes = new MarkRoute[]
        {
            new() { Marks = _waypointMarks, Count = Player.GetWaypointCount(), PlayerSystemOnly = true, Width = 0.0035f },
            new()
            {
                Marks = _objectiveMarks, Count = global::System.Math.Min(Player.GetObjectiveCount(), Player.MaxWaypoints),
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
                    NavMapObject? first = route.Marks[0];
                    if (first == null || !first.Shown || _playerMarker == null)
                    {
                        continue;
                    }
                    if (route.PlayerSystemOnly && Player.GetSystem() != ShownSystem.GetId())
                    {
                        continue;
                    }
                    from = _playerMarker.Model.GetPosition();
                    destination = first.Model.GetPosition();
                }
                else
                {
                    NavMapObject? mark = route.Marks[markIndex];
                    NavMapObject? next = route.Marks[markIndex + 1];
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
            if (++_laneFrame >= LaneFrameCount)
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
        RenderHost.Pipeline.SetTexture(0, Require(shape).GetPipelineHandle(0));
        RenderHost.Pipeline.SetTextureCoordinateIndex(0, 0);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);
        using global::Liberty.Graphics.ScopedRenderState lighting = global::Liberty.Graphics.ScopedRenderState.SetLighting(RenderHost.Pipeline, false);
        uint start = 0;
        if (!SelectMesh(ref s_laneBuffer, ref _laneVertexStart, rebuilt, _laneVertices, _laneVertexCount, _laneIndices, _laneIndexCount, true,
            ref start))
        {
            return;
        }
        DrawPipeline.DrawSelected(global::Liberty.Files.PrimitiveType.TriangleList, start, (uint)_laneIndexCount);
        RenderHost.Pipeline.SetTexture(0, 0);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
    }

    private static ushort[] s_laneQuadCorners = new ushort[] { 0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5 };

    private bool BuildLanesMesh()
    {
        int count = _lanes.Count;
        if (_pan.X == _lanePan.X && _pan.Y == _lanePan.Y && _pan.Z == _lanePan.Z && _laneZoom == _zoom &&
            _laneSystem == ShownSystem.GetId() && _laneCount == count)
        {
            return false;
        }
        _lanePan = _pan;
        _laneZoom = _zoom;
        _laneSystem = ShownSystem.GetId();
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
                _laneIndices[index] = (ushort)(_laneVertexCount + corner);
                index++;
            }
            _laneIndexCount += 12;
            _laneVertexCount += 8;

            for (int side = 0; side < 2; side++)
            {
                Vector fromEdge = new(from.X + sideX, from.Y + sideY, from.Z);
                Vector destinationEdge = new(destination.X + sideX, destination.Y + sideY, destination.Z);
                _laneVertices[vertex] = new NavMapVertex { Position = from, Color = 0xFFFFFFFF, TextureU = 0.5f, TextureV = 0.0f };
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
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);
        using global::Liberty.Graphics.ScopedRenderState lighting = global::Liberty.Graphics.ScopedRenderState.SetLighting(RenderHost.Pipeline, false);
        uint start = 0;
        if (!SelectMesh(ref s_fieldBuffer, ref _fieldVertexStart, rebuilt, _fieldVertices, _fieldVertexCount, _fieldIndices,
            _fieldIndexCount, true, ref start))
        {
            return;
        }
        for (int batchIndex = 0; batchIndex < _fieldBatchCount; batchIndex++)
        {
            Shape? shape = _fieldShapes[_fieldBatchTexture[batchIndex]];
            RenderHost.Pipeline.SetTexture(0, Require(shape).GetPipelineHandle(0));
            RenderHost.Pipeline.SetTextureCoordinateIndex(0, 0);
            RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
            RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
            DrawPipeline.DrawSelected(global::Liberty.Files.PrimitiveType.TriangleList, (uint)_fieldBatchStart[batchIndex] + start, (uint)_fieldBatchIndexCount[batchIndex]);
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
        new(ZoneProperties.Nebula, NebulaFieldTexture)
    };

    private bool BuildFields()
    {
        if (_pan.X == _fieldPan.X && _pan.Y == _fieldPan.Y && _pan.Z == _fieldPan.Z && _fieldZoom == _zoom &&
            _fieldSystem == ShownSystem.GetId())
        {
            _fieldRecountTime += (float)FrameTiming.GetDelta();
            if (_fieldRecountTime < RecountTime)
            {
                return false;
            }
            _fieldRecountTime -= RecountTime;
            int visible = 0;
            foreach (Universe.Zone zone in _fieldZones)
            {
                if ((zone.GetProperties() & ZoneProperties.Fields) == 0)
                {
                    continue;
                }
                if (!GetZoneVisit(zone).HasFlag(VisitState.Seen))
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
        _fieldSystem = ShownSystem.GetId();
        _fieldVertexCount = 0;
        _fieldIndexCount = 0;

        MapFrame frame = GetFrame();
        int lastTexture = -1;
        _fieldBatchCount = 0;
        int vertex = 0;
        global::System.Span<Vector> points = stackalloc Vector[33];
        foreach (Universe.Zone zone in _fieldZones)
        {
            ZoneProperties properties = zone.GetProperties();
            if ((properties & ZoneProperties.Fields) == 0)
            {
                continue;
            }
            if (!GetZoneVisit(zone).HasFlag(VisitState.Seen))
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
            if (texture == NebulaFieldTexture)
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
                texture = NebulaFieldTexture;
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
            else if (_view == NavMapView.Zoomed)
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
            if (texture == NebulaFieldTexture)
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
                _fieldVertices[vertex] = new NavMapVertex
                {
                    Position = points[pointIndex], Color = rgba, TextureU = (points[pointIndex].X - points[32].X) * texels + 0.5f,
                    TextureV = (points[pointIndex].Y - points[32].Y) * texels + 0.5f
                };
                vertex++;
            }
            _fieldVertices[vertex] = new NavMapVertex { Position = points[32], Color = rgba, TextureU = 0.5f, TextureV = 0.5f };
            vertex++;

            _fieldBatchIndexCount[_fieldBatchCount - 1] += 96;
            for (int pointIndex = 0; pointIndex < 32; pointIndex++)
            {
                _fieldIndices[_fieldIndexCount++] = (ushort)(@base + pointIndex);
                _fieldIndices[_fieldIndexCount++] = (ushort)(@base + (pointIndex + 1) % 32);
                _fieldIndices[_fieldIndexCount++] = (ushort)(@base + 32);
            }
        }
        return true;
    }

    private void DrawZoneShapes()
    {
        if (s_mapMode != NavMapMode.Political && s_mapMode != NavMapMode.Patrol && s_mapMode != NavMapMode.Missions && s_mapMode != NavMapMode.Mineable)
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
        using global::Liberty.Graphics.ScopedRenderState lighting = global::Liberty.Graphics.ScopedRenderState.SetLighting(RenderHost.Pipeline, false);
        uint start = 0;
        if (!SelectMesh(ref s_zoneShapeBuffer, ref _zoneShapeVertexStart, rebuilt, _zoneShapeVertices, _zoneShapeVertexCount, _zoneShapeIndices,
            _zoneShapeIndexCount, false, ref start))
        {
            return;
        }
        DrawPipeline.DrawSelected(global::Liberty.Files.PrimitiveType.TriangleList, start, (uint)_zoneShapeIndexCount);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
    }

    private bool IsZoneShown(Universe.Zone zone, int objectiveZoneCount)
    {
        uint factions = zone.GetFactionCount();
        if (s_mapMode == NavMapMode.Political)
        {
            if (factions == 0 || zone.HasPathLabel())
            {
                return false;
            }
        }
        else if (s_mapMode == NavMapMode.Patrol)
        {
            if (factions == 0 || !zone.HasPathLabel())
            {
                return false;
            }
        }
        else if (s_mapMode == NavMapMode.Mineable)
        {
            if (!GetZoneVisit(zone).HasFlag(VisitState.ZoneMineable))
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
        if (!GetZoneVisit(zone).HasFlag(VisitState.Seen))
        {
            return false;
        }
        return true;
    }

    private static ushort[] s_zoneShapeQuadCorners = new ushort[] { 0, 1, 2, 0, 2, 3 };

    private bool BuildZoneShapes()
    {
        int objectiveZoneCount = _objectiveZones.Count;
        List<Universe.StarSystem.ZoneEntry> systemZones = ShownSystem.GetZones();
        if (_pan.X == _zoneShapePan.X && _pan.Y == _zoneShapePan.Y && _pan.Z == _zoneShapePan.Z && _zoneShapeZoom == _zoom &&
            _zoneShapeSystem == ShownSystem.GetId() && _zoneShapeFilter == s_reputationFilter && _zoneShapeMode == s_mapMode)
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
        _zoneShapeSystem = ShownSystem.GetId();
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
            Universe.Zone zone = entry.Zone;
            if (!IsZoneShown(zone, objectiveZoneCount))
            {
                continue;
            }

            float attitude = 0.0f;
            float total = 0.0f;
            uint factions = zone.GetFactionCount();
            for (uint factionIndex = 0; factionIndex < factions; factionIndex++)
            {
                ReputationGroupId faction = default;
                float weight = 0.0f;
                if (!zone.GetFaction((int)factionIndex, ref faction, ref weight))
                {
                    continue;
                }
                float feeling = 0.0f;
                if (Reputation.Vibe.GetGroupFeelingsTowards(reputation, faction, ref feeling))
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
            if (s_mapMode == NavMapMode.Political || s_mapMode == NavMapMode.Patrol)
            {
                if (s_reputationFilter == NavMapReputationFilter.All)
                {
                    if (!(attitude > Reputation.HostileReputation && attitude < Reputation.FriendlyReputation))
                    {
                        continue;
                    }
                }
                else if (s_reputationFilter == NavMapReputationFilter.Hostile)
                {
                    if (attitude > Reputation.HostileReputation)
                    {
                        continue;
                    }
                }
                else if (s_reputationFilter == NavMapReputationFilter.Friendly)
                {
                    if (attitude < Reputation.FriendlyReputation)
                    {
                        continue;
                    }
                }
            }
            Rgba color = NeuroNet.GetReputationColor(attitude);
            if (s_mapMode == NavMapMode.Mineable)
            {
                color = InterfaceColors.Yellow;
            }
            if (s_mapMode != NavMapMode.Patrol && s_mapMode != NavMapMode.Political)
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
                    if (_moving || _view == NavMapView.Zoomed)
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
                _zoneShapeVertices[vertex] = new NavMapColorVertex { Position = points[pointIndex], Color = rgba };
                vertex++;
            }

            var addTriangleFan = (int firstPoint, int pointCount, int centerPoint) =>
            {
                for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
                {
                    _zoneShapeIndices[index] = (ushort)(_zoneShapeVertexCount + firstPoint + pointIndex);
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
                    _zoneShapeIndices[index] = (ushort)(_zoneShapeVertexCount + corner);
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
        if (_view == NavMapView.Universe || GameMode.IsSinglePlayer())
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
            if (member.System != ShownSystem.GetId())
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
            EngineHost.Engine.UpdateInstance(_groupMarker.Instance, 0.0f);
            RenderHost.Renderer.RenderInstance(_mapCamera, _groupMarker.Instance, 1.0f, ObjectRenderOptions, null, null);
        }
    }

    [AllowNull]
    private IFont LabelFont { get => field ?? throw new InvalidOperationException("The map's label font is missing."); set; }

    private void DrawLabels()
    {
        if (s_mapMode == NavMapMode.Legend || s_mapMode == NavMapMode.Infocard || s_mapMode == NavMapMode.Bases)
        {
            return;
        }
        _labels.Clear();
        OpenGl.Disable(GlCapability.Lighting);
        OpenGl.Disable(GlCapability.DepthTest);

        if (DisplayManager.ScreenWidth >= 1600)
        {
            LabelFont = Font.FindFont("NavMap1600");
        }
        else if (DisplayManager.ScreenWidth == 1024)
        {
            LabelFont = Font.FindFont("NavMap1024");
        }
        else if (DisplayManager.ScreenWidth == 1280 || DisplayManager.ScreenWidth == 1152)
        {
            LabelFont = Font.FindFont("NavMap1280");
        }
        else
        {
            LabelFont = Font.FindFont("NavMap800");
        }

        Rgba color = InterfaceColors.LightBlue;
        if (_moving && (_nextView == NavMapView.Universe || _view == _nextView))
        {
            color.A = (byte)DoubleToInt((1.0 - _moveProgress) * 255.0);
        }
        Font.SetColor(color);

        if ((_view != NavMapView.System && _view != NavMapView.Universe) || (_moving && _nextView == NavMapView.Zoomed))
        {
            foreach (NavMapObject @object in _objects)
            {
                @object.Marked = false;
            }
        }

        LabelObjects([ObjectType.Planet]);
        LabelObjects(ObjectTypeSet.Gates);
        LabelObjects([ObjectType.Moon, ObjectType.Station, ObjectType.Capital]);
    }

    private void LabelObjects(ObjectTypeSet types)
    {
        foreach (NavMapObject @object in _objects)
        {
            if (@object.NameIds != StringId.None && @object.Shown && @object.Kind == NavMapObjectKind.Solar && types.Contains(@object.Type))
            {
                MakeLabel(@object);
                DrawLabel(@object);
            }
        }
    }

    private void MakeLabel(NavMapObject @object)
    {
        string name = "";
        if (@object.Label == null)
        {
            @object.Label = new TextBlock();
            @object.Label.SetFont(LabelFont);
            @object.Label.SetSize(1.0f, _labelPlace.Z);
            if (ResourceStrings.Load(@object.NameIds, ref name, 128) == 0)
            {
                name = "";
            }
            @object.Label.SetText(name);
            @object.LabelWidth = (float)LabelFont.GetSize(name, -1).Width;
            return;
        }
        if (@object.Marked == @object.LabelMarked)
        {
            return;
        }
        @object.LabelMarked = @object.Marked;
        if (ResourceStrings.Load(@object.NameIds, ref name, 128) == 0)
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
        @object.LabelWidth = (float)LabelFont.GetSize(text, -1).Width;
    }

    private void DrawLabel(NavMapObject @object)
    {
        float height = LabelFont.GetFixedHeight() * LabelHeightScale * 0.018f;
        bool zoomed = (_view != NavMapView.System && _view != NavMapView.Universe) || (_moving && _nextView == NavMapView.Zoomed);
        Vector position = default;
        if (zoomed)
        {
            Vector place = ToMap(GetFrame(), @object.Position);
            Vector half = _mapSize * 0.5f;
            position.X = place.X / half.X;
            position.Z = -(place.Y / half.Y);
        }
        else
        {
            position.X = @object.Position.X / MapReach;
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
                label.Object.Marked = true;
            }
            return;
        }

        Vector point = new(labelX, labelY + 0.05f, _labelPlace.Z);
        TextBox box = new()
        {
            X = 0.0f, Y = 0.0f, Width = 0.0f, Height = 0.0f, HorizontalAlign = TextAlignment.Near, VerticalAlign = TextAlignment.Near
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

    private bool PlaceLabel(ref float labelX, ref float labelY, float width, float height, NavMapObject @object)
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
        _labels.Add(new NavMapLabel { X = labelX, Y = labelY, Width = width * 1.4f, Height = height * 1.4f, Object = @object });
        return true;
    }

    public static void SetGroupPositions(IEnumerable<GroupPosition> positions)
    {
        s_groupPositions.Clear();
        foreach (GroupPosition element in positions)
        {
            GroupPosition member = element;
            if (member.Base != BaseId.None)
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
        for (float line = -99999.0f; row < GridSize && scaledZ >= line; line += 33333.0f)
        {
            row++;
        }
        int column = 0;
        for (float line = -99999.0f; column < GridSize && scaledX >= line; line += 33333.0f)
        {
            column++;
        }

        string rowText = "";
        ResourceStrings.Load(FormattedStringIds.IdsDigits + 1 + (uint)row, ref rowText, 16);
        string columnText = "";
        ResourceStrings.Load(FormattedStringIds.IdsGridLetters + (uint)column, ref columnText, 16);
        text = ResourceFormat.FormatWide(format, rowText, columnText);
    }

    public static Universe.Zone? FindZone(Universe.StarSystem system, in Vector position, bool requireName, bool requireInfocard)
    {
        SpatialPartition<Universe.Zone>? tree = system.GetZoneTree();
        if (tree == null)
        {
            return null;
        }

        Universe.Zone? best = null;
        SpatialPartition<Universe.Zone>.QueryResult found = new();
        if (tree.Query(new Geometry.Sphere(position, 0.1f), found) > 0)
        {
            float smallest = 1e20f;
            for (uint resultIndex = 0; resultIndex < found.Count; resultIndex++)
            {
                Universe.Zone zone = found.Require(resultIndex);
                if (requireName && zone.GetName() == StringId.None)
                {
                    continue;
                }
                if (requireInfocard && zone.GetIdsInfo() == StringId.None)
                {
                    continue;
                }
                VisitState visit = GetZoneVisit(zone);
                if (!visit.HasFlag(VisitState.Seen))
                {
                    continue;
                }
                if (requireInfocard && !visit.HasFlag(VisitState.ZoneDescribed))
                {
                    continue;
                }
                if (!zone.InZoneXz(position, 0.0f))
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

    internal static StringId[] s_unlistedNames = [StringId.None, (StringId)0x3FC27, (StringId)0x3FC2E, (StringId)0x3FC28, (StringId)0xEB41, (StringId)0xEB3F, (StringId)0x300EA, (StringId)0x30052, (StringId)0x3009C, (StringId)0x3009D, (StringId)0x300BF];

    public static bool IsListedName(StringId name)
    {
        foreach (StringId id in s_unlistedNames)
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
        if (s_pendingSystem != SystemId.None)
        {
            KeyMap.SendEvent(UserCommand.NavMap, false);
        }
    }

    public static void SetPendingSystem(ObjectId @object) => SetPendingSystem(@object.Value, false);

    public static void SetPendingSystem(uint nicknameId, bool isZone)
    {
        for (Universe.StarSystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            if (isZone)
            {
                foreach (Universe.StarSystem.ZoneEntry entry in system.GetZones())
                {
                    if (entry.Zone.GetId() == nicknameId)
                    {
                        s_pendingPosition = entry.Zone.GetPosition();
                        s_hasPendingPosition = true;
                        s_pendingSystem = system.GetId();
                        return;
                    }
                }
                continue;
            }

            if (system.GetId().Value == nicknameId)
            {
                s_pendingSystem = system.GetId();
                return;
            }
            Universe.StarSystem.SystemObject systemObject = new();
            uint count = system.GetObjectCount();
            for (uint objectIndex = 0; objectIndex < count; objectIndex++)
            {
                if (system.GetObject((int)objectIndex, systemObject) && NicknameId.Create(systemObject.Nickname) == nicknameId)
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

    internal const StringId IdsHiddenSystem = (StringId)0x62A;

    internal const StringId IdsUniverse = (StringId)0x505;

    internal const StringId IdsGridSquare = (StringId)0x54D;

    internal const StringId IdsWaypointNumber = (StringId)0x54B;

    internal const StringId IdsWaypointSystem = (StringId)0x54C;

    internal const StringId IdsObjectiveStep = (StringId)0x4DF;

    internal const StringId IdsObjective = (StringId)0x331C;

    internal const StringId IdsAbortSingle = (StringId)0x4DB;

    internal const StringId IdsAbortMulti = (StringId)0x689;

    internal const StringId IdsPlayerPosition = (StringId)0x219A;

    internal const StringId IdsWaypointMark = (StringId)0x219B;

    internal static StringId[] s_modeTitles = [(StringId)0x53A, (StringId)0x53B, (StringId)0x53C, (StringId)0x53D, (StringId)0x550, (StringId)0x551, FormattedStringIds.IdsSpace, (StringId)0x3C8];

    internal static string[] s_fieldShapeNames = new string[] { "asteroidtest", "nav_terrain_debris", "dustcloud", "nav_terrain_mines", "nav_terrain_badlands", "nav_terrain_ice", "nav_terrain_lava", "nav_terrain_nomadast", "nav_terrain_ice" };

    internal const string SpaceObjectsFolder = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\";

    internal const string SpaceObjectsMaterial = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\spaceobjects.mat";

    internal const int MaxLaneVertices = 1024;

    internal const int MaxLaneIndices = 3072;

    internal const int MaxFieldVertices = 1536;

    internal const int MaxFieldIndices = 4608;

    internal const int MaxFieldBatches = 16;

    internal const int MaxZoneShapeVertices = 6000;

    internal const int MaxZoneShapeIndices = 18000;

    internal static readonly global::Liberty.Rendering.Meshes.RenderOptions MapRenderOptions = new() { SkipCulling = true };

    internal static readonly global::Liberty.Rendering.Meshes.RenderOptions ObjectRenderOptions = MapRenderOptions with { Lod = global::Liberty.Rendering.Meshes.LodMode.Relative };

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

        public NavMapObjectKind Kind;

        public ObjectType Type;
        public Object3D Model = new();
        public Vector Position;
        public float Radius;

        public float BaseRadius;

        public float Angle;
        public bool Shown;

        public StringId NameIds;

        public StringId InfocardIds;

        public PulseColor PulseColor;

        public int? MarkNumber;

        public int WaypointNumber;

        public Universe.StarSystem? System;

        public Universe.StarSystem RequiredSystem => System ?? throw new InvalidOperationException("The map object has no star system.");

        public float PulseSpeed;

        public float Pulse;

        public ObjectId ObjectId;

        public uint VisitId => ObjectId != ObjectId.None ? ObjectId.Value : System?.GetId().Value ?? 0;
        public VisitState Visit;
        public TextBlock? Label;

        public float LabelWidth;

        public bool LabelMarked;

        public bool Marked;

        public void SetPulseColor(int value, int alpha)
        {
            float level = (byte)value * (1.0f / 255.0f);
            float opacity = (byte)alpha * (1.0f / 255.0f);
            switch (PulseColor)
            {
                case PulseColor.Red:
                    Model.Color.R = 1.0f;
                    Model.Color.G = level;
                    Model.Color.B = level;
                    Model.Color.Alpha = opacity;
                    break;
                case PulseColor.Green:
                    Model.Color.G = 1.0f;
                    Model.Color.R = level;
                    Model.Color.B = level;
                    Model.Color.Alpha = opacity;
                    break;
                case PulseColor.Blue:
                    Model.Color.B = 1.0f;
                    Model.Color.R = level;
                    Model.Color.G = level;
                    Model.Color.Alpha = opacity;
                    break;
                case PulseColor.Cyan:
                    Model.Color.R = level;
                    Model.Color.G = 1.0f;
                    Model.Color.B = 1.0f;
                    Model.Color.Alpha = opacity;
                    break;
                case PulseColor.Magenta:
                    Model.SetColor(new Rgba(0xFF, (byte)value, 0xFF, (byte)alpha));
                    break;
                case PulseColor.Yellow:
                    Model.SetColor(new Rgba(0xFF, 0xFF, (byte)value, (byte)alpha));
                    break;
                case PulseColor.Gray:
                    Model.SetColor(new Rgba((byte)value, (byte)value, (byte)value, (byte)alpha));
                    break;
            }
        }
    }

    public class NavMapEntry
    {
        public SystemId SystemId;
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
        public required NavMapObject Object;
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
        public required NavMapObject From;

        public required NavMapObject Destination;

        public JumpRoute Route;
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

    internal static NavMapMode s_mapMode = NavMapMode.Physical;

    internal static NavMapReputationFilter s_reputationFilter = NavMapReputationFilter.All;

    internal static bool s_labelsShown = true;

    internal static global::Liberty.Graphics.RenderPipeline? s_vertexBufferPipeline;

    internal static global::Liberty.Graphics.RenderPipeline? s_indexBufferPipeline;

    internal static global::Liberty.Graphics.RenderPipeline? s_drawPipeline;

    private static global::Liberty.Graphics.RenderPipeline VertexBufferPipeline =>
        s_vertexBufferPipeline ?? throw new InvalidOperationException("The navigation map has no vertex buffer pipeline.");

    private static global::Liberty.Graphics.RenderPipeline IndexBufferPipeline =>
        s_indexBufferPipeline ?? throw new InvalidOperationException("The navigation map has no index buffer pipeline.");

    private static global::Liberty.Graphics.RenderPipeline DrawPipeline =>
        s_drawPipeline ?? throw new InvalidOperationException("The navigation map has no drawing pipeline.");

    internal static uint s_fieldBuffer = 0;

    internal static uint s_zoneShapeBuffer = 0;

    internal static uint s_laneBuffer = 0;

    internal static SystemId s_pendingSystem = SystemId.None;

    internal static bool s_hasPendingPosition = false;

    internal static Vector s_pendingPosition;

    internal static List<GroupPosition> s_groupPositions = [];

    internal static VisitState GetZoneVisit(Universe.Zone zone)
    {
        VisitState state = default;
        Player.GetVisitedState(zone.GetId(), ref state);
        return state | zone.GetVisit();
    }

    internal static void SetTextColor(WindowControl text, in Rgba color, bool used)
    {
        text.SetCustomColor(color, used);
    }

    internal static void SetHidden(global::System.ReadOnlySpan<WindowControl> controls, bool hidden)
    {
        foreach (WindowControl control in controls)
        {
            control.SetShown(!hidden);
        }
    }

    internal static void ScaleModel(WindowControl control, float factor)
    {
        Liberty.Engine.Mathematics.Transform modelTransform = EngineHost.Engine.GetTransform(control.Object.Instance);
        modelTransform.Orientation.Scale(factor);
        EngineHost.Engine.SetTransform(control.Object.Instance, modelTransform);
    }

    internal static void SetRichText(RichTextWindow window, RenderDisplayList list)
    {
        window.Clear();
        window.Append(list);
        window.SetScroll(0, 0);
    }

    internal static void SetRichText(RichTextWindow window, string text)
    {
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        RichText.Read(text, (uint)text.Length, list, false);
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

    internal static string SpaceObjectFile(string model)
    {
        return SpaceObjectsFolder + model + ".3db";
    }

    internal static bool LoadSpaceObject(NavMapObject @object, string model)
    {
        string file = SpaceObjectFile(model);
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
        if (!Path.Exists(path))
        {
            return false;
        }
        @object.Model.Load(file, SpaceObjectsMaterial, true);
        return true;
    }

    internal static float CenterAngle(ObjectType type, float pointX, float pointZ)
    {
        if (type is not (ObjectType.Moon or ObjectType.Planet))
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

    internal static bool SelectMesh(ref uint buffer, ref uint vertexStart, bool rebuilt, NavMapColorVertex[] vertices, int vertexCount, ushort[] indices, int indexCount, bool textured, ref uint start)
    {
        if (rebuilt || VertexBufferPipeline.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            if (buffer != 0)
            {
                VertexBufferPipeline.DestroyVertexBuffer(buffer);
                buffer = 0;
            }
            global::Liberty.Platform.VertexFormat format = global::Liberty.Platform.VertexFormat.Xyz | global::Liberty.Platform.VertexFormat.Diffuse;
            if (textured)
            {
                format |= global::Liberty.Platform.VertexFormat.Texture1;
            }
            if (VertexBufferPipeline.CreateVertexBuffer(format, (uint)vertexCount, dynamic: false, out buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }

            global::Liberty.Graphics.VertexBufferDescription vertexDescription = new();
            vertexDescription.IsArrayOfStructures = true;
            vertexDescription.Positions = vertexDescription.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(vertices, 0) };
            vertexDescription.Positions = vertexDescription.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            vertexDescription.Positions = vertexDescription.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapColorVertex>() };
            vertexDescription.Colors = vertexDescription.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            vertexDescription.Colors = vertexDescription.Colors with { Size = sizeof(uint) };
            vertexDescription.Colors = vertexDescription.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapColorVertex>() };
            vertexDescription.Format = format;
            vertexDescription.VertexCount = vertexCount;
            vertexStart = 0;
            if (VertexBufferPipeline.CopyVertices(buffer, ref vertexStart, vertexDescription, 0, (uint)vertexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
            if (VertexBufferPipeline.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
        }
        start = 0;
        if (IndexBufferPipeline.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref start, indices, (uint)indexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        return IndexBufferPipeline.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, vertexStart) == global::Liberty.Graphics.GraphicsResult.Ok;
    }

    internal static bool SelectMesh(ref uint buffer, ref uint vertexStart, bool rebuilt, NavMapVertex[] vertices, int vertexCount, ushort[] indices, int indexCount, bool textured, ref uint start)
    {
        if (rebuilt || VertexBufferPipeline.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            if (buffer != 0)
            {
                VertexBufferPipeline.DestroyVertexBuffer(buffer);
                buffer = 0;
            }
            global::Liberty.Platform.VertexFormat format = global::Liberty.Platform.VertexFormat.Xyz | global::Liberty.Platform.VertexFormat.Diffuse;
            if (textured)
            {
                format |= global::Liberty.Platform.VertexFormat.Texture1;
            }
            if (VertexBufferPipeline.CreateVertexBuffer(format, (uint)vertexCount, dynamic: false, out buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }

            global::Liberty.Graphics.VertexBufferDescription vertexDescription = new();
            vertexDescription.IsArrayOfStructures = true;
            vertexDescription.Positions = vertexDescription.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(vertices, 0) };
            vertexDescription.Positions = vertexDescription.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            vertexDescription.Positions = vertexDescription.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            vertexDescription.Colors = vertexDescription.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            vertexDescription.Colors = vertexDescription.Colors with { Size = sizeof(uint) };
            vertexDescription.Colors = vertexDescription.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            vertexDescription.MapCoordinates[0] = vertexDescription.MapCoordinates[0] with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() + sizeof(uint))
            };
            vertexDescription.MapCoordinates[0] = vertexDescription.MapCoordinates[0] with { Size = 2 * sizeof(float) };
            vertexDescription.MapCoordinates[0] = vertexDescription.MapCoordinates[0] with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<NavMapVertex>() };
            vertexDescription.Format = format;
            vertexDescription.VertexCount = vertexCount;
            vertexStart = 0;
            if (VertexBufferPipeline.CopyVertices(buffer, ref vertexStart, vertexDescription, 0, (uint)vertexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
            if (VertexBufferPipeline.SelectVertexBuffer(buffer) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                return false;
            }
        }
        start = 0;
        if (IndexBufferPipeline.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref start, indices, (uint)indexCount) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        return IndexBufferPipeline.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, vertexStart) == global::Liberty.Graphics.GraphicsResult.Ok;
    }

    internal static bool FindDockingObject(Universe.StarSystem system, BaseId @base, ref Vector position)
    {
        Universe.StarSystem.SystemObject systemObject = new();
        uint count = system.GetObjectCount();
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

    internal static Vector GetBasePosition(BaseId @base, SystemId systemId)
    {
        Universe.StarSystem? system = Universe.GetSystem(systemId);
        if (system != null)
        {
            Vector position = default;
            if (FindDockingObject(system, @base, ref position))
            {
                return position;
            }
            StringId infocard = StringId.None;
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
        ClientMain.Server.RequestGroupPositions(Player.ClientId);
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

    internal static bool IsPlayerSystem(NavMapObject @object)
    {
        return Player.GetSystem() == @object.RequiredSystem.GetId();
    }

    internal static bool OnWaypointRoute(NavMapObject @object)
    {
        if (IsPlayerSystem(@object))
        {
            return true;
        }
        int count = Player.GetWaypointCount();
        for (int waypointIndex = 0; waypointIndex < count; waypointIndex++)
        {
            if (Player.RequireWaypoint(waypointIndex).SystemId == @object.RequiredSystem.GetId())
            {
                return true;
            }
        }
        return false;
    }

    internal static void SetOverlayStates()
    {
        OpenGl.Disable(GlCapability.Lighting);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
    }

    internal static void SetOverlayTransform(in Matrix3 orientation, float depth)
    {
        OpenGl.WorldTransform(null, new Liberty.Engine.Mathematics.Transform(orientation, new Vector(0.0f, 0.0f, depth)));
    }

    internal static Liberty.Engine.Mathematics.Transform GetZoneTransform(Universe.Zone zone, float scale)
    {
        Liberty.Engine.Mathematics.Transform zoneTransform = zone.GetTransform();
        zoneTransform.Translation.X *= scale;
        zoneTransform.Translation.Z *= scale;
        zoneTransform.Translation.Y = 0.0f;
        return zoneTransform;
    }

    internal static Vector CirclePoint(in Liberty.Engine.Mathematics.Transform circleTransform, float radius, float angle)
    {
        return circleTransform * new Vector(global::System.MathF.Sin(angle) * radius, 0.0f, global::System.MathF.Cos(angle) * radius);
    }

    internal static Vector EdgePoint(Universe.Zone zone, in Liberty.Engine.Mathematics.Transform zoneTransform, float scale, float angle)
    {
        Vector direction = new(global::System.MathF.Sin(angle), 0.0f, global::System.MathF.Cos(angle));
        direction *= zone.GetEdgeDistance(direction) * scale;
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

    internal const StringId IdsUniverseMapTip = (StringId)0x219C;
    internal const StringId IdsToggleLabelsTip = (StringId)0x416;
    internal const StringId IdsMissionBriefing = (StringId)0x627;
    internal const StringId IdsContinueMissionTip = (StringId)0x326;
    internal const StringId IdsPlayerLocationTip = (StringId)0x4DE;
    internal const StringId IdsNoBestPath = (StringId)0x573;
    internal const StringId IdsLegendTip = (StringId)0x54E;
    internal const StringId IdsBaseListTip = (StringId)0x3C7;
    internal const StringId IdsPhysicalMapTip = (StringId)0x4D3;
    internal const StringId IdsPoliticalMapTip = (StringId)0x4D4;
    internal const StringId IdsPatrolPathMapTip = (StringId)0x521;
    internal const StringId IdsMineableZonesMapTip = (StringId)0x54F;
    internal const StringId IdsMissionZonesTip = (StringId)0x522;
    internal const StringId IdsNeutralTip = (StringId)0x559;
    internal const StringId IdsHostileTip = (StringId)0x55A;
    internal const StringId IdsFriendlyTip = (StringId)0x55B;
    internal const StringId IdsZoomInTip = (StringId)0x4D5;
    internal const StringId IdsZoomOutTip = (StringId)0x4D6;
    internal const StringId IdsSetWaypointTip = (StringId)0x4D7;
    internal const StringId IdsClearWaypointTip = (StringId)0x4D8;
    internal const StringId IdsInformationTip = (StringId)0x4D9;
    internal const StringId IdsSetBestPathTip = (StringId)0x56E;
    internal const StringId IdsSystemMapTip = (StringId)0x571;
    internal const StringId IdsTargetObjectTip = (StringId)0x572;
    internal const StringId IdsClearAllWaypointsTip = (StringId)0x327;
    internal const StringId IdsClearAllWaypoints = (StringId)0x219D;
    internal const StringId IdsAbortMissionTip = (StringId)0x328;
    internal const StringId IdsAbortMission = (StringId)0x4DA;
    internal const StringId IdsConfirmAbortTip = (StringId)0x329;
    internal const StringId IdsCancelAbortTip = (StringId)0x32A;

    internal const int InfoRowCount = 3;
    internal const int ListRowCount = 15;
    internal const int GridSize = 8;
    internal const int DigitCount = 10;
    internal const int ReputationFilterCount = 3;
    internal const int LegendLabelCount = 5;
    internal const int FieldShapeCount = 9;
    internal const int LaneFrameCount = 16;
    internal const int NebulaFieldTexture = 2;
    internal const int MaxObjectiveMarks = 99;
}
