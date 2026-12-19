using System;
using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Missions;
using Liberty.Game.Content.Personalities;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content;

public sealed class ContentModule
{
    internal BasePop? _basePop;

    internal readonly Dictionary<ClientId, BaseVisit> _baseVisits = new();

    public static ContentObject? CreateInstance(uint id, string? name, Controllers.CreateParameters? parameters)
    {
        if (string.Equals(name, GameSupport.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new GameSupport(id);
        }
        if (string.Equals(name, SpaceSupport.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new SpaceSupport(id);
        }
        if (string.Equals(name, BaseSupport.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new BaseSupport();
        }
        if (string.Equals(name, DestroyMission.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new DestroyMission(id, parameters);
        }
        if (string.Equals(name, SpacePop.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new SpacePop(id);
        }
        if (string.Equals(name, BasePop.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new BasePop(id);
        }
        if (string.Equals(name, StoryLauncher.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new StoryLauncher(id);
        }
        if (string.Equals(name, Story.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Story(id, Required());
        }
        if (string.Equals(name, Mission01a.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission01a(id, parameters);
        }
        if (string.Equals(name, Mission01b.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission01b(id, parameters);
        }
        if (string.Equals(name, Mission02.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission02(id, parameters);
        }
        if (string.Equals(name, Mission03.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission03(id, parameters);
        }
        if (string.Equals(name, Mission04.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission04(id, parameters);
        }
        if (string.Equals(name, Mission05.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission05(id, parameters);
        }
        if (string.Equals(name, Mission06.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission06(id, parameters);
        }
        if (string.Equals(name, Mission07.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission07(id, parameters);
        }
        if (string.Equals(name, Mission08.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission08(id, parameters);
        }
        if (string.Equals(name, Mission09.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission09(id, parameters);
        }
        if (string.Equals(name, Mission10.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission10(id, parameters);
        }
        if (string.Equals(name, Mission11.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission11(id, parameters);
        }
        if (string.Equals(name, Mission12.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission12(id, parameters);
        }
        if (string.Equals(name, Mission13.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new Mission13(id, parameters);
        }
        if (string.Equals(name, GenericMission.Name, StringComparison.OrdinalIgnoreCase))
        {
            return new GenericMission(id, Required());
        }
        return null;

        Controllers.CreateParameters Required() =>
            parameters ?? throw new InvalidOperationException("The controller needs create parameters.");
    }

    public static void DestroyInstance(ContentObject? instance)
    {
        instance?.Delete();
    }

    internal readonly SortedDictionary<BaseId, BaseInfo> _baseInfos = new();

    internal readonly List<string>[][][] _genericScripts =
        Arrays.New((int)ScriptSegment.Count, () => Arrays.New(2, () => Arrays.New(2, () => new List<string>())));

    internal readonly SortedDictionary<uint, List<string>> _gcsExclusions = new();

    internal readonly List<NewsItem> _news = new();

    internal readonly SortedDictionary<ReputationGroupId, List<(BonusLoot loot, float weight)>> _bonusLoot = new();

    internal float _bonusLootChance = 0.0f;

    internal VignetteGenerator? _vignetteGenerator;

    internal readonly SortedList<float, int> _difficultyMoney = new();
    internal readonly SortedDictionary<int, List<float>> _rankDifficulty = new();

    internal readonly Dictionary<GcsHandlerKind, GcsHandler> _gcsHandlersByKind = new();

    internal bool _gcsEnabled = true;
    internal double _gcsDefaultInterval = 12.0;
    internal readonly Dictionary<GcsEventKind, List<GcsHistoryEntry>> _gcsHistory = new();
    internal readonly Dictionary<GcsEventKind, float> _gcsIntervals = new();
    internal readonly Dictionary<GcsEventKind, float> _gcsChances = new();
    internal readonly HashSet<GcsEventKind> _receiverKinds = new();
    internal readonly HashSet<GcsEventKind> _senderKinds = new();

    internal readonly GcsHandlerList _gcsHandlers = new();
    internal readonly LinkedList<DockReservation> _dockRequests = new();
    internal readonly LinkedList<DockReservation> _dockQueue = new();
    internal readonly LinkedList<NpcShip?> _behaviorShips = new();

    private static ContentModule? s_current;

    public static ContentModule Current => s_current ?? throw new InvalidOperationException("The content module is not loaded.");

    public static bool IsLoaded => s_current != null;

    private ContentModule()
    {
        s_current = this;

        _gcsManager = new();

        _ = new VignetteDecisionTree();
    }

    private int _loadCount;

    public static ContentModule Load()
    {
        if (!IsLoaded)
        {
            _ = new ContentModule();
        }
        Current._loadCount++;
        return Current;
    }

    public void Free()
    {
        if (--_loadCount == 0)
        {
            s_current = null;
        }
    }

    internal readonly SortedDictionary<uint, KillableSolar> _killableSolars = new();
    internal readonly List<VignetteCriticalLoot> _criticalLoots = new();

    internal int _lastShipGroupId = 0;

    internal float _battleReturnTime = 30.0f;

    internal readonly SortedDictionary<uint, Formation> _formations = new();

    internal double _gameTime = 0.0;
    internal uint _serialNumber = 0;

    internal readonly GcsManager _gcsManager;

    internal MessageRouter? _messageRouter;

    internal MessageRouter RequiredMessageRouter =>
        _messageRouter ?? throw new InvalidOperationException("The content module has no message router.");

    internal uint _spaceSupportId = 0;

    internal uint _spacePopController;

    public uint SpacePopController => _spacePopController;

    internal bool _attackClamp = false;
    internal bool _scanClamp = false;

    internal readonly Dictionary<uint, Dialog> _dialogs = new();

    internal readonly SortedDictionary<ClientId, ContentPlayer> _players = new();

    internal readonly List<LootProperties> _lootProperties = new();
    internal readonly List<PhantomLoot> _phantomLoot = new();

    internal bool _resendObjectives = true;

    internal int _nextSceneId = 1;

    internal readonly List<SystemId> _loadedSystems = new();

    internal BaseId _firstVisitBase;

    private const uint FirstContentTimerId = 6;

    internal uint _nextTimerId = FirstContentTimerId;

    public static uint NextTimerId()
    {
        return ContentModule.Current._nextTimerId++;
    }

    internal readonly SortedDictionary<uint, NpcShipArchetype> _npcShipArchetypes = new();

    internal readonly SortedDictionary<uint, NpcCharacter> _npcCharacters = new();

    internal readonly Dictionary<uint, PilotRecord> _pilots = new();
    internal readonly Dictionary<uint, ShipAi.Personality.EvadeDodgeUse> _evadeDodgeBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.EvadeBreakUse> _evadeBreakBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.BuzzHeadTowardUse> _buzzHeadTowardBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.BuzzPassByUse> _buzzPassByBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.TrailUse> _trailBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.StrafeUse> _strafeBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.EngineKillUse> _engineKillBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.RepairUse> _repairBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.GunUse> _gunBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.MineUse> _mineBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.MissileUse> _missileBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.DamageReactionSettings> _damageReactionBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.MissileReactionSettings> _missileReactionBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.CountermeasureUse> _countermeasureBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.FormationUse> _formationBlocks = new();
    internal readonly Dictionary<uint, ShipAi.Personality.JobSettings> _jobBlocks = new();

    internal readonly List<ToughnessPoint> _toughnessScale = new();

    internal readonly VectorSet<uint> _objectiveZones = new();

    internal readonly SortedDictionary<ReputationGroupId, FactionEmpathy> _empathy = new();

    internal readonly Dictionary<ReputationGroupId, FactionProperties> _factionProperties = new();
    internal readonly Dictionary<ReputationGroupId, FactionNames> _factionNames = new();

    internal readonly VectorSet<ReputationGroupId> _factionGroups = new();

    internal readonly List<RankDifficulty> _rankDifficulties = new();

    internal int _vignetteShipCount = 0;
    internal int _vignetteSolarCount = 0;

    internal readonly ReputationGroupEnumerator _allReputationGroups = new();
    internal bool _allReputationGroupsEnumerated = false;

    internal readonly SpaceSupport.ReputationObject[] _reputationObjects = Arrays.New<SpaceSupport.ReputationObject>(32);

    internal readonly SortedDictionary<uint, VectorSet<uint>> _shipClasses = new();

    internal readonly SortedDictionary<ArchetypeId, List<uint>> _shipProperties = new();
    internal bool _shipPropertiesRead = false;

    internal readonly SortedDictionary<uint, SolarFormation> _solarFormations = new();

    internal readonly List<VoiceLineLength> _voiceLines = new();

    internal bool _tradelaneAttacks = true;
    internal (MissionKind Type, int Seed)? _forcedMission;
    internal bool _randomPop = true;
    internal bool _hostileClampOn = true;
    internal bool _randomPopSolarDetection = true;

    internal readonly List<SpacePop.EncounterZone> _encounterZones = new();

    internal readonly SortedDictionary<ObjectId, LinkedList<NpcShipInfo>> _queuedNpcShips = new();

    internal readonly NpcShipEvents _npcShipEvents = new();

    internal readonly VectorSet<ObjectId> _npcLockedGates = new();
    internal readonly List<LockedGate> _lockedGates = new();

    internal readonly List<DockActivation> _dockActivations = new();
    internal readonly List<DockActivation> _pendingDockActivations = new();

    internal uint _mission = 0;

    public uint StoryMission => _mission;

    internal bool _systemPathsComputed = false;

    internal readonly SortedDictionary<SystemId, SystemInfo> _systems = new();

    internal readonly SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>> _shortestPaths = new();
    internal readonly SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>> _legalPaths = new();
    internal readonly SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>> _illegalPaths = new();

    internal readonly List<VoiceInfo> _voices = new();
}
