using System;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.RandomMissions;

public class DestroyMissionCreator : MissionCreator
{
    public override void DestroyParameters()
    {
    }

    private CountedReference<DestroyMissionInfo> _info = new();

    protected override void Destruct()
    {
        _info.Release();
        base.Destruct();
    }

    private void NewInfo()
    {
        _info.Release();
        _info.Object = new DestroyMissionInfo();
    }

    private MissionCreationResult Finish()
    {
        VignetteParameters parameters = new();
        parameters.OfferGroup = _info.Required.OfferGroup;
        parameters.EnemyGroup = _info.Required.EnemyGroup;
        parameters.Reward = _info.Required.Reward;
        parameters.ReputationReward = _info.Required.ReputationReward;
        parameters.ReputationHit = _info.Required.ReputationHit;
        parameters.OfferBase = _info.Required.OfferBase;
        parameters.Difficulty = _info.Required.Difficulty;
        parameters.Zone = _info.Required.ObjectiveZone;
        parameters.Position = _info.Required.ObjectivePosition;
        parameters.Player = _info.Required.Player;
        parameters.System = _info.Required.System;

        CountedReference<EncounterDescription> encounter = new();

        GameRandom.Seed(_info.Required.RandomSeed);
        VignetteGenerator generator = ContentModule.Current._vignetteGenerator ?? throw new InvalidOperationException("The content module has no vignette generator.");
        if (generator.Create(parameters, encounter, _info.Required.TreePath))
        {
            _info.Required.Encounters.Add(new CountedReference<EncounterDescription>(encounter.Required));
            _info.Required.Text.CopyFrom(encounter.Required.Title);
        }

        MissionCreationResult result = _info.Required.Encounters.Count == 0 ? MissionCreationResult.NoEncounter : MissionCreationResult.Created;
        encounter.Release();
        return result;
    }

    public override bool Load(IniFileReader ini, ref Controllers.CreateParameters? parameters, ClientId player)
    {
        bool loaded = false;
        IniFileReader.State position = new();

        ini.GetState(position);
        ini.Reset();

        NewInfo();
        _info.Required.Player = player;

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("RandomMission"))
            {
                while (ini.ReadValue())
                {
                    _info.Required.ReadValue(ini);
                }
                loaded = Finish() == MissionCreationResult.Created;
            }
        }

        ini.SetState(position);
        parameters = _info.Object;
        return loaded;
    }

    public override void Describe(Controllers.CreateParameters? parameters, MissionVendorOfferDescription description)
    {
        DestroyMissionInfo offer = (DestroyMissionInfo?)parameters ?? throw new InvalidOperationException("There is no mission to describe.");

        description.Base = offer.OfferBase;
        description.MissionType = offer.Encounters[0].Required.MissionType;

        description.Destination.BeginMadLib(IdsOfferSystem);
        description.Destination.AppendSystem(_info.Required.System);

        StringId name = StringId.None;
        description.Title.BeginMadLib(IdsOfferFaction);
        Reputations.GetGroupName(offer.OfferGroup, ref name);
        description.Title.AppendString(name);

        description.Text.CopyFrom(offer.Text);
        description.Reward = (uint)offer.Reward;
        description.Client = offer.Player;
    }

    private bool IsBlocked(SystemId origin, SystemId destination, ClientId player)
    {
        if (origin == destination)
        {
            return false;
        }
        if (origin == SystemId.None || destination == SystemId.None || player == ClientId.None)
        {
            return true;
        }

        VectorSet<ObjectId> locked = new();
        GateLocks.GetLockedGates(player, locked);

        SystemId system = origin;
        while (system != destination)
        {
            ObjectId gate = SystemPaths.GetNextJump(system, destination, _info.Required.JumpPreference);
            if (gate == ObjectId.None || locked.Contains(gate))
            {
                return true;
            }
            SystemPaths.GetJumpDestination(system, gate, ref system);
        }

        return false;
    }

    public override bool Accept(FormattedText text)
    {
        SystemId system = SystemId.None;
        GameApi.GetSystem(ref system, _info.Required.OfferBase);

        if (system != _info.Required.System && IsBlocked(system, _info.Required.System, _info.Required.Player))
        {
            text.BeginMadLib(IdsUnreachable);
            return false;
        }

        return true;
    }

    private void FindZones(SystemInfo system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= 0.0f)
        {
            return;
        }

        global::System.Span<uint> found = stackalloc uint[(int)MaxZones];
        uint count = 0;
        StarSystems.InZones(system.GetId(), position, TravelSpeed * range, found, MaxZones, ref count);

        for (uint zoneIndex = 0; zoneIndex < count; zoneIndex++)
        {
            SystemZone? zone = system.FindZone(found[(int)zoneIndex]);
            if (zone != null && (zone.LawfulMissions || zone.UnlawfulMissions))
            {
                zones.AddUnique(found[(int)zoneIndex]);
            }
        }
    }

    private void FindLaneZones(ClientId player, SystemInfo system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= LaneTime)
        {
            return;
        }

        VectorSet<TradeLane> lanes = new();
        system.FindLanes(position, TravelSpeed * range, lanes);

        foreach (TradeLane lane in lanes)
        {
            float startDistance = (lane.Start - position).MagnitudeSquared();
            float endDistance = (lane.End - position).MagnitudeSquared();

            float distance;
            Vector exit;
            if (startDistance < endDistance)
            {
                distance = global::System.MathF.Sqrt(startDistance);
                exit = lane.End;
            }
            else
            {
                distance = global::System.MathF.Sqrt(endDistance);
                exit = lane.Start;
            }

            if (distance > 0.0f)
            {
                float timeLeft = range - distance / TravelSpeed - LaneTime;
                if (timeLeft > 0.0f)
                {
                    FindReachableZones(player, system, exit, timeLeft, zones);
                }
            }
        }
    }

    private void FindGateZones(ClientId player, SystemInfo system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= JumpTime)
        {
            return;
        }

        ConnectionType preference = FactionProperties.Require(_info.Required.OfferGroup).JumpPreference;

        foreach (SystemConnection connection in system.Connections)
        {
            float distance = (position - connection.Position).Magnitude();
            if (distance <= 0.0f || (preference != ConnectionType.Any && preference != connection.Type))
            {
                continue;
            }

            float timeLeft = range - distance / TravelSpeed - JumpTime;
            if (timeLeft <= 0.0f || GateLocks.IsGateLocked(player, connection.Destination))
            {
                continue;
            }

            SystemInfo destination = SystemInfo.Require(connection.System);
            MissionBoard.LoadPendingSystem(destination.GetId());

            foreach (SystemConnection gate in destination.Connections)
            {
                if (gate.Object == connection.Destination)
                {
                    ref Vector exit = ref gate.Position;
                    if (exit.X != NoPosition && exit.Y != NoPosition && exit.Z != NoPosition)
                    {
                        FindReachableZones(player, destination, exit, timeLeft, zones);
                    }
                    break;
                }
            }
        }
    }

    private void FindReachableZones(ClientId player, SystemInfo system, in Vector position, float range, VectorSet<uint> zones)
    {
        range -= ZoneTime;
        FindZones(system, position, range, zones);
        FindLaneZones(player, system, position, range, zones);
        FindGateZones(player, system, position, range, zones);
    }

    private uint FindObjectiveZone(ClientId player, SystemInfo system, in Vector position, float range)
    {
        MissionBoard.LoadPendingSystem(system.GetId());

        VectorSet<uint> zones = new();
        FindReachableZones(player, system, position, range, zones);

        zones.RemoveAll(id =>
        {
            SystemZone zone = SystemInfo.Require(Zones.GetSystem(id)).RequireZone(id);
            FactionLegality legality = FactionProperties.Require(_info.Required.OfferGroup).Legality;

            return !(!ContentModule.Current._objectiveZones.Contains(id) &&
                ((legality == FactionLegality.Lawful && zone.LawfulMissions) || (legality == FactionLegality.Unlawful && zone.UnlawfulMissions)));
        });

        if (zones.Count == 0)
        {
            return 0;
        }

        uint objectiveZone = zones[GameRandom.ElementIndex(zones)];
        if (IsBlocked(system.GetId(), Zones.GetSystem(objectiveZone), player))
        {
            return 0;
        }
        return objectiveZone;
    }

    private ReputationGroupId FindEnemyGroup(SystemInfo system, in Vector position, ReputationGroupId group)
    {
        MissionBoard.LoadPendingSystem(system.GetId());

        VectorSet<ReputationGroupId> groups = new();
        global::System.Span<uint> found = stackalloc uint[(int)MaxZones];
        uint count = 0;
        StarSystems.InZones(system.GetId(), position, EnemyRadius, found, MaxZones, ref count);
        for (uint zoneIndex = 0; zoneIndex < count; zoneIndex++)
        {
            AddEnemyGroups(RequirePopulation(found[(int)zoneIndex]), group, groups);
        }

        if (groups.Count == 0)
        {
            ZoneList zones = new();
            StarSystems.EnumerateZones(system.GetId(), zones);
            foreach (uint zone in zones.Zones)
            {
                AddEnemyGroups(RequirePopulation(zone), group, groups);
            }
        }

        return groups.Count == 0 ? ReputationGroupId.None : groups[GameRandom.ElementIndex(groups)];
    }

    public override MissionCreationResult Create(in MissionParameters parameters, ref Controllers.CreateParameters? createParameters)
    {
        MissionCreationResult result = MissionCreationResult.NoZone;

        NewInfo();
        _info.Required.RandomSeed = GameRandom.Next(int.MaxValue);
        GameRandom.Seed(_info.Required.RandomSeed);

        _info.Required.Player = parameters.Client;
        _info.Required.OfferBase = parameters.Base;
        _info.Required.OfferGroup = parameters.Faction;
        _info.Required.Difficulty = parameters.Difficulty;
        _info.Required.Reward = VignetteTables.GetMissionReward(_info.Required.Difficulty);
        _info.Required.ReputationReward = RewardReputation;
        _info.Required.ReputationHit = HitReputation;

        Vector position = default;
        BaseInfo.Require(_info.Required.OfferBase).FindDockObject(ref position);

        SystemInfo system = ContentPlayer.Require(_info.Required.Player).RequiredSystem;
        MissionBoard.LoadPendingSystem(system.GetId());

        float range = BaseRange;
        if (!GameApi.SinglePlayer())
        {
            int others = ContentPlayer.Require(_info.Required.Player).RequiredSystem.GetPlayers().Count - 1;
            range = others * RangePerPlayer + BaseRange;
            if (range > MaxRange)
            {
                range = MaxRange;
            }
        }

        uint zone = FindObjectiveZone(_info.Required.Player, system, position, range);
        if (zone != 0)
        {
            ContentModule.Current._objectiveZones.AddUnique(zone);

            _info.Required.System = Zones.GetSystem(zone);
            SystemInfo destination = SystemInfo.Require(_info.Required.System);
            _info.Required.ObjectiveZone = zone;
            _info.Required.ObjectivePosition = Zones.GetPosition(zone);

            _info.Required.EnemyGroup = FindEnemyGroup(destination, _info.Required.ObjectivePosition, _info.Required.OfferGroup);
            if (_info.Required.EnemyGroup == ReputationGroupId.None)
            {
                SystemId baseSystem = SystemId.None;
                GameApi.GetSystem(ref baseSystem, _info.Required.OfferBase);
                SystemInfo? home = SystemInfo.Get(baseSystem);
                if (home != null)
                {
                    _info.Required.EnemyGroup = FindEnemyGroup(home, new Vector(0.0f, 0.0f, 0.0f), _info.Required.OfferGroup);
                }
            }

            result = _info.Required.EnemyGroup != ReputationGroupId.None ? Finish() : MissionCreationResult.NoEnemyFaction;
        }

        createParameters = _info.Object;
        return result;
    }

    internal const float TravelSpeed = 300.0f;

    internal const float ZoneTime = 10.0f;

    internal const float LaneTime = 10.0f;

    internal const float JumpTime = 45.0f;

    internal const float BaseRange = 90.0f;

    internal const float RangePerPlayer = 30.0f;

    internal const float MaxRange = 300.0f;

    internal const float EnemyRadius = 7500.0f;

    internal const float EnemyReputation = -0.2f;

    internal const float RewardReputation = 0.15f;

    internal const float HitReputation = -0.15f;

    internal const float NoPosition = 1e10f;

    internal const StringId IdsOfferSystem = (StringId)1844;

    internal const StringId IdsOfferFaction = (StringId)1834;

    internal const StringId IdsUnreachable = (StringId)1856;

    internal const uint MaxZones = 256;

    private static WeightedVector<ReputationGroupId> RequirePopulation(uint zone)
    {
        WeightedVector<ReputationGroupId>? population = null;
        Zones.GetPopulation(zone, ref population);
        return population ?? throw new InvalidOperationException($"The zone {zone} is not known.");
    }

    internal static void AddEnemyGroups(WeightedVector<ReputationGroupId> population, ReputationGroupId group, VectorSet<ReputationGroupId> groups)
    {
        foreach ((ReputationGroupId faction, float _) in population)
        {
            if (faction == ReputationGroupId.Nomads)
            {
                continue;
            }

            float reputation = 0;
            Reputations.GetReputation(group, faction, ref reputation);
            if (reputation <= EnemyReputation)
            {
                groups.AddUnique(faction);
            }
        }
    }
}
