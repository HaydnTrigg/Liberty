using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;
using static System.FormattableString;

namespace Liberty.Game.Content.Players;

public class ContentPlayer : ReputationInstance, IReferenceCounted
{
    public ClientId GetClient()
    {
        return Client;
    }

    public bool HasShip()
    {
        return Ship != null;
    }

    public PlayerShip? GetShip()
    {
        return Ship;
    }

    public PlayerShip RequiredShip =>
        Ship ?? throw new InvalidOperationException("The player has no ship.");

    public bool Knows(StringId id)
    {
        return GetKnown(id) != 0;
    }

    public VisitedNpc? FindMeeting(BaseId @base, uint npc)
    {
        return VisitedNpcs.Find(meeting => meeting.Base == @base && meeting.Npc == npc);
    }

    public ClientId Client;

    public PlayerShip? Ship;

    public RoomId RoomId;

    public SystemInfo? System;

    public BaseInfo? Base;

    public bool CanDock;

    public List<ObjectId> DockExceptions = new();

    public bool CanUseTradeLanes;

    public List<TradeLaneException> TradeLaneExceptions = new();

    public ContentPlayerStats Stats = new();

    public bool ClampAttitudes;

    public bool NoTradeLaneAttacks;

    public float ClampAttitudesTimer;

    public uint Mission;

    public StoryState StoryState;

    public int NextOffer;

    public BehaviorType Maneuver;

    public ObjectId ManeuverTarget;

    public List<VisitedNpc> VisitedNpcs = new();

    public List<PlayerKnowledge> Known = new();

    public ContentPlayer(ClientId client)
    {
        this.Client = client;
        Ship = null;
        RoomId = RoomId.None;
        System = null;
        Base = null;
        CanDock = true;
        CanUseTradeLanes = true;
        ClampAttitudesTimer = ContentTime.NotSet;
        Mission = 0;
        StoryState = StoryState.Base0Rank;
        NextOffer = 1;
        Maneuver = BehaviorType.Null;
        ManeuverTarget = ObjectId.None;

        Player.GetReputation(client, ref Reputation);
    }

    public virtual void Release()
    {
        --ReferenceCount;
    }

    public void ClearRestrictions()
    {
        ClampAttitudes = false;
        NoTradeLaneAttacks = false;
    }

    public void SetClampAttitudesTimer(float time)
    {
        ClampAttitudesTimer = time;
    }

    public void SetShip(PlayerShip? ship)
    {
        this.Ship?.Delete();
        this.Ship = ship;
    }

    public ObjectId GetShipId()
    {
        return Ship != null ? Ship.Id : ObjectId.None;
    }

    public SystemId GetSystemId()
    {
        return System != null ? System.GetId() : SystemId.None;
    }

    public SystemInfo? GetSystem()
    {
        return System;
    }

    public SystemInfo RequiredSystem =>
        System ?? throw new InvalidOperationException("The player is in no system.");

    public void SetSystem(SystemId system)
    {
        this.System = SystemInfo.Get(system);
        if (Ship != null)
        {
            Ship.SetSystem(this.System);
        }
        if (system.IsValid)
        {
            Stats.VisitSystem(system);
        }
    }

    public BaseInfo? GetBase()
    {
        return Base;
    }

    public BaseInfo RequiredBase =>
        Base ?? throw new InvalidOperationException("The player is docked at no base.");

    public BaseId GetBaseId()
    {
        return Base != null ? Base.Base : BaseId.None;
    }

    public void SetBase(BaseId @base)
    {
        this.Base = BaseInfo.Find(@base);
        if (@base.IsValid)
        {
            Stats.VisitBase(@base);
        }
    }

    public RoomId GetRoomId()
    {
        return RoomId;
    }

    public void SetRoomId(RoomId location)
    {
        this.RoomId = location;
    }

    public Vector GetPosition()
    {
        Vector position = new(0.0f, 0.0f, 0.0f);
        if (Ship != null)
        {
            position = Ship.GetPosition();
        }
        else
        {
            Gameflow.GetBasePosition(GetSystemId(), GetBaseId(), ref position);
        }
        return position;
    }

    public void SetMissionState(StoryState state, bool advance)
    {
        if (advance && IsRankState(state))
        {
            int rank = 0;
            Player.GetRank(Client, ref rank);
            Player.SetRank(Client, ++rank);
        }
        StoryState = state;
    }

    public void SetDock(bool canDock, List<ObjectId>? exceptions)
    {
        this.CanDock = canDock;
        DockExceptions.Clear();
        foreach (ObjectId exception in exceptions ?? [])
        {
            DockExceptions.Add(exception);
        }
    }

    public bool MayDock(ObjectId target)
    {
        bool excepted = DockExceptions.Contains(target);
        return CanDock != excepted;
    }

    public void SetTradeLanes(bool canUseTradeLanes, List<TradeLaneException>? exceptions)
    {
        this.CanUseTradeLanes = canUseTradeLanes;
        TradeLaneExceptions.Clear();
        if (exceptions != null && exceptions.Count != 0)
        {
            TradeLaneExceptions.AddRange(exceptions);
        }
    }

    public TradeLaneAccess CheckTradeLane(ObjectId ring, ObjectId next)
    {
        TradeLaneAccess result = CanUseTradeLanes ? TradeLaneAccess.Allowed : TradeLaneAccess.Denied;
        if (System == null || TradeLaneExceptions.Count == 0)
        {
            return result;
        }

        List<TradeLaneRing> lane = new();
        System.GetTradeLane(ring, lane);
        foreach (TradeLaneRing laneRing in lane)
        {
            foreach (TradeLaneException exception in TradeLaneExceptions)
            {
                if (laneRing.Ring == exception.FirstRing && ring == exception.FirstRing)
                {
                    if (IsBetweenRings(lane, exception.FirstRing, exception.LastRing, next))
                    {
                        result = CanUseTradeLanes ? TradeLaneAccess.Denied : TradeLaneAccess.Allowed;
                    }
                    else
                    {
                        result = TradeLaneAccess.OutsideException;
                    }
                }
            }
        }
        return result;
    }

    public void AdjustCash(int amount)
    {
        Player.AdjustCash(Client, amount);
    }

    public void RewardGroup(int amount)
    {
        Player.RewardGroup(Client, amount);
    }

    public float GetWorth()
    {
        int cash = 0;
        Player.InspectCash(Client, ref cash);
        float assets = 0.0f;
        Player.GetAssetValue(Client, ref assets);
        return cash + assets;
    }

    public uint GetGroupSize()
    {
        uint size = 1;
        Player.GetGroupSize(Client, ref size);
        return size;
    }

    public string GetName()
    {
        string name = "";
        Player.GetName(Client, ref name);
        return name;
    }

    public bool IsGroupMember(ClientId client)
    {
        if (this.Client == client)
        {
            return true;
        }

        bool member = false;
        Player.IsGroupMember(this.Client, client, ref member);
        return member;
    }

    public List<ClientId> GetGroupMemberClients()
    {
        return GetGroupMembers(Client);
    }

    public uint GetMission()
    {
        return Mission;
    }

    public uint GetGroupMission()
    {
        if (Mission != 0)
        {
            return Mission;
        }

        foreach (ClientId member in GetGroupMembers(Client))
        {
            ContentPlayer? player = Find(member);
            if (player != null && player.Mission != 0)
            {
                return player.Mission;
            }
        }
        return 0;
    }

    public void StartMission(uint mission, BaseId @base, in IdString npc, bool announceSave, StringId saveStrid)
    {
        if (@base != BaseId.None && !npc.IsEmpty())
        {
            VisitedNpc? meeting = FindMeeting(@base, npc.GetId());
            if (meeting != null)
            {
                meeting.MissionState = VisitedMissionState.Running;
            }
        }

        foreach (ClientId member in GetGroupMembers(Client))
        {
            ContentPlayer? player = Find(member);
            if (player != null)
            {
                player.SetMission(mission, Client, announceSave, saveStrid);
            }
        }
    }

    public void EndMission(VisitedMissionState result, bool group)
    {
        foreach (VisitedNpc npc in VisitedNpcs)
        {
            if (npc.MissionState == VisitedMissionState.Running)
            {
                npc.MissionState = result;
            }
        }

        if (!group)
        {
            SetMission(0, ClientId.None, false, StringId.None);
            return;
        }

        foreach (ClientId member in GetGroupMembers(Client))
        {
            ContentPlayer? player = Find(member);
            if (player != null)
            {
                player.SetMission(0, ClientId.None, false, StringId.None);
            }
        }
    }

    public void SetMission(uint id, ClientId owner, bool announceSave, StringId saveStrid)
    {
        Mission = id;

        MissionStartedMessage arguments = new();
        arguments.Mission = Mission;
        arguments.Client = Client;
        Controllers.SendMessage(ObjectIds.All, arguments);
        Player.SetMissionId(Client, Mission, owner != ClientId.None ? owner : Client, announceSave, saveStrid);
    }

    public BehaviorType GetManeuver()
    {
        return Maneuver;
    }

    public void SetManeuver(BehaviorType value)
    {
        Maneuver = value;
    }

    public ObjectId GetManeuverTarget()
    {
        return ManeuverTarget;
    }

    public void SetManeuverTarget(ObjectId value)
    {
        ManeuverTarget = value;
    }

    public int NextOfferId()
    {
        return NextOffer++;
    }

    public int GetMeetingCount(BaseId @base, uint npc)
    {
        VisitedNpc? meeting = FindMeeting(@base, npc);
        return meeting != null ? meeting.MeetingCount : 0;
    }

    public bool GetVnpcState(BaseId @base, in IdString npc, ref VisitedMissionState state)
    {
        foreach (VisitedNpc visited in VisitedNpcs)
        {
            if (visited.Base == @base && visited.Npc == npc.GetId())
            {
                state = visited.MissionState;
                return true;
            }
        }
        return false;
    }

    public void Meet(BaseId @base, IdString npc)
    {
        if (npc.GetId() == 0)
        {
            return;
        }

        VisitedNpc? meeting = FindMeeting(@base, npc.GetId());
        if (meeting == null || meeting.MeetingCount == 0)
        {
            VisitedNpcs.Add(new VisitedNpc(@base, npc.GetId(), 1, VisitedMissionState.None));
            return;
        }

        if (meeting.MissionState != VisitedMissionState.Running)
        {
            meeting.MissionState = VisitedMissionState.None;
        }
        meeting.MeetingCount++;
    }

    public uint GetKnown(StringId id)
    {
        foreach (PlayerKnowledge knowledge in Known)
        {
            if (knowledge.Id == id)
            {
                return knowledge.Count;
            }
        }
        return 0;
    }

    public void Learn(StringId knowledge)
    {
        foreach (ref PlayerKnowledge known in CollectionsMarshal.AsSpan(Known))
        {
            if (known.Id == knowledge)
            {
                known.Count++;
                return;
            }
        }
        Known.Add(new PlayerKnowledge(knowledge, 1));
    }

    public void Save(TextWriter file)
    {
        VectorSet<ObjectId> gates = new();
        GateLocks.GetLockedGates(Client, gates);

        file.WriteLine("[mPlayer]");
        foreach (ObjectId gate in gates)
        {
            file.WriteLine(Invariant($"locked_gate = {gate}"));
        }

        foreach (VisitedNpc npc in VisitedNpcs)
        {
            string baseName = "";
            GameApi.GetBaseNickname(ref baseName, 64u, npc.Base);

            IdString nickname = new();
            nickname.Id = npc.Npc;
            file.WriteLine(Invariant($"vnpc = {npc.Base}, {nickname.GetId()}, {(uint)npc.MeetingCount}, {(uint)npc.MissionState} ; {baseName}, {nickname.GetString()}"));
        }

        foreach (PlayerKnowledge rumor in Known)
        {
            file.WriteLine(Invariant($"rumor = {(uint)rumor.Id}, {rumor.Count}"));
        }

        file.WriteLine(Invariant($"can_dock = {(CanDock ? 1 : 0)}"));
        foreach (ObjectId dock in DockExceptions)
        {
            file.WriteLine(Invariant($"dock_exception = {dock}"));
        }

        file.WriteLine(Invariant($"can_tl = {(CanUseTradeLanes ? 1 : 0)}"));
        foreach (TradeLaneException lane in TradeLaneExceptions)
        {
            file.WriteLine(Invariant($"tlr_exception = {lane.FirstRing}, {lane.LastRing}"));
        }

        Stats.Save(file);
    }

    public void Load(IniFileReader ini)
    {
        VisitedNpcs.Clear();
        Known.Clear();

        IniFileReader.State state = new();
        ini.GetState(state);
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("mPlayer"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("locked_gate"))
                    {
                        GateLocks.LockGate(Client, new ObjectId((uint)ini.GetValueInt(0)));
                    }
                    else if (ini.IsValue("vnpc"))
                    {
                        int npcState = ini.GetValueInt(3);
                        int npcCount = ini.GetValueInt(2);
                        uint npc = (uint)ini.GetValueInt(1);
                        BaseId npcBase = new BaseId((uint)ini.GetValueInt(0));
                        VisitedNpcs.Add(new VisitedNpc(npcBase, npc, npcCount, (VisitedMissionState)npcState));
                    }
                    else if (ini.IsValue("can_dock"))
                    {
                        CanDock = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("dock_exception"))
                    {
                        DockExceptions.Add(new ObjectId((uint)ini.GetValueInt(0)));
                    }
                    else if (ini.IsValue("can_tl"))
                    {
                        CanUseTradeLanes = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("tlr_exception"))
                    {
                        ObjectId last = new ObjectId((uint)ini.GetValueInt(1));
                        ObjectId first = new ObjectId((uint)ini.GetValueInt(0));
                        TradeLaneExceptions.Add(new TradeLaneException(first, last));
                    }
                    else if (ini.IsValue("rumor"))
                    {
                        uint value = (uint)ini.GetValueInt(1);
                        StringId id = (StringId)ini.GetValueInt(0);
                        Known.Add(new PlayerKnowledge(id, value));
                    }
                    else
                    {
                        Stats.ReadValue(ini);
                    }
                }
            }
            else if (ini.IsHeader("RandomMission") && ini.ReadValue())
            {
                LoadMission(ini);
            }
        }

        UpdateRank();
        ini.SetState(state);
    }

    public void LoadMission(IniFileReader ini)
    {
        do
        {
            if (!ini.IsValue("type"))
            {
                continue;
            }

            string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.MissionName);

            MissionCreateInfo info = new();
            MissionBoard.CreateMissionCreator(info);
            Controllers.CreateParameters? parameters = null;
            MissionCreator creator = info.RequiredCreator;
            if (creator.Load(ini, ref parameters, Client))
            {
                Mission = Controllers.Create("content.dll", name, parameters, Controllers.Priority.PriorityAboveNormal);

                MissionStartedMessage arguments = new();
                arguments.Mission = Mission;
                arguments.Client = Client;
                Controllers.SendMessage(ObjectIds.All, arguments);
                Player.SetMissionId(Client, Mission, Client, false, StringId.None);
            }
            ((IReferenceCounted)creator).Release();
        }
        while (ini.ReadValue());
    }

    internal static bool IsRankState(StoryState state)
    {
        switch (state)
        {
            case StoryState.Mission01bLoaded:
            case StoryState.Freetime0102:
            case StoryState.Mission02Loaded:
            case StoryState.Freetime0203:
            case StoryState.Mission03Loaded:
            case StoryState.Freetime0304:
            case StoryState.Mission04Loaded:
            case StoryState.Freetime0405:
            case StoryState.Mission05Loaded:
            case StoryState.Freetime0506:
            case StoryState.Mission06Loaded:
            case StoryState.Mission07Loaded:
            case StoryState.Freetime0708:
            case StoryState.Mission08Loaded:
            case StoryState.Freetime0809:
            case StoryState.Mission09Loaded:
            case StoryState.Mission10Loaded:
            case StoryState.End:
                return true;
            default:
                return false;
        }
    }

    internal static List<ClientId> GetGroupMembers(ClientId client)
    {
        List<ClientId> members = new();
        Player.GetGroupMembers(client, members);
        return members;
    }

    internal static bool IsBetweenRings(List<TradeLaneRing> lane, ObjectId first, ObjectId last, ObjectId ring)
    {
        if (ring == first || ring == last)
        {
            return true;
        }

        bool inside = false;
        foreach (TradeLaneRing laneRing in lane)
        {
            if (laneRing.Ring == first || laneRing.Ring == last)
            {
                inside = !inside;
            }
            if (laneRing.Ring == ring && inside)
            {
                return true;
            }
        }
        return false;
    }

    public static ContentPlayer? Find(ClientId client)
    {
        return ContentModule.Current._players.GetValueOrDefault(client);
    }

    public static ContentPlayer Require(ClientId client) =>
        Find(client) ?? throw new InvalidOperationException($"There is no player of client {client}.");

    public static ContentPlayer? FindByMission(uint mission)
    {
        foreach (KeyValuePair<ClientId, ContentPlayer> player in ContentModule.Current._players)
        {
            if (player.Value.GetMission() == mission)
            {
                return player.Value;
            }
        }
        return null;
    }

    public static ContentPlayer? FindByShip(ObjectId ship)
    {
        foreach (KeyValuePair<ClientId, ContentPlayer> player in ContentModule.Current._players)
        {
            if (player.Value.Ship != null && player.Value.Ship.GetId() == ship)
            {
                return player.Value;
            }
        }
        return null;
    }

    public static ContentPlayer RequireByShip(ObjectId ship) =>
        FindByShip(ship) ?? throw new InvalidOperationException($"No player flies the ship {ship.Value}.");

    public static ContentPlayer? GetFirst()
    {
        return ContentModule.Current._players.Count == 0 ? null : ContentModule.Current._players.First().Value;
    }

    public static bool AnyInSystem(SystemId system)
    {
        return SystemInfo.Require(system).GetPlayers().Count != 0;
    }

    public void AddShipKill(ArchetypeId type)
    {
        Stats.ShipTypesKilled[type] = Stats.ShipTypesKilled.GetValueOrDefault(type) + 1;
    }

    public void AddTime(float time)
    {
        Stats.TotalTimePlayed += time;
        if (ClampAttitudesTimer != ContentTime.NotSet)
        {
            ClampAttitudesTimer -= time;
            if (ClampAttitudesTimer <= 0.0f)
            {
                ClampAttitudesTimer = ContentTime.NotSet;
                ClampAttitudes = false;
            }
        }
    }

    public void AddRmCompleted(MissionKind type)
    {
        Stats.RandomMissionsCompleted[type] = Stats.RandomMissionsCompleted.GetValueOrDefault(type) + 1;
    }

    public int GetRmCompleted(MissionKind type)
    {
        return Stats.RandomMissionsCompleted.GetValueOrDefault(type);
    }

    public int GetBasesVisited()
    {
        return Stats.BasesVisited.Count;
    }

    public int GetHolesVisited()
    {
        return Stats.HolesVisited.Count;
    }

    public int GetSystemsVisited()
    {
        return Stats.SystemsVisited.Count;
    }

    public int GetTimePlayed()
    {
        return (int)Stats.TotalTimePlayed;
    }

    public int GetShipKillTypes()
    {
        return Stats.ShipTypesKilled.Count;
    }

    public void GetShipKills(global::System.Span<ShipTypeKills> kills)
    {
        int index = 0;
        foreach ((ArchetypeId type, int count) in Stats.ShipTypesKilled)
        {
            kills[index].ShipArchetype = type;
            kills[index].Count = count;
            index++;
        }
    }

    public void UpdateRank()
    {
        uint worth = (uint)(long)GetWorth();

        float nextWorth = 0.0f;
        uint rank = 0;
        foreach (ToughnessPoint point in ContentModule.Current._toughnessScale)
        {
            if (point.Worth > worth)
            {
                nextWorth = (float)point.Worth;
                break;
            }
            rank = (uint)point.Rank;
        }
        Reputations.SetRank(GetReputation(), (float)rank);

        if (StoryState == StoryState.End)
        {
            int playerRank = 0;
            Player.GetRank(Client, ref playerRank);
            Player.SetMoneyNeededToNextRank(Client, ContentPlayerStats.GetMoneyNeeded(worth, ref nextWorth, rank, playerRank));
            if (rank > (uint)playerRank)
            {
                Player.SetRank(Client, (int)rank);
            }
        }
    }
}
