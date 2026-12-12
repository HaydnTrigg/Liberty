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

    private int Finish()
    {
        VignetteParameters parameters = new();
        parameters.OfferGroup = _info.Object!.OfferGroup;
        parameters.EnemyGroup = _info.Object.EnemyGroup;
        parameters.Reward = _info.Object.Reward;
        parameters.ReputationReward = _info.Object.ReputationReward;
        parameters.ReputationHit = _info.Object.ReputationHit;
        parameters.OfferBase = _info.Object.OfferBase;
        parameters.Difficulty = _info.Object.Difficulty;
        parameters.Zone = _info.Object.ObjectiveZone;
        parameters.Position = _info.Object.ObjectivePosition;
        parameters.Player = _info.Object.Player;
        parameters.System = _info.Object.System;

        CountedReference<EncounterDescription> encounter = new();

        GameRandom.Seed(_info.Object.RandomSeed);
        if (ContentModule.Current._vignetteGenerator!.Create(parameters, encounter, _info.Object.TreePath))
        {
            _info.Object.Encounters.Add(new CountedReference<EncounterDescription>(encounter.Object));
            _info.Object.Text.CopyFrom(encounter.Object!.Title);
        }

        int result = _info.Object.Encounters.Count == 0 ? 2 : 0;
        encounter.Release();
        return result;
    }

    public override bool Load(IniFileReader ini, ref Controllers.CreateParameters? parameters, uint player)
    {
        bool loaded = false;
        IniFileReader.State position = new();

        ini.GetState(position);
        ini.Reset();

        NewInfo();
        _info.Object!.Player = player;

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("RandomMission"))
            {
                while (ini.ReadValue())
                {
                    _info.Object.ReadValue(ini);
                }
                loaded = Finish() == 0;
            }
        }

        ini.SetState(position);
        parameters = _info.Object;
        return loaded;
    }

    public override void Describe(Controllers.CreateParameters? parameters, MissionVendorOfferDescription description)
    {
        DestroyMissionInfo? offer = (DestroyMissionInfo?)parameters;

        description.Base = offer!.OfferBase;
        description.MissionType = offer.Encounters[0].Object!.MissionType + 1;

        description.Destination.BeginMadLib(IdsOfferSystem);
        description.Destination.AppendSystem(_info.Object!.System);

        uint name = 0;
        description.Title.BeginMadLib(IdsOfferFaction);
        Reputations.GetGroupName(offer.OfferGroup, ref name);
        description.Title.AppendString(name);

        description.Text.CopyFrom(offer.Text);
        description.Reward = (uint)offer.Reward;
        description.Client = offer.Player;
    }

    private bool IsBlocked(uint origin, uint destination, uint player)
    {
        if (origin == destination)
        {
            return false;
        }
        if (origin == 0 || destination == 0 || player == 0)
        {
            return true;
        }

        VectorSet<uint> locked = new();
        GateLocks.GetLockedGates(player, locked);

        uint system = origin;
        while (system != destination)
        {
            uint gate = SystemPaths.GetNextJump(system, destination, _info.Object!.JumpPreference);
            if (gate == 0 || locked.Contains(gate))
            {
                return true;
            }
            SystemPaths.GetJumpDestination(system, gate, ref system);
        }

        return false;
    }

    public override bool Accept(FormattedText text, ref int reason)
    {
        uint system = 0;
        GameApi.GetSystem(ref system, _info.Object!.OfferBase);

        if (system != _info.Object.System && IsBlocked(system, _info.Object.System, _info.Object.Player))
        {
            text.BeginMadLib(IdsUnreachable);
            reason = ReasonUnreachable;
            return false;
        }

        return true;
    }

    private void FindZones(SystemInfo? system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= 0.0f)
        {
            return;
        }

        global::System.Span<uint> found = stackalloc uint[(int)MaxZones];
        uint count = 0;
        StarSystems.InZones(system!.GetId(), position, TravelSpeed * range, found, MaxZones, ref count);

        for (uint zoneIndex = 0; zoneIndex < count; zoneIndex++)
        {
            SystemZone? zone = system.FindZone(found[(int)zoneIndex]);
            if (zone != null && (zone.LawfulMissions || zone.UnlawfulMissions))
            {
                zones.AddUnique(found[(int)zoneIndex]);
            }
        }
    }

    private void FindLaneZones(uint player, SystemInfo? system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= LaneTime)
        {
            return;
        }

        VectorSet<TradeLane?> lanes = new();
        system!.FindLanes(position, TravelSpeed * range, lanes);

        foreach (TradeLane? lane in lanes)
        {
            float startDistance = (lane!.Start - position).MagnitudeSquared();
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

    private void FindGateZones(uint player, SystemInfo? system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= JumpTime)
        {
            return;
        }

        uint preference = (uint)FactionProperties.Find(_info.Object!.OfferGroup)!.JumpPreference;

        foreach (SystemConnection connection in system!.Connections)
        {
            float distance = (position - connection.Position).Magnitude();
            if (distance <= 0.0f || (preference != 0 && preference != connection.Type))
            {
                continue;
            }

            float timeLeft = range - distance / TravelSpeed - JumpTime;
            if (timeLeft <= 0.0f || GateLocks.IsGateLocked(player, connection.Destination))
            {
                continue;
            }

            SystemInfo? destination = SystemInfo.Get(connection.System);
            MissionBoard.LoadPendingSystem(destination!.GetId());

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

    private void FindReachableZones(uint player, SystemInfo? system, in Vector position, float range, VectorSet<uint> zones)
    {
        range -= ZoneTime;
        FindZones(system, position, range, zones);
        FindLaneZones(player, system, position, range, zones);
        FindGateZones(player, system, position, range, zones);
    }

    private uint FindObjectiveZone(uint player, SystemInfo? system, in Vector position, float range)
    {
        MissionBoard.LoadPendingSystem(system!.GetId());

        VectorSet<uint> zones = new();
        FindReachableZones(player, system, position, range, zones);

        zones.RemoveAll(id =>
        {
            SystemZone? zone = SystemInfo.Get(Zones.GetSystem(id))!.FindZone(id);
            int legality = FactionProperties.Find(_info.Object!.OfferGroup)!.Legality;

            return !(!ContentModule.Current._objectiveZones.Contains(id) &&
                ((legality == LegalityLawful && zone!.LawfulMissions) || (legality == LegalityUnlawful && zone!.UnlawfulMissions)));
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

    private uint FindEnemyGroup(SystemInfo? system, in Vector position, uint group)
    {
        MissionBoard.LoadPendingSystem(system!.GetId());

        VectorSet<uint> groups = new();
        WeightedVector<uint>? population = null;

        global::System.Span<uint> found = stackalloc uint[(int)MaxZones];
        uint count = 0;
        StarSystems.InZones(system.GetId(), position, EnemyRadius, found, MaxZones, ref count);
        for (uint zoneIndex = 0; zoneIndex < count; zoneIndex++)
        {
            Zones.GetPopulation(found[(int)zoneIndex], ref population);
            AddEnemyGroups(population, group, groups);
        }

        if (groups.Count == 0)
        {
            ZoneList zones = new();
            StarSystems.EnumerateZones(system.GetId(), zones);
            foreach (uint zone in zones.Zones)
            {
                Zones.GetPopulation(zone, ref population);
                AddEnemyGroups(population, group, groups);
            }
        }

        return groups.Count == 0 ? NoFaction : groups[GameRandom.ElementIndex(groups)];
    }

    public override int Create(in MissionParameters parameters, ref Controllers.CreateParameters? createParameters)
    {
        int result = 3;

        NewInfo();
        _info.Object!.RandomSeed = GameRandom.Next(int.MaxValue);
        GameRandom.Seed(_info.Object.RandomSeed);

        _info.Object.Player = parameters.Client;
        _info.Object.OfferBase = parameters.Base;
        _info.Object.OfferGroup = parameters.Faction;
        _info.Object.Difficulty = parameters.Difficulty;
        _info.Object.Reward = VignetteTables.GetMissionReward(_info.Object.Difficulty);
        _info.Object.ReputationReward = RewardReputation;
        _info.Object.ReputationHit = HitReputation;

        Vector position = default;
        BaseInfo.Find(_info.Object.OfferBase)!.FindDockObject(ref position);

        SystemInfo? system = ContentPlayer.Find(_info.Object.Player)!.GetSystem();
        MissionBoard.LoadPendingSystem(system!.GetId());

        float range = BaseRange;
        if (!GameApi.SinglePlayer())
        {
            int others = ContentPlayer.Find(_info.Object.Player)!.GetSystem()!.GetPlayers().Count - 1;
            range = others * RangePerPlayer + BaseRange;
            if (range > MaxRange)
            {
                range = MaxRange;
            }
        }

        uint zone = FindObjectiveZone(_info.Object.Player, system, position, range);
        if (zone != 0)
        {
            ContentModule.Current._objectiveZones.AddUnique(zone);

            _info.Object.System = Zones.GetSystem(zone);
            SystemInfo? destination = SystemInfo.Get(_info.Object.System);
            _info.Object.ObjectiveZone = zone;
            _info.Object.ObjectivePosition = Zones.GetPosition(zone);

            _info.Object.EnemyGroup = FindEnemyGroup(destination, _info.Object.ObjectivePosition, _info.Object.OfferGroup);
            if (_info.Object.EnemyGroup == NoFaction)
            {
                uint baseSystem = 0;
                GameApi.GetSystem(ref baseSystem, _info.Object.OfferBase);
                SystemInfo? home = SystemInfo.Get(baseSystem);
                if (home != null)
                {
                    _info.Object.EnemyGroup = FindEnemyGroup(home, new Vector(0.0f, 0.0f, 0.0f), _info.Object.OfferGroup);
                }
            }

            result = _info.Object.EnemyGroup != NoFaction ? Finish() : 1;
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

    internal const uint NomadsGroup = 25320;

    internal const float RewardReputation = 0.15f;

    internal const float HitReputation = -0.15f;

    internal const uint NoFaction = 4294967295;

    internal const float NoPosition = 1e10f;

    internal const uint IdsOfferSystem = 1844;

    internal const uint IdsOfferFaction = 1834;

    internal const uint IdsUnreachable = 1856;

    internal const int ReasonUnreachable = 2;

    internal const uint MaxZones = 256;

    internal const int LegalityLawful = 1;

    internal const int LegalityUnlawful = 2;

    internal static void AddEnemyGroups(WeightedVector<uint>? population, uint group, VectorSet<uint> groups)
    {
        foreach ((uint faction, float _) in population!)
        {
            if (faction == NomadsGroup)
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
