using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
    public uint GetClient()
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

    public bool Knows(uint id)
    {
        return GetKnown(id) != 0;
    }

    public VisitedNpc? FindMeeting(uint @base, uint npc)
    {
        return VisitedNpcs.Find(meeting => meeting.First == @base && meeting.Second == npc);
    }

    public uint Client;

    public PlayerShip? Ship;

    public uint RoomId;

    public SystemInfo? System;

    public BaseInfo? Base;

    public bool CanDock;

    public List<uint> DockExceptions = new();

    public bool CanUseTradeLanes;

    public List<TradeLaneException> TradeLaneExceptions = new();

    public ContentPlayerStats Stats = new();

    public PlayerFlags Flags;

    public float FlagsTimer;

    public uint Mission;

    public int StoryState;

    public int NextOffer;

    public int Maneuver;

    public int ManeuverTarget;

    public List<VisitedNpc> VisitedNpcs = new();

    public List<PlayerKnowledge> Known = new();

    public ContentPlayer(uint client)
    {
        this.Client = client;
        Ship = null;
        RoomId = 0;
        System = null;
        Base = null;
        CanDock = true;
        CanUseTradeLanes = true;
        Flags = PlayerFlags.None;
        FlagsTimer = ContentTime.NotSet;
        Mission = 0;
        StoryState = 0;
        NextOffer = 1;
        Maneuver = 0;
        ManeuverTarget = 0;

        Player.GetReputation(client, ref Reputation);
    }

    public virtual void Release()
    {
        --ReferenceCount;
    }

    public PlayerFlags GetFlags()
    {
        return Flags;
    }

    public void SetFlags(PlayerFlags flags)
    {
        this.Flags = flags;
    }

    public void SetFlagsTimer(float time)
    {
        FlagsTimer = time;
    }

    public void SetShip(PlayerShip? ship)
    {
        this.Ship?.Delete();
        this.Ship = ship;
    }

    public uint GetShipId()
    {
        return Ship != null ? Ship.Id : 0;
    }

    public uint GetSystemId()
    {
        return System != null ? System.GetId() : 0;
    }

    public SystemInfo? GetSystem()
    {
        return System;
    }

    public void SetSystem(uint system)
    {
        this.System = SystemInfo.Get(system);
        if (Ship != null)
        {
            Ship.SetSystem(this.System);
        }
        if (!NicknameId.IsNull(system))
        {
            Stats.VisitSystem(system);
        }
    }

    public BaseInfo? GetBase()
    {
        return Base;
    }

    public uint GetBaseId()
    {
        return Base != null ? Base.Base : 0;
    }

    public void SetBase(uint @base)
    {
        this.Base = BaseInfo.Find(@base);
        if (!NicknameId.IsNull(@base))
        {
            Stats.VisitBase(@base);
        }
    }

    public uint GetRoomId()
    {
        return RoomId;
    }

    public void SetRoomId(uint location)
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

    public void SetMissionState(int state, bool advance)
    {
        if (advance && IsRankState(state))
        {
            int rank = 0;
            Player.GetRank(Client, ref rank);
            Player.SetRank(Client, ++rank);
        }
        StoryState = state;
    }

    public void SetDock(bool canDock, List<uint>? exceptions)
    {
        this.CanDock = canDock;
        DockExceptions.Clear();
        foreach (uint exception in exceptions ?? [])
        {
            DockExceptions.Add(exception);
        }
    }

    public bool MayDock(uint target)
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

    public int CheckTradeLane(uint ring, uint next)
    {
        int result = CanUseTradeLanes ? 0 : 1;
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
                        result = CanUseTradeLanes ? 1 : 0;
                    }
                    else
                    {
                        result = 2;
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

    public bool IsGroupMember(uint client)
    {
        if (this.Client == client)
        {
            return true;
        }

        bool member = false;
        Player.IsGroupMember(this.Client, client, ref member);
        return member;
    }

    public List<uint> GetGroupMemberClients()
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

        foreach (uint member in GetGroupMembers(Client))
        {
            ContentPlayer? player = Find(member);
            if (player != null && player.Mission != 0)
            {
                return player.Mission;
            }
        }
        return 0;
    }

    public void StartMission(uint mission, uint @base, in IdString npc, bool announceSave, uint saveStrid)
    {
        if (@base != 0 && !npc.IsEmpty())
        {
            VisitedNpc? meeting = FindMeeting(@base, npc.GetId());
            if (meeting != null)
            {
                meeting.MissionState = VisitedNpc.MissionRunning;
            }
        }

        foreach (uint member in GetGroupMembers(Client))
        {
            ContentPlayer? player = Find(member);
            if (player != null)
            {
                player.SetMission(mission, Client, announceSave, saveStrid);
            }
        }
    }

    public void EndMission(int result, bool group)
    {
        foreach (VisitedNpc npc in VisitedNpcs)
        {
            if (npc.MissionState == VisitedNpc.MissionRunning)
            {
                npc.MissionState = result;
            }
        }

        if (!group)
        {
            SetMission(0, 0, false, 0);
            return;
        }

        foreach (uint member in GetGroupMembers(Client))
        {
            ContentPlayer? player = Find(member);
            if (player != null)
            {
                player.SetMission(0, 0, false, 0);
            }
        }
    }

    public void SetMission(uint id, uint owner, bool announceSave, uint saveStrid)
    {
        Mission = id;

        ControllerArguments arguments = new();
        arguments.Id = Mission;
        arguments.Client = Client;
        ContentMessage.Send(ObjectIds.All, ContentMessage.MissionStarted, arguments);
        Player.SetMissionId(Client, Mission, owner != 0 ? owner : Client, announceSave, saveStrid);
    }

    public int GetManeuver()
    {
        return Maneuver;
    }

    public void SetManeuver(int value)
    {
        Maneuver = value;
    }

    public int GetManeuverTarget()
    {
        return ManeuverTarget;
    }

    public void SetManeuverTarget(int value)
    {
        ManeuverTarget = value;
    }

    public int NextOfferId()
    {
        return NextOffer++;
    }

    public int GetMeetingCount(uint @base, uint npc)
    {
        VisitedNpc? meeting = FindMeeting(@base, npc);
        return meeting != null ? meeting.MeetingCount : 0;
    }

    public bool GetVnpcState(uint @base, in IdString npc, ref int state)
    {
        foreach (VisitedNpc visited in VisitedNpcs)
        {
            if (visited.First == @base && visited.Second == npc.GetId())
            {
                state = visited.MissionState;
                return true;
            }
        }
        return false;
    }

    public void Meet(uint @base, IdString npc)
    {
        if (npc.GetId() == 0)
        {
            return;
        }

        VisitedNpc? meeting = FindMeeting(@base, npc.GetId());
        if (meeting == null || meeting.MeetingCount == 0)
        {
            VisitedNpcs.Add(new VisitedNpc(@base, npc.GetId(), 1, 0));
            return;
        }

        if (meeting.MissionState != VisitedNpc.MissionRunning)
        {
            meeting.MissionState = 0;
        }
        meeting.MeetingCount++;
    }

    public uint GetKnown(uint id)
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

    public void Learn(uint knowledge)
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

    public void Save(TextWriter? file)
    {
        VectorSet<uint> gates = new();
        GateLocks.GetLockedGates(Client, gates);

        file!.WriteLine("[mPlayer]");
        foreach (uint gate in gates)
        {
            file!.WriteLine(Invariant($"locked_gate = {gate}"));
        }

        foreach (VisitedNpc npc in VisitedNpcs)
        {
            string baseName = "";
            GameApi.GetBaseNickname(ref baseName, 64u, npc.First);

            IdString nickname = new();
            nickname.Id = npc.Second;
            file!.WriteLine(Invariant($"vnpc = {npc.First}, {nickname.GetId()}, {(uint)npc.MeetingCount}, {(uint)npc.MissionState} ; {baseName}, {nickname.GetString()}"));
        }

        foreach (PlayerKnowledge rumor in Known)
        {
            file!.WriteLine(Invariant($"rumor = {rumor.Id}, {rumor.Count}"));
        }

        file!.WriteLine(Invariant($"can_dock = {(CanDock ? 1 : 0)}"));
        foreach (uint dock in DockExceptions)
        {
            file!.WriteLine(Invariant($"dock_exception = {dock}"));
        }

        file!.WriteLine(Invariant($"can_tl = {(CanUseTradeLanes ? 1 : 0)}"));
        foreach (TradeLaneException lane in TradeLaneExceptions)
        {
            file!.WriteLine(Invariant($"tlr_exception = {lane.FirstRing}, {lane.LastRing}"));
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
                        GateLocks.LockGate(Client, (uint)ini.GetValueInt(0));
                    }
                    else if (ini.IsValue("vnpc"))
                    {
                        int npcState = ini.GetValueInt(3);
                        int npcCount = ini.GetValueInt(2);
                        uint npc = (uint)ini.GetValueInt(1);
                        uint npcBase = (uint)ini.GetValueInt(0);
                        VisitedNpcs.Add(new VisitedNpc(npcBase, npc, npcCount, npcState));
                    }
                    else if (ini.IsValue("can_dock"))
                    {
                        CanDock = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("dock_exception"))
                    {
                        DockExceptions.Add((uint)ini.GetValueInt(0));
                    }
                    else if (ini.IsValue("can_tl"))
                    {
                        CanUseTradeLanes = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("tlr_exception"))
                    {
                        uint last = (uint)ini.GetValueInt(1);
                        uint first = (uint)ini.GetValueInt(0);
                        TradeLaneExceptions.Add(new TradeLaneException(first, last));
                    }
                    else if (ini.IsValue("rumor"))
                    {
                        uint value = (uint)ini.GetValueInt(1);
                        uint id = (uint)ini.GetValueInt(0);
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
            if (info.Creator!.Load(ini, ref parameters, Client))
            {
                Mission = Controllers.Create("content.dll", name, parameters, Controllers.Priority.PriorityAboveNormal);

                ControllerArguments arguments = new();
                arguments.Id = Mission;
                arguments.Client = Client;
                ContentMessage.Send(ObjectIds.All, ContentMessage.MissionStarted, arguments);
                Player.SetMissionId(Client, Mission, Client, false, 0);
            }
            ((IReferenceCounted)info.Creator).Release();
        }
        while (ini.ReadValue());
    }

    internal static bool IsRankState(int state)
    {
        switch (state)
        {
            case 3:
            case 5:
            case 7:
            case 9:
            case 10:
            case 12:
            case 13:
            case 15:
            case 16:
            case 18:
            case 19:
            case 22:
            case 24:
            case 25:
            case 27:
            case 28:
            case 31:
            case StoryStates.End:
                return true;
            default:
                return false;
        }
    }

    internal static List<uint> GetGroupMembers(uint client)
    {
        List<uint> members = new();
        Player.GetGroupMembers(client, members);
        return members;
    }

    internal static bool IsBetweenRings(List<TradeLaneRing> lane, uint first, uint last, uint ring)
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

    public static ContentPlayer? Find(uint client)
    {
        return ContentModule.Current._players.GetValueOrDefault(client);
    }

    public static ContentPlayer? FindByMission(uint mission)
    {
        foreach (KeyValuePair<uint, ContentPlayer?> player in ContentModule.Current._players)
        {
            if (player.Value!.GetMission() == mission)
            {
                return player.Value;
            }
        }
        return null;
    }

    public static ContentPlayer? FindByShip(uint ship)
    {
        foreach (KeyValuePair<uint, ContentPlayer?> player in ContentModule.Current._players)
        {
            if (player.Value!.Ship != null && player.Value.Ship.GetId() == ship)
            {
                return player.Value;
            }
        }
        return null;
    }

    public static ContentPlayer? GetFirst()
    {
        return ContentModule.Current._players.Count == 0 ? null : ContentModule.Current._players.First().Value;
    }

    public static bool AnyInSystem(uint system)
    {
        return SystemInfo.Get(system)!.GetPlayers().Count != 0;
    }

    public void AddShipKill(uint type)
    {
        Stats.ShipTypesKilled[type] = Stats.ShipTypesKilled.GetValueOrDefault(type) + 1;
    }

    public void AddTime(float time)
    {
        Stats.TotalTimePlayed += time;
        if (FlagsTimer != ContentTime.NotSet)
        {
            FlagsTimer -= time;
            if (FlagsTimer <= 0.0f)
            {
                FlagsTimer = ContentTime.NotSet;
                Flags &= ~PlayerFlags.ClampAttitudes;
            }
        }
    }

    public void AddRmCompleted(byte type)
    {
        Stats.RandomMissionsCompleted[type] = Stats.RandomMissionsCompleted.GetValueOrDefault(type) + 1;
    }

    public int GetRmCompleted(byte type)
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
        foreach ((uint type, int count) in Stats.ShipTypesKilled)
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

        if (StoryState == StoryStates.End)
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
