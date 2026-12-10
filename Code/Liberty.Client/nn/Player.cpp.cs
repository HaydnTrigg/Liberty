
namespace Liberty.Client;
using static Liberty.Client.Player_cpp;

public partial class MissionObjective
{

    public GameObject? get_object()
    {
        for (FmtStr.Val? val = text.vals; val != null; val = val.next)
        {
            uint value = val.value is uint bits ? bits : 0;
            switch (val.type)
            {
                case 'B':
                    return (GameObject?)GetBaseSolar(value);
                case 'R':
                    return ObjDB_FindByReputation(value, (int)OBJDB_ANY);
            }
        }
        return null;
    }

    public bool get_location(ref Vector position, ref uint system)
    {
        GameObject? @object = get_object();
        if (@object != null)
        {
            system = Player_GetSystem();
            position = @object.get_position();
            return true;
        }

        for (FmtStr.Val? val = text.vals; val != null; val = val.next)
        {
            if (val.type == 'N')
            {
                FmtStr.NavMarker marker = (FmtStr.NavMarker)val.value!;
                system = marker.system;
                position = marker.pos;
                return true;
            }
        }
        return false;
    }
}

public static partial class Globals
{
    public static void Player_ClearGroupMission()
    {
        groupMissionOffer = 0;
        groupMissionLeader = 0;
        groupMissionSequence = null;
    }

    public static void Player_Reset()
    {
        shipArch = 0;
        hullStatus = 0.0f;
        Player_ClearWaypoints();
        Player_ResetLists();
    }

    public static void Player_ResetLists()
    {
        collisionGroups.clear();
        equipment.equip.clear();
        for (StdMap<uint, MissionObjectives>.ReverseIterator it = missionObjectives.rbegin(); it != missionObjectives.rend(); ++it)
        {
            it.Value.second.Delete();
        }
        missionObjectives.clear();
        visited.clear();
        StoryStar_ClearObjectives();
        StoryStar_SetNewRank(0);
    }

    public static void Player_SetBaseCostume(in Costume costume)
    {
        baseCostume = costume;
    }

    public static void Player_SetCommCostume(in Costume costume)
    {
        commCostume = costume;
    }

    public static ref Costume Player_GetCommCostume()
    {
        return ref commCostume;
    }

    public static uint Player_GetVoice()
    {
        return voiceID;
    }

    public static void Player_SetVoice(uint voice)
    {
        voiceID = voice;
    }

    public static int Player_GetReputation()
    {
        return reputation;
    }

    public static void Player_SetReputation(int value)
    {
        reputation = value;
    }

    public static void Player_SetNumKills(uint value)
    {
        numKills = value;
    }

    public static void Player_SetNumMissionSuccesses(uint value)
    {
        numMissionSuccesses = value;
    }

    public static void Player_SetNumMissionFailures(uint value)
    {
        numMissionFailures = value;
    }

    public static void Player_ReqShipArch(uint arch)
    {
        Globals.g_pServer!.ReqShipArch(arch, clientID);
    }

    public static uint Player_GetShipArch()
    {
        return shipArch;
    }

    public static void Player_SetShipArch(uint arch)
    {
        if (shipArch == arch)
        {
            return;
        }

        shipArch = arch;
        collisionGroups.clear();
        if (!IsNullID(arch))
        {
            Archetype.Ship? ship = Archetype.GetShip(arch);
            if (ship != null)
            {
                ship.get_undamaged_collision_group_list(collisionGroups);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/nn/Player.cpp", 241, CFormat.Sprintf("Error retrieving ship type %u", arch));
            }
        }

        ShipObject? @object = ShipObject_GetPlayer();
        if (@object != null)
        {
            @object.set_equipment(equipment);
            @object.set_ship(shipArch);
            @object.load();
        }
    }

    public static StdList<CollisionGroupDesc>? Player_GetCollisionGroups()
    {
        return collisionGroups;
    }

    public static void Player_ReqCollisionGroups(StdList<CollisionGroupDesc> groups)
    {
        Globals.g_pServer!.ReqCollisionGroups(groups, clientID);
    }

    public static void Player_SetCollisionGroups(StdList<CollisionGroupDesc> groups)
    {
        collisionGroups.CopyFrom(groups);
        collisionGroupsVersion++;
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.reload();
        }
    }

    public static void Player_SetCollisionGroupHealth(ushort id, float health)
    {
        foreach (ref CollisionGroupDesc group in collisionGroups)
        {
            if (group.id == id)
            {
                group.health = health;
                break;
            }
        }
        collisionGroupsVersion++;
    }

    public static int Player_GetCollisionGroupsVersion()
    {
        return collisionGroupsVersion;
    }

    public static void Player_ReqHullStatus(float status)
    {
        Globals.g_pServer!.ReqHullStatus(status, clientID);
    }

    public static float Player_GetHullStatus()
    {
        return hullStatus;
    }

    public static void Player_SetHullStatus(float status)
    {
        hullStatus = status;
    }

    public static void Player_ReqEquipment(EquipDescList list)
    {
        Globals.g_pServer!.ReqEquipment(list, clientID);
    }

    public static EquipDescList? Player_GetEquipment()
    {
        return equipment;
    }

    public static void Player_SetEquipment(EquipDescList list)
    {
        equipment.equip.clear();
        equipment.CopyFrom(list);
        equipmentVersion++;
    }

    public static int Player_GetEquipmentVersion()
    {
        return equipmentVersion;
    }

    public static void Player_AddItem(uint client, EquipDesc item)
    {
        equipmentVersion++;
        int added = equipment.add_equipment_item(item, arch_is_combinable(item.get_arch_id()));
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.add_item(added, item.get_arch_id(), item.get_id(), item.get_hardpoint(), item.get_count(),
                item.get_status());
        }
    }

    public static bool Player_RemoveItem(uint client, ushort id, int count)
    {
        EquipDesc? item = equipment.find_equipment_item(id);
        if (item == null)
        {
            return false;
        }

        EquipDesc removed = item.Clone();
        equipmentVersion++;
        int result = equipment.remove_equipment_item(id, count);
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.remove_item(result, removed.archID, removed.id, removed.hardpoint, count);
        }
        return true;
    }

    public static bool Player_ReqRemoveItem(ushort id, int count)
    {
        Globals.g_pServer!.ReqRemoveItem(id, count, clientID);
        return Player_RemoveItem(0, id, count);
    }

    public static void Player_ReqMountItem(uint good, in CacheString hardpoint, float status)
    {
        Globals.g_pServer!.ReqAddItem(good, hardpoint.value, 1, status, true, clientID);
    }

    public static void Player_ReqAddInternalItem(uint good, float status)
    {
        Globals.g_pServer!.ReqAddItem(good, EquipDesc.CARGO_BAY_HP_NAME.value, 1, status, true, clientID);
    }

    public static void Player_ReqAddCargo(uint good, int count, float status)
    {
        Globals.g_pServer!.ReqAddItem(good, EquipDesc.CARGO_BAY_HP_NAME.value, count, status, false, clientID);
    }

    public static bool Player_ModifyItem(ushort id, in CacheString hardpoint, int count, float status, bool equipped)
    {
        EquipDesc? item = equipment.find_equipment_item(id);
        if (item == null)
        {
            return false;
        }

        equipmentVersion++;
        if (item.hardpoint.value != hardpoint.value)
        {
            EquipDesc moved = item.Clone();
            EquipDesc left = item.Clone();
            int removed = equipment.remove_equipment_item(item.id, -1);
            moved.set_hardpoint(hardpoint);
            moved.set_count(count);
            moved.set_status(status);
            moved.set_equipped(equipped);
            int added = equipment.add_equipment_item(moved, arch_is_combinable(moved.archID));
            ShipObject? ship = ShipObject_GetPlayer();
            if (ship != null)
            {
                ship.remove_item(removed, left.archID, left.id, left.hardpoint, left.count);
                ship.add_item(added, moved.archID, moved.id, hardpoint, count, status);
            }
        }
        else
        {
            item.set_count(count);
            item.set_status(status);
            item.set_equipped(equipped);
        }
        return true;
    }

    public static void Player_ReqModifyItem(ushort id, in CacheString hardpoint, int count, float status, bool equipped)
    {
        Globals.g_pServer!.ReqModifyItem(id, hardpoint.value, count, status, equipped, clientID);
        Player_ModifyItem(id, hardpoint, count, status, equipped);
    }

    public static EquipDesc? Player_FindEquipment(ushort id)
    {
        return equipment.find_equipment_item(id);
    }

    public static EquipDesc? Player_FindCargo(uint arch)
    {
        for (EquipDesc? item = equipment.traverse_equipment_type(arch, null); item != null;
            item = equipment.traverse_equipment_type(arch, item))
        {
            if (!item.temporary)
            {
                return item;
            }
        }
        return null;
    }

    public static float Player_GetCargoCapacity()
    {
        Archetype.Ship? ship = shipArch != 0 ? Archetype.GetShip(shipArch) : null;
        return ship != null ? ship.holdSize : 0.0f;
    }

    public static float Player_GetCargoSpaceOccupied()
    {
        return equipment.get_cargo_space_occupied();
    }

    public static void Player_ReqSetCash(int amount)
    {
        Globals.g_pServer!.ReqSetCash(amount, clientID);
    }

    public static int Player_GetCash()
    {
        return cash;
    }

    public static void Player_SetCash(int amount, bool silent)
    {
        if (!silent && amount > cash)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_RECEIVE_MONEY);
        }
        cash = amount;
    }

    public static void Player_ReqAddCash(int amount)
    {
        Globals.g_pServer!.ReqChangeCash(amount, clientID);
    }

    public static void Player_ReqRemoveCash(int amount)
    {
        Globals.g_pServer!.ReqChangeCash(-amount, clientID);
    }

    public static bool Player_InBase()
    {
        return !IsNullID(baseID);
    }

    public static uint Player_GetSystem()
    {
        return systemID;
    }

    public static void Player_SetSystem(uint system)
    {
        systemID = system;
        VisitSystem(system);
    }

    public static ref uint Player_GetBase()
    {
        return ref baseID;
    }

    public static void Player_SetBase(uint @base)
    {
        baseID = @base;
        Universe.IBase? info = !IsNullID(@base) ? Universe.get_base(@base) : null;
        if (info != null)
        {
            systemID = info.get_system();
            VisitSystem(systemID);
        }
    }

    public static uint Player_GetLocation()
    {
        return locationID;
    }

    public static void Player_SetLocation(uint location)
    {
        locationID = location;
    }

    public static ref Vector Player_GetPosition()
    {
        return ref position;
    }

    public static void Player_SetPosition(in Vector value)
    {
        position = value;
    }

    public static ref Matrix3 Player_GetOrientation()
    {
        return ref orientation;
    }

    public static void Player_SetOrientation(in Matrix3 value)
    {
        orientation = value;
    }

    public static bool Player_GetVisitedState(uint id, ref byte state)
    {
        StdMap<uint, byte>.Iterator it = visited.find(id);
        if (it == visited.end())
        {
            return false;
        }
        state = it.Value.second;
        return true;
    }

    public static void Player_SetVisitedState(uint id, byte flags, bool send)
    {
        byte state = 0;
        if (Player_GetVisitedState(id, ref state) && (state & flags) == flags)
        {
            return;
        }

        visited[id] |= flags;
        if (send)
        {
            StdVector<VisitEntry> visits = new();
            visits.push_back(new VisitEntry { id = id, flags = flags });
            Globals.g_pServer!.SetVisitedState(clientID, visits);
        }
    }

    public static int Player_GetWaypointCount()
    {
        return waypointCount;
    }

    public static PlayerWaypoint? Player_GetWaypoint(int index)
    {
        if (index < 0 || index >= waypointCount)
        {
            return null;
        }

        PlayerWaypoint waypoint = waypoints[index];
        if (Player_GetSystem() != waypoint.system)
        {
            return null;
        }

        return waypoints[index];
    }

    public static void Player_ClearWaypoints()
    {
        if (waypointCount > 0)
        {
            waypointCount = 0;
            HUDWaypoint_OnWaypointsCleared();
        }
    }

    public static void Player_RemoveWaypoint(int index)
    {
        if (index < 0 || index >= waypointCount)
        {
            return;
        }

        waypointCount--;
        for (int i = index; i < waypointCount; i++)
        {
            waypoints[i].CopyFrom(waypoints[i + 1]);
        }
    }

    public static int Player_GetLastWaypointNumber()
    {
        int number = 0;
        for (int i = 0; i < waypointCount; i++)
        {
            if (waypoints[i].number > number)
            {
                number = waypoints[i].number;
            }
        }
        return number;
    }

    public static bool Player_AddWaypoint(in Vector pos, uint system, uint @object)
    {
        if (waypointCount >= PLAYER_MAX_WAYPOINTS)
        {
            return false;
        }

        int number = Player_GetLastWaypointNumber();
        if (number >= PLAYER_MAX_WAYPOINTS)
        {
            return false;
        }

        PlayerWaypoint waypoint = waypoints[waypointCount++];
        waypoint.pos = pos;
        waypoint.@object = @object;
        waypoint.number = number + 1;
        waypoint.system = system;
        return true;
    }

    public static void Player_ReqBestPath(in Vector from, in Vector to, uint @object, uint system)
    {
        waypointObject = @object;
        BestPath request = new BestPath();
        request.id = (uint)reputation;
        request.waypoints.push_back(new BestPathWaypoint { position = from, @object = 0, system = systemID });
        request.waypoints.push_back(new BestPathWaypoint { position = to, @object = 0, system = system });
        Globals.g_pServer!.RequestBestPath(clientID, request);
    }

    public static uint Player_GetBestPathObject()
    {
        return waypointObject;
    }

    public static MissionObjectives? Player_GetObjectives()
    {
        if (missionObjectives.empty())
        {
            return null;
        }
        return missionObjectives.begin().Value.second;
    }

    public static int Player_GetObjectiveCount()
    {
        MissionObjectives? objectives = Player_GetObjectives();
        return objectives != null ? objectives.objectives.size() : 0;
    }

    public static MissionObjective? Player_GetObjective(int index)
    {
        MissionObjectives? objectives = Player_GetObjectives();
        if (objectives != null && index >= 0 && index < objectives.objectives.size())
        {
            return objectives.objectives[index];
        }
        return null;
    }

    public static int Player_GetCurrentObjective()
    {
        int count = Player_GetObjectiveCount();
        for (int i = 0; i < count; i++)
        {
            if (Player_GetObjective(i)!.state != OBJECTIVE_DONE)
            {
                return i;
            }
        }
        return -1;
    }

    public static int Player_GetObjectiveHash(int index)
    {
        MissionObjective? objective = Player_GetObjective(index);
        if (objective == null)
        {
            return 0;
        }

        uint hash = objective.text.strid;
        for (FmtStr.Val? val = objective.text.vals; val != null; val = val.next)
        {
            hash = (hash << 1) | (hash >> 31);
            if (val.type != 'R' && val.type != 'N' && val.type != '!')
            {
                hash += val.value is uint bits ? bits : 0;
            }
        }
        return (int)hash;
    }

    public static bool Player_HasMissionText()
    {
        if (Player_GetObjectiveCount() == 0)
        {
            return false;
        }
        MissionObjectives? objectives = Player_GetObjectives();
        return objectives != null && objectives.text.strid != 0 && objectives.text.strid != 1;
    }

    public static uint Player_GetRankLevel()
    {
        return rankLevel;
    }

    public static void Player_SetRankLevel(uint level)
    {
        rankLevel = level;
    }

    public static void Player_ReqRankLevel()
    {
        rankLevel = unchecked((uint)-1);
        Globals.g_pServer!.RequestRankLevel(clientID);
    }

    public static void Player_ClearFormation()
    {
        formation.clear();
    }

    public static void Player_AddFormationShip(uint ship)
    {
        formation.push_back(ship);
    }

    public static int Player_GetFormationCount()
    {
        return formation.size();
    }

    public static uint Player_GetFormationShip(int index)
    {
        if (index >= 0 && index < formation.size())
        {
            return formation[index];
        }
        return 0;
    }
}

internal static partial class Player_cpp
{
    internal static StdMap<uint, byte> visited = new();
    internal static Vector position;
    internal static Matrix3 orientation;
    internal static PlayerWaypoint[] waypoints = Arrays.New<PlayerWaypoint>(99);
    internal static int waypointCount = 0;
    internal static uint waypointObject = 0;
    internal static StdList<CollisionGroupDesc> collisionGroups = new();
    internal static EquipDescList equipment = new();
    internal static int equipmentVersion = 0;
    internal static int collisionGroupsVersion = 0;
    internal static Costume baseCostume = new();
    internal static Costume commCostume = new();
    internal static uint systemID = 0;
    internal static uint baseID = 0;
    internal static uint locationID = 0;
    internal static uint voiceID = 0;
    internal static int cash = 0;
    internal static int reputation = -1;
    internal static uint shipArch = 0;
    internal static float hullStatus = 0.0f;
    internal static uint numKills = 0;
    internal static uint numMissionSuccesses = 0;
    internal static uint numMissionFailures = 0;
    internal static uint rankLevel = 0;
    internal static StdVector<uint> formation = new();
    internal static uint objectiveBase = 0;
    internal static uint objectiveSystem = 0;
    internal static bool objectiveSearched = false;
    internal static Watcher<IObjRW> objectiveSolar = new();

    internal static void FindObjectiveSolar()
    {
        objectiveSearched = true;
        for (GameObject? @object = ObjDB_First((int)OBJDB_SOLAR); @object != null; @object = @object.next)
        {
            if (CSolar.cast(@object)!.@base == objectiveBase)
            {
                objectiveSolar.CopyFrom(@object);
                return;
            }
        }
    }

    internal static IObjRW? GetBaseSolar(uint @base)
    {
        if (objectiveBase != @base)
        {
            objectiveBase = @base;
            objectiveSystem = 0;
            objectiveSolar.CopyFrom((IObjRW?)null);
            objectiveSearched = false;
            Universe.IBase? info = Universe.get_base(@base);
            if (info != null)
            {
                objectiveSystem = info.get_system();
                if (objectiveSystem == systemID)
                {
                    FindObjectiveSolar();
                }
            }
        }
        if (objectiveSystem == systemID && !objectiveSearched)
        {
            FindObjectiveSolar();
        }
        return objectiveSolar.get();
    }

    internal static void VisitSystem(uint system)
    {
        Universe.ISystem? info = Universe.get_system(system);
        if (info != null)
        {
            byte flags = info.get_visit();
            if ((flags & (VISITED_SEEN | VISITED_NEVER)) == 0)
            {
                Player_SetVisitedState(system, (byte)(flags | VISITED_SEEN), true);
            }
        }
    }
}
