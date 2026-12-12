using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public static class Player
{
    public static void RequestModifyItem(ushort id, in CacheString hardpoint, int count, float status, bool equipped)
    {
        ClientMain.Server!.RequestModifyItem(id, hardpoint.Value, count, status, equipped, ClientId);
        ModifyItem(id, hardpoint, count, status, equipped);
    }

    public static EquipmentItem? FindEquipment(ushort id)
    {
        return s_equipment.FindEquipmentItem(id);
    }

    public static EquipmentItem? FindCargo(uint archetypeId)
    {
        for (EquipmentItem? item = s_equipment.NextOfArchetype(archetypeId, null); item != null;
            item = s_equipment.NextOfArchetype(archetypeId, item))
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
        Archetype.Ship? ship = s_shipArchetypeId != 0 ? Archetype.GetShip(s_shipArchetypeId) : null;
        return ship != null ? ship.HoldSize : 0.0f;
    }

    public static float GetCargoSpaceOccupied()
    {
        return s_equipment.GetCargoSpaceOccupied();
    }

    public static void RequestSetCash(int amount)
    {
        ClientMain.Server!.RequestSetCash(amount, ClientId);
    }

    public static int GetCash()
    {
        return s_cash;
    }

    public static void SetCash(int amount, bool silent)
    {
        if (!silent && amount > s_cash)
        {
            InterfaceSound.PlayOrRestart(InterfaceSound.ReceiveMoney);
        }
        s_cash = amount;
    }

    public static void RequestAddCash(int amount)
    {
        ClientMain.Server!.RequestChangeCash(amount, ClientId);
    }

    public static void RequestRemoveCash(int amount)
    {
        ClientMain.Server!.RequestChangeCash(-amount, ClientId);
    }

    public static bool IsDocked()
    {
        return !NicknameId.IsNull(s_baseId);
    }

    public static uint GetSystem()
    {
        return s_systemId;
    }

    public static void SetSystem(uint system)
    {
        s_systemId = system;
        VisitSystem(system);
    }

    public static ref uint GetBase()
    {
        return ref s_baseId;
    }

    public static void SetBase(uint @base)
    {
        s_baseId = @base;
        Universe.Base? universeBase = !NicknameId.IsNull(@base) ? Universe.GetBase(@base) : null;
        if (universeBase != null)
        {
            s_systemId = universeBase.GetSystem();
            VisitSystem(s_systemId);
        }
    }

    public static uint GetLocation()
    {
        return s_locationId;
    }

    public static void SetLocation(uint location)
    {
        s_locationId = location;
    }

    public static ref Vector GetPosition()
    {
        return ref s_position;
    }

    public static void SetPosition(in Vector value)
    {
        s_position = value;
    }

    public static ref Matrix3 GetOrientation()
    {
        return ref s_orientation;
    }

    public static void SetOrientation(in Matrix3 value)
    {
        s_orientation = value;
    }

    public static bool GetVisitedState(uint id, ref VisitFlags state)
    {
        return s_visitedStates.TryGetValue(id, out state);
    }

    public static void SetVisitedState(uint id, VisitFlags visit, bool sendToServer)
    {
        VisitFlags state = VisitFlags.None;
        if (GetVisitedState(id, ref state) && (state & visit) == visit)
        {
            return;
        }

        s_visitedStates[id] = s_visitedStates.GetValueOrDefault(id) | visit;
        if (sendToServer)
        {
            global::System.Collections.Generic.List<VisitEntry> visits = [new VisitEntry { Id = id, Flags = visit }];
            ClientMain.Server!.SetVisitedState(ClientId, visits);
        }
    }

    public static int GetWaypointCount()
    {
        return s_waypointCount;
    }

    public static PlayerWaypoint? GetWaypoint(int index)
    {
        if (index < 0 || index >= s_waypointCount)
        {
            return null;
        }

        PlayerWaypoint waypoint = s_waypoints[index];
        if (GetSystem() != waypoint.SystemId)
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
        if (s_waypointCount > 0)
        {
            s_waypointCount = 0;
            HudWaypoint.OnWaypointsCleared();
        }
    }

    public static void RemoveWaypoint(int index)
    {
        if (index < 0 || index >= s_waypointCount)
        {
            return;
        }

        s_waypointCount--;
        for (int waypointIndex = index; waypointIndex < s_waypointCount; waypointIndex++)
        {
            s_waypoints[waypointIndex].CopyFrom(s_waypoints[waypointIndex + 1]);
        }
    }

    public static int GetLastWaypointNumber()
    {
        int number = 0;
        for (int waypointIndex = 0; waypointIndex < s_waypointCount; waypointIndex++)
        {
            if (s_waypoints[waypointIndex].Number > number)
            {
                number = s_waypoints[waypointIndex].Number;
            }
        }
        return number;
    }

    public static void AddWaypoint(in Vector position, uint system, uint @object)
    {
        if (s_waypointCount >= MaxWaypoints)
        {
            return;
        }

        int number = GetLastWaypointNumber();
        if (number >= MaxWaypoints)
        {
            return;
        }

        PlayerWaypoint waypoint = s_waypoints[s_waypointCount++];
        waypoint.Position = position;
        waypoint.ObjectId = @object;
        waypoint.Number = number + 1;
        waypoint.SystemId = system;
    }

    public static void RequestBestPath(in Vector from, in Vector destination, uint @object, uint system)
    {
        s_bestPathObject = @object;
        BestPath request = new BestPath();
        request.Id = (uint)s_reputation;
        request.Waypoints.Add(new BestPathWaypoint { Position = from, Object = 0, System = s_systemId });
        request.Waypoints.Add(new BestPathWaypoint { Position = destination, Object = 0, System = system });
        ClientMain.Server!.RequestBestPath(ClientId, request);
    }

    public static uint GetBestPathObject()
    {
        return s_bestPathObject;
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
        MissionObjective? objective = GetObjective(index);
        if (objective == null)
        {
            return 0;
        }

        uint hash = objective.Text.StringId;
        for (FormattedText.Argument? argument = objective.Text.Arguments; argument != null; argument = argument.Next)
        {
            hash = (hash << 1) | (hash >> 31);
            if (argument.Type != 'R' && argument.Type != 'N' && argument.Type != '!')
            {
                hash += argument.Value is uint bits ? bits : 0;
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
        return objectives != null && objectives.Text.StringId != 0 && objectives.Text.StringId != 1;
    }

    public static uint GetRankLevel()
    {
        return s_rankLevel;
    }

    public static void SetRankLevel(uint level)
    {
        s_rankLevel = level;
    }

    public static void RequestRankLevel()
    {
        s_rankLevel = unchecked((uint)-1);
        ClientMain.Server!.RequestRankLevel(ClientId);
    }

    public static void ClearFormation()
    {
        s_formationShips.Clear();
    }

    public static void AddFormationShip(uint ship)
    {
        s_formationShips.Add(ship);
    }

    public static int GetFormationCount()
    {
        return s_formationShips.Count;
    }

    public static uint GetFormationShip(int index)
    {
        if (index >= 0 && index < s_formationShips.Count)
        {
            return s_formationShips[index];
        }
        return 0;
    }

    public static void ClearGroupMission()
    {
        GroupMissionOffer = 0;
        GroupMissionLeader = 0;
        GroupMissionSequence = null;
    }

    public static void Reset()
    {
        s_shipArchetypeId = 0;
        s_hullStatus = 0.0f;
        ClearWaypoints();
        ResetLists();
    }

    public static void ResetLists()
    {
        s_collisionGroups.Clear();
        s_equipment.Equip.Clear();
        ClearObjectives();
        s_visitedStates.Clear();
        NeuroNetStoryStar.ClearObjectives();
        NeuroNetStoryStar.SetNewRank(0);
    }

    public static void SetCommCostume(in Costume costume)
    {
        s_commCostume = costume;
    }

    public static ref Costume GetCommCostume()
    {
        return ref s_commCostume;
    }

    public static uint GetVoice()
    {
        return s_voiceId;
    }

    public static void SetVoice(uint voice)
    {
        s_voiceId = voice;
    }

    public static int GetReputation()
    {
        return s_reputation;
    }

    public static void SetReputation(int value)
    {
        s_reputation = value;
    }

    public static void RequestShipArchetype(uint archetypeId)
    {
        ClientMain.Server!.RequestShipArchetype(archetypeId, ClientId);
    }

    public static uint GetShipArchetype()
    {
        return s_shipArchetypeId;
    }

    public static void SetShipArchetype(uint archetypeId)
    {
        if (s_shipArchetypeId == archetypeId)
        {
            return;
        }

        s_shipArchetypeId = archetypeId;
        s_collisionGroups.Clear();
        if (!NicknameId.IsNull(archetypeId))
        {
            Archetype.Ship? ship = Archetype.GetShip(archetypeId);
            if (ship != null)
            {
                ship.GetUndamagedCollisionGroupList(s_collisionGroups);
            }
            else
            {
                GameLog.Error($"Error retrieving ship type {archetypeId}");
            }
        }

        ShipObject? playerShip = ShipObject.GetPlayer();
        if (playerShip != null)
        {
            playerShip.SetEquipment(s_equipment);
            playerShip.SetShip(s_shipArchetypeId);
            playerShip.Load();
        }
    }

    public static List<CollisionGroupState>? GetCollisionGroups()
    {
        return s_collisionGroups;
    }

    public static void RequestCollisionGroups(List<CollisionGroupState> groups)
    {
        ClientMain.Server!.RequestCollisionGroups(groups, ClientId);
    }

    public static void SetCollisionGroups(List<CollisionGroupState> groups)
    {
        s_collisionGroups.Clear();
        s_collisionGroups.AddRange(groups);
        s_collisionGroupsVersion++;
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.Reload();
        }
    }

    public static void SetCollisionGroupHealth(ushort id, float health)
    {
        foreach (ref CollisionGroupState group in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(s_collisionGroups))
        {
            if (group.Id == id)
            {
                group.Health = health;
                break;
            }
        }
        s_collisionGroupsVersion++;
    }

    public static int GetCollisionGroupsVersion()
    {
        return s_collisionGroupsVersion;
    }

    public static void RequestHullStatus(float status)
    {
        ClientMain.Server!.RequestHullStatus(status, ClientId);
    }

    public static float GetHullStatus()
    {
        return s_hullStatus;
    }

    public static void SetHullStatus(float status)
    {
        s_hullStatus = status;
    }

    public static void RequestEquipment(EquipmentItemList list)
    {
        ClientMain.Server!.RequestEquipment(list, ClientId);
    }

    public static EquipmentItemList? GetEquipment()
    {
        return s_equipment;
    }

    public static void SetEquipment(EquipmentItemList list)
    {
        s_equipment.Equip.Clear();
        s_equipment.CopyFrom(list);
        s_equipmentVersion++;
    }

    public static int GetEquipmentVersion()
    {
        return s_equipmentVersion;
    }

    public static void AddItem(EquipmentItem item)
    {
        s_equipmentVersion++;
        int added = s_equipment.AddEquipmentItem(item, GoodList.IsCombinable(item.GetArchetypeId()));
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.AddItem(added, item.GetArchetypeId(), item.GetHardpoint());
        }
    }

    public static bool RemoveItem(ushort id, int count)
    {
        EquipmentItem? item = s_equipment.FindEquipmentItem(id);
        if (item == null)
        {
            return false;
        }

        EquipmentItem removed = item.Clone();
        s_equipmentVersion++;
        int result = s_equipment.RemoveEquipmentItem(id, count);
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.RemoveItem(result, removed.Hardpoint);
        }
        return true;
    }

    public static void RequestRemoveItem(ushort id, int count)
    {
        ClientMain.Server!.RequestRemoveItem(id, count, ClientId);
        RemoveItem(id, count);
    }

    public static void RequestMountItem(uint good, in CacheString hardpoint, float status)
    {
        ClientMain.Server!.RequestAddItem(good, hardpoint.Value, 1, status, true, ClientId);
    }

    public static void RequestAddInternalItem(uint good, float status)
    {
        ClientMain.Server!.RequestAddItem(good, EquipmentItem.CargoBayHardpointName.Value, 1, status, true, ClientId);
    }

    public static void RequestAddCargo(uint good, int count, float status)
    {
        ClientMain.Server!.RequestAddItem(good, EquipmentItem.CargoBayHardpointName.Value, count, status, false, ClientId);
    }

    public static void ModifyItem(ushort id, in CacheString hardpoint, int count, float status, bool equipped)
    {
        EquipmentItem? item = s_equipment.FindEquipmentItem(id);
        if (item == null)
        {
            return;
        }

        s_equipmentVersion++;
        if (item.Hardpoint.Value != hardpoint.Value)
        {
            EquipmentItem moved = item.Clone();
            EquipmentItem beforeMove = item.Clone();
            int removed = s_equipment.RemoveEquipmentItem(item.Id, -1);
            moved.SetHardpoint(hardpoint);
            moved.SetCount(count);
            moved.SetStatus(status);
            moved.SetEquipped(equipped);
            int added = s_equipment.AddEquipmentItem(moved, GoodList.IsCombinable(moved.ArchetypeId));
            ShipObject? ship = ShipObject.GetPlayer();
            if (ship != null)
            {
                ship.RemoveItem(removed, beforeMove.Hardpoint);
                ship.AddItem(added, moved.ArchetypeId, hardpoint);
            }
        }
        else
        {
            item.SetCount(count);
            item.SetStatus(status);
            item.SetEquipped(equipped);
        }
    }

    public static uint ClientId = 0;
    public static uint ShipId = 0;
    public static string Name = "";
    public static uint GroupMissionOffer = 0;
    public static uint GroupMissionLeader = 0;
    public static ScriptSequence? GroupMissionSequence;
    public const int MaxWaypoints = 99;
    public const uint ObjectiveStateMask = 0x0F;
    public const uint ObjectiveDone = 3;
    public const uint ObjectiveHidden = 9;
    public const uint ObjectiveStep = 10;
    public const uint ObjectiveQueuedFlag = 0x10;
    public const uint ObjectiveLoggedFlag = 0x20;
    public const uint ObjectiveQueueResetFlag = 0x80;
    public static SortedDictionary<uint, MissionObjectives> MissionObjectivesById = [];
    internal static Dictionary<uint, VisitFlags> s_visitedStates = [];
    internal static Vector s_position;
    internal static Matrix3 s_orientation;
    internal static PlayerWaypoint[] s_waypoints = Arrays.New<PlayerWaypoint>(99);
    internal static int s_waypointCount = 0;
    internal static uint s_bestPathObject = 0;
    internal static List<CollisionGroupState> s_collisionGroups = new();
    internal static EquipmentItemList s_equipment = new();
    internal static int s_equipmentVersion = 0;
    internal static int s_collisionGroupsVersion = 0;
    internal static Costume s_commCostume = new();
    internal static uint s_systemId = 0;
    internal static uint s_baseId = 0;
    internal static uint s_locationId = 0;
    internal static uint s_voiceId = 0;
    internal static int s_cash = 0;
    internal static int s_reputation = -1;
    internal static uint s_shipArchetypeId = 0;
    internal static float s_hullStatus = 0.0f;
    internal static uint s_rankLevel = 0;
    internal static List<uint> s_formationShips = [];
    internal static uint s_objectiveBase = 0;
    internal static uint s_objectiveSystem = 0;
    internal static bool s_objectiveSolarSearched = false;
    internal static Watcher<SpaceObject> s_objectiveSolar = new();

    internal static void FindObjectiveSolar()
    {
        s_objectiveSolarSearched = true;
        for (ClientGameObject? @object = ObjectDatabase.First((int)ObjectKind.Solar); @object != null; @object = @object.Next)
        {
            if (Solar.Cast(@object)!.Base == s_objectiveBase)
            {
                s_objectiveSolar.CopyFrom(@object);
                return;
            }
        }
    }

    internal static SpaceObject? GetBaseSolar(uint @base)
    {
        if (s_objectiveBase != @base)
        {
            s_objectiveBase = @base;
            s_objectiveSystem = 0;
            s_objectiveSolar.CopyFrom((SpaceObject?)null);
            s_objectiveSolarSearched = false;
            Universe.Base? universeBase = Universe.GetBase(@base);
            if (universeBase != null)
            {
                s_objectiveSystem = universeBase.GetSystem();
                if (s_objectiveSystem == s_systemId)
                {
                    FindObjectiveSolar();
                }
            }
        }
        if (s_objectiveSystem == s_systemId && !s_objectiveSolarSearched)
        {
            FindObjectiveSolar();
        }
        return s_objectiveSolar.Get();
    }

    internal static void VisitSystem(uint system)
    {
        Universe.StarSystem? starSystem = Universe.GetSystem(system);
        if (starSystem != null)
        {
            VisitFlags visit = starSystem.GetVisit();
            if ((visit & (VisitFlags.Seen | VisitFlags.Never)) == 0)
            {
                SetVisitedState(system, visit | VisitFlags.Seen, true);
            }
        }
    }
}
