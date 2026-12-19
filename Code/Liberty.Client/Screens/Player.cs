using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Client.Bases;
using Liberty.Client.Flight;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public static class Player
{
    public static void RequestModifyItem(ushort id, in CacheString hardpoint, int count, float status, bool equipped)
    {
        ClientMain.Server.RequestModifyItem(id, hardpoint.Value, count, status, equipped, ClientId);
        ModifyItem(id, hardpoint, count, status, equipped);
    }

    public static EquipmentItem? FindEquipment(ushort id) => Equipment.FindEquipmentItem(id);

    public static EquipmentItem? FindCargo(ArchetypeId archetypeId)
    {
        for (EquipmentItem? item = Equipment.NextOfArchetype(archetypeId, null); item != null;
            item = Equipment.NextOfArchetype(archetypeId, item))
        {
            if (!item.Temporary)
            {
                return item;
            }
        }
        return null;
    }

    public static float GetCargoCapacity()
    {
        Archetype.Ship? ship = ShipArchetype != ArchetypeId.None ? Archetype.GetShip(ShipArchetype) : null;
        return ship != null ? ship.HoldSize : 0.0f;
    }

    public static float GetCargoSpaceOccupied() => Equipment.GetCargoSpaceOccupied();

    public static void RequestSetCash(int amount) => ClientMain.Server.RequestSetCash(amount, ClientId);

    public static void SetCash(int amount, bool silent)
    {
        if (!silent && amount > Cash)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.ReceiveMoney);
        }
        Cash = amount;
    }

    public static void RequestAddCash(int amount) => ClientMain.Server.RequestChangeCash(amount, ClientId);

    public static void RequestRemoveCash(int amount) => ClientMain.Server.RequestChangeCash(-amount, ClientId);

    public static bool IsDocked() => s_baseId.IsValid;

    public static void SetSystem(SystemId system)
    {
        System = system;
        VisitSystem(system);
    }

    public static ref BaseId GetBase() => ref s_baseId;

    public static void SetBase(BaseId @base)
    {
        s_baseId = @base;
        if ((@base.IsValid ? Universe.GetBase(@base) : null) is { } universeBase)
        {
            System = universeBase.GetSystem();
            VisitSystem(System);
        }
    }

    public static ref Vector GetPosition() => ref s_position;

    public static void SetPosition(in Vector value) => s_position = value;

    public static ref Matrix3 GetOrientation() => ref s_orientation;

    public static void SetOrientation(in Matrix3 value) => s_orientation = value;

    public static bool GetVisitedState(uint id, ref VisitState state) => s_visitedStates.TryGetValue(id, out state);

    public static void SetVisitedState(uint id, VisitState visit, bool sendToServer)
    {
        VisitState state = default;
        if (GetVisitedState(id, ref state) && state.HasFlag(visit))
        {
            return;
        }

        s_visitedStates[id] = s_visitedStates.GetValueOrDefault(id) | visit;
        if (sendToServer)
        {
            List<VisitEntry> visits = [new VisitEntry { Id = id, Visit = visit }];
            ClientMain.Server.SetVisitedState(ClientId, visits);
        }
    }

    public static PlayerWaypoint GetRouteWaypoint(int index) => s_waypoints[index];

    public static PlayerWaypoint? GetWaypoint(int index)
    {
        if (index < 0 || index >= WaypointCount)
        {
            return null;
        }

        PlayerWaypoint waypoint = s_waypoints[index];
        if (System != waypoint.SystemId)
        {
            return null;
        }

        return s_waypoints[index];
    }

    public static void ClearObjectives()
    {
        foreach (MissionObjectives objectives in MissionObjectivesById.Values.Reverse())
        {
            objectives.Delete();
        }
        MissionObjectivesById.Clear();
    }

    public static void ClearWaypoints()
    {
        if (WaypointCount > 0)
        {
            WaypointCount = 0;
            HudWaypoint.OnWaypointsCleared();
        }
    }

    public static void RemoveWaypoint(int index)
    {
        if (index < 0 || index >= WaypointCount)
        {
            return;
        }

        WaypointCount--;
        for (int waypointIndex = index; waypointIndex < WaypointCount; waypointIndex++)
        {
            s_waypoints[waypointIndex].CopyFrom(s_waypoints[waypointIndex + 1]);
        }
        HudContactList.ObjectivesChanged = true;
    }

    public static int GetLastWaypointNumber()
    {
        int number = 0;
        for (int waypointIndex = 0; waypointIndex < WaypointCount; waypointIndex++)
        {
            if (s_waypoints[waypointIndex].Number > number)
            {
                number = s_waypoints[waypointIndex].Number;
            }
        }
        return number;
    }

    public static void AddWaypoint(in Vector position, SystemId system, ObjectId @object)
    {
        if (WaypointCount >= MaxWaypoints)
        {
            return;
        }

        int number = GetLastWaypointNumber();
        if (number >= MaxWaypoints)
        {
            return;
        }

        PlayerWaypoint waypoint = s_waypoints[WaypointCount++];
        waypoint.Position = position;
        waypoint.ObjectId = @object;
        waypoint.Number = number + 1;
        waypoint.SystemId = system;
    }

    public static void RequestBestPath(in Vector from, in Vector destination, ObjectId @object, SystemId system)
    {
        BestPathObject = @object;
        BestPath request = new BestPath();
        request.Id = (uint)Reputation;
        request.Waypoints.Add(new BestPathWaypoint { Position = from, Object = ObjectId.None, System = System });
        request.Waypoints.Add(new BestPathWaypoint { Position = destination, Object = ObjectId.None, System = system });
        ClientMain.Server.RequestBestPath(ClientId, request);
    }

    public static MissionObjectives? GetObjectives()
    {
        foreach (MissionObjectives first in MissionObjectivesById.Values)
        {
            return first;
        }
        return null;
    }

    public static int GetObjectiveCount()
    {
        MissionObjectives? objectives = GetObjectives();
        return objectives != null ? objectives.Objectives.Count : 0;
    }

    public static MissionObjective RequireObjective(int index) =>
        GetObjective(index) ?? throw new InvalidOperationException("The shown mission has no objective at the index.");

    public static MissionObjective? GetObjective(int index)
    {
        MissionObjectives? objectives = GetObjectives();
        if (objectives != null && index >= 0 && index < objectives.Objectives.Count)
        {
            return objectives.Objectives[index];
        }
        return null;
    }

    public static int GetObjectiveHash(int index)
    {
        if (GetObjective(index) is not { } objective)
        {
            return 0;
        }

        uint hash = (uint)objective.Text.StringId;
        for (FormattedText.Argument? argument = objective.Text.Arguments; argument != null; argument = argument.Next)
        {
            hash = (hash << 1) | (hash >> 31);
            if (argument.Type != FormattedArgumentType.ReputationInstance && argument.Type != FormattedArgumentType.NavigationMarker && argument.Type != FormattedArgumentType.Text)
            {
                hash += argument.Number;
            }
        }
        return (int)hash;
    }

    public static bool HasMissionText()
    {
        if (GetObjectiveCount() == 0)
        {
            return false;
        }
        MissionObjectives? objectives = GetObjectives();
        return objectives != null && objectives.Text.StringId != StringId.None && objectives.Text.StringId != FormattedStringIds.IdsSpace;
    }

    public static void RequestRankLevel()
    {
        RankLevel = unchecked((uint)-1);
        ClientMain.Server.RequestRankLevel(ClientId);
    }

    public static void ClearFormation() => s_formationShips.Clear();

    public static void AddFormationShip(ObjectId ship) => s_formationShips.Add(ship);

    public static int GetFormationCount() => s_formationShips.Count;

    public static ObjectId GetFormationShip(int index)
    {
        if (index >= 0 && index < s_formationShips.Count)
        {
            return s_formationShips[index];
        }
        return ObjectId.None;
    }

    public static void ClearGroupMission()
    {
        GroupMissionOffer = 0;
        GroupMissionLeader = ClientId.None;
        GroupMissionSequence = null;
    }

    public static void Reset()
    {
        ShipArchetype = ArchetypeId.None;
        HullStatus = 0.0f;
        ClearWaypoints();
        ResetLists();
    }

    public static void ResetLists()
    {
        CollisionGroups.Clear();
        Equipment.Equip.Clear();
        ClearObjectives();
        s_visitedStates.Clear();
        NeuroNetStoryStar.ClearObjectives();
        NeuroNetStoryStar.SetNewRank(0);
    }

    public static void SetCommCostume(in Costume costume) => s_commCostume = costume;

    public static ref Costume GetCommCostume() => ref s_commCostume;

    public static void RequestShipArchetype(ArchetypeId archetypeId) => ClientMain.Server.RequestShipArchetype(archetypeId, ClientId);

    public static void SetShipArchetype(ArchetypeId archetypeId)
    {
        if (ShipArchetype == archetypeId)
        {
            return;
        }

        ShipArchetype = archetypeId;
        CollisionGroups.Clear();
        if (archetypeId.IsValid)
        {
            if (Archetype.GetShip(archetypeId) is { } ship)
            {
                ship.GetUndamagedCollisionGroupList(CollisionGroups);
            }
            else
            {
                Log.Error($"Error retrieving ship type {archetypeId}");
            }
        }

        if (ShipObject.GetPlayer() is { } playerShip)
        {
            playerShip.SetEquipment(Equipment);
            playerShip.SetShip(ShipArchetype);
            playerShip.Load();
        }
    }

    public static void RequestCollisionGroups(List<CollisionGroupState> groups) => ClientMain.Server.RequestCollisionGroups(groups, ClientId);

    public static void SetCollisionGroups(List<CollisionGroupState> groups)
    {
        CollisionGroups.Clear();
        CollisionGroups.AddRange(groups);
        CollisionGroupsVersion++;
        ShipObject.GetPlayer()?.Reload();
    }

    public static void SetCollisionGroupHealth(ushort id, float health)
    {
        foreach (ref CollisionGroupState group in CollectionsMarshal.AsSpan(CollisionGroups))
        {
            if (group.Id == id)
            {
                group.Health = health;
                break;
            }
        }
        CollisionGroupsVersion++;
    }

    public static void RequestHullStatus(float status) => ClientMain.Server.RequestHullStatus(status, ClientId);

    public static void RequestEquipment(EquipmentItemList list) => ClientMain.Server.RequestEquipment(list, ClientId);

    public static void SetEquipment(EquipmentItemList list)
    {
        Equipment.Equip.Clear();
        Equipment.CopyFrom(list);
        EquipmentVersion++;
    }

    public static void AddItem(EquipmentItem item)
    {
        EquipmentVersion++;
        bool combined = Equipment.AddEquipmentItem(item, GoodList.IsCombinable(item.GetArchetypeId()));
        ShipObject.GetPlayer()?.AddItem(combined, item.GetArchetypeId(), item.GetHardpoint());
    }

    public static bool RemoveItem(ushort id, int count)
    {
        if (Equipment.FindEquipmentItem(id) is not { } item)
        {
            return false;
        }

        EquipmentItem removed = item.Clone();
        EquipmentVersion++;
        ItemRemoval result = Equipment.RemoveEquipmentItem(id, count);
        ShipObject.GetPlayer()?.RemoveItem(result, removed.Hardpoint);
        return true;
    }

    public static void RequestRemoveItem(ushort id, int count)
    {
        ClientMain.Server.RequestRemoveItem(id, count, ClientId);
        RemoveItem(id, count);
    }

    public static void RequestMountItem(ArchetypeId archetypeId, in CacheString hardpoint, float status) =>
        ClientMain.Server.RequestAddItem(archetypeId, hardpoint.Value, 1, status, true, ClientId);

    public static void RequestAddInternalItem(ArchetypeId archetypeId, float status) =>
        ClientMain.Server.RequestAddItem(archetypeId, EquipmentItem.CargoBayHardpointName.Value, 1, status, true, ClientId);

    public static void RequestAddCargo(ArchetypeId archetypeId, int count, float status) =>
        ClientMain.Server.RequestAddItem(archetypeId, EquipmentItem.CargoBayHardpointName.Value, count, status, false, ClientId);

    public static void ModifyItem(ushort id, in CacheString hardpoint, int count, float status, bool equipped)
    {
        if (Equipment.FindEquipmentItem(id) is not { } item)
        {
            return;
        }

        EquipmentVersion++;
        if (item.Hardpoint.Value != hardpoint.Value)
        {
            EquipmentItem moved = item.Clone();
            EquipmentItem beforeMove = item.Clone();
            ItemRemoval removed = Equipment.RemoveEquipmentItem(item.Id, -1);
            moved.SetHardpoint(hardpoint);
            moved.SetCount(count);
            moved.Status = status;
            moved.Equipped = equipped;
            bool combined = Equipment.AddEquipmentItem(moved, GoodList.IsCombinable(moved.ArchetypeId));
            if (ShipObject.GetPlayer() is { } ship)
            {
                ship.RemoveItem(removed, beforeMove.Hardpoint);
                ship.AddItem(combined, moved.ArchetypeId, hardpoint);
            }
        }
        else
        {
            item.SetCount(count);
            item.Status = status;
            item.Equipped = equipped;
        }
    }

    public static ClientId ClientId;
    public static ObjectId ShipId;
    public static string Name = "";
    public static uint GroupMissionOffer;
    public static ClientId GroupMissionLeader;
    public static ScriptSequence? GroupMissionSequence;
    public const int MaxWaypoints = 99;
    public static readonly SortedDictionary<uint, MissionObjectives> MissionObjectivesById = [];
    internal static readonly Dictionary<uint, VisitState> s_visitedStates = [];
    internal static Vector s_position;
    internal static Matrix3 s_orientation;
    internal static readonly PlayerWaypoint[] s_waypoints = Arrays.New<PlayerWaypoint>(MaxWaypoints);
    public static int WaypointCount { get; internal set; }
    public static ObjectId BestPathObject { get; internal set; }
    public static List<CollisionGroupState> CollisionGroups { get; internal set; } = new();
    public static EquipmentItemList Equipment { get; internal set; } = new();
    public static int EquipmentVersion { get; internal set; }
    public static int CollisionGroupsVersion { get; internal set; }
    internal static Costume s_commCostume = new();
    public static SystemId System { get; internal set; }
    internal static BaseId s_baseId;
    public static RoomId Location { get; internal set; }
    public static uint Voice { get; internal set; }
    public static int Cash { get; internal set; }
    public static int Reputation { get; internal set; } = -1;
    public static ArchetypeId ShipArchetype { get; internal set; }
    public static float HullStatus { get; internal set; }
    public static uint RankLevel { get; internal set; }
    internal static readonly List<ObjectId> s_formationShips = [];
    internal static BaseId s_objectiveBase;
    internal static SystemId s_objectiveSystem;
    internal static readonly Watcher<SpaceObject> s_objectiveSolar = new();

    internal static void FindObjectiveSolar()
    {
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Solar); @object != null; @object = @object.Next)
        {
            if (((ClientSolar)@object).CommonSolar().Base == s_objectiveBase)
            {
                s_objectiveSolar.CopyFrom(@object);
                return;
            }
        }
    }

    internal static SpaceObject? GetBaseSolar(BaseId @base)
    {
        if (s_objectiveBase != @base)
        {
            s_objectiveBase = @base;
            s_objectiveSystem = Universe.GetBase(@base)?.GetSystem() ?? SystemId.None;
            s_objectiveSolar.CopyFrom((SpaceObject?)null);
        }
        if (s_objectiveSolar.Get() == null && s_objectiveSystem == System)
        {
            FindObjectiveSolar();
        }
        return s_objectiveSolar.Get();
    }

    internal static void VisitSystem(SystemId system)
    {
        if (Universe.GetSystem(system) is { } starSystem)
        {
            VisitState visit = starSystem.GetVisit();
            if (!visit.HasFlag(VisitState.Seen) && !visit.HasFlag(VisitState.Never))
            {
                SetVisitedState(system.Value, visit | VisitState.Seen, true);
            }
        }
    }
}
