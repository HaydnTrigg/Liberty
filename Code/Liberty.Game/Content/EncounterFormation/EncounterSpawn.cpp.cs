
namespace Liberty.Game.Content;
using static Liberty.Game.Content.EncounterSpawn_cpp;

public partial class Encounter
{
    public bool update_factions(EncounterFormation formation)
    {
        formation.factions.clear();

        VectorSet<uint> class_factions = new();
        VectorSet<uint> both = new();
        VectorSet<uint> archs = new();
        bool have_arch = false;
        bool have_class = false;

        foreach (FormationShip ship in formation.ships)
        {
            if (ship.npc_ship_arch.id != 0)
            {
                have_arch = true;
                archs.push_back(ship.npc_ship_arch.id);
            }
            else
            {
                VectorSet<uint> factions = new();
                GetFactionsWithClasses(ship.classes, factions);
                if (!have_class)
                {
                    class_factions.CopyFrom(factions);
                    have_class = true;
                }
                else
                {
                    class_factions.CopyFrom(Intersection(class_factions, factions));
                }
            }
        }

        if (have_arch)
        {
            VectorSet<uint> arch_factions = new();
            GetFactionsWithShips(archs, arch_factions);
            both.CopyFrom(have_class ? Intersection(class_factions, arch_factions) : arch_factions);
        }
        else
        {
            both.CopyFrom(class_factions);
        }

        if (both.empty())
        {
            return false;
        }

        formation.factions.reserve(this.factions.size() < both.size() ? this.factions.size() : both.size());
        SelectWeights(formation.factions, this.factions, both);
        return !formation.factions.empty();
    }

    public bool pick_faction(EncounterFormation formation)
    {
        if (formation.factions.empty())
        {
            return false;
        }

        if (formation.feeling_type == 1)
        {
            weighted_vector<uint> choices = new();
            SelectFactions(choices, formation.factions, formation.feeling, formations[formation.target].faction);
            if (choices.empty())
            {
                return false;
            }

            StdVector<StdPair<uint, float>>.Iterator choice = choices.Pick();
            if (choice != choices.end())
            {
                formation.faction = choice.Value.first;
                return true;
            }
        }
        else
        {
            StdVector<StdPair<uint, float>>.Iterator choice = formation.factions.Pick();
            if (choice != formation.factions.end())
            {
                formation.faction = choice.Value.first;
                return true;
            }
        }

        return false;
    }

    public void make_ships(EncounterFormation formation, StdList<NpcShipInfo> ships, SystemZone? zone, uint controller)
    {
        int index = 0;
        for (StdVector<FormationShip>.Iterator ship = formation.ships.begin(); ship != formation.ships.end();
            ++ship, ++index)
        {
            NpcShipInfo info = new();
            info.controller = controller;

            MetaBehaviorParams behavior = new();
            info.behavior.Assign(behavior);
            ((IRefCounted)behavior).Release();
            info.level = ship.Value.arch!.level;
            if (index == 0)
            {
                behavior.zone = new uint[] { zone!.zone };
                behavior.type = formation.behavior;
            }
            else
            {
                info.behavior.free();
            }

            info.despawn_time = (float)formation.longevity;
            info.despawn_timer = info.despawn_time + info.despawn_time;

            int count = (int)RandomRange(ship.Value.lowest, ship.Value.highest);
            for (int i = 0; i < count; i++)
            {
                ref ID_String pilot = ref (ship.Value.pilot.IsEmpty()
                    ? ref global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>()
                    : ref ship.Value.pilot);
                ApplyNpcShipArch(info, ship.Value.arch, in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>(),
                    in pilot);
                if (i > 0)
                {
                    info.behavior.free();
                }
                foreach (uint member in ship.Value.make_class)
                {
                    info.members.insert(member);
                }
                ships.push_back(info.Clone());
            }

            info.Delete();
        }
    }

    private static uint create_ships_CLASS_FREIGHTER;
    private static bool create_ships_CLASS_FREIGHTER_guard;

    private static uint create_ships_CLASS_TRANSPORT;
    private static bool create_ships_CLASS_TRANSPORT_guard;

    public void create_ships(SpawnLocation spawn, MetaBehaviorRoute placement, EncounterFormation formation, StdList<NpcShipInfo> ships)
    {
        SystemInfo? sys = GetSystemInfo(system);
        SystemZone? zone = sys!.find_zone(this.zone);

        make_ships(formation, ships, zone, spawn.controller);
        if (Pub.SinglePlayer() && spawn.flag && !ships.empty())
        {
            ships.front().despawn_timer = 76.0f;
        }

        if (!ArriveEncounter(spawn, sys, zone, formation.creation_distance, formation.arrival, placement, formation.faction,
            ships))
        {
            foreach (NpcShipInfo info in ships)
            {
                info.Delete();
            }
            ships.clear();
            return;
        }

        NameShips(ships, formation);
        SetNpcRoute(sys, placement, ships.front());
        if (ships.front().behavior.IsTrue())
        {
            ((MetaBehaviorParams)ships.front().behavior.ptr!).route.CopyFrom(placement);
            if (ships.front().behavior.ptr!.type == 2)
            {
                if (!create_ships_CLASS_FREIGHTER_guard)
                {
                    create_ships_CLASS_FREIGHTER = CreateID("class_freighter");
                    create_ships_CLASS_FREIGHTER_guard = true;
                }
                if (!create_ships_CLASS_TRANSPORT_guard)
                {
                    create_ships_CLASS_TRANSPORT = CreateID("class_transport");
                    create_ships_CLASS_TRANSPORT_guard = true;
                }

                weighted_vector<StdPair<uint, uint>> cargo = new();
                PickCargo(sys, ships.front(), cargo);
                if (!cargo.empty())
                {
                    for (StdList<NpcShipInfo>.Iterator it = Std.next(ships.begin()); it != ships.end(); ++it)
                    {
                        if (it.Value.members.contains(create_ships_CLASS_FREIGHTER) ||
                            it.Value.members.contains(create_ships_CLASS_TRANSPORT))
                        {
                            cargo.begin().Value.first.second = 1;
                            FitCargo(it.Value.ship_arch, cargo);
                            foreach (StdPair<StdPair<uint, uint>, float> good in cargo)
                            {
                                it.Value.cargo.push_back(good.first);
                            }
                        }
                    }
                }
            }
        }

        Vector start_position = ships.front().position;
        Matrix3 start_orientation = ships.front().orientation;
        Transform start = new(start_orientation, start_position);
        ID_String id = new();
        if (!formation.formation_by_class.IsEmpty())
        {
            FindFactionProps(formation.faction)!.get_formation(formation.formation_by_class.id, ref id.id);
        }
        else if (!formation.formation.IsEmpty())
        {
            id = formation.formation;
        }

        if (!id.IsEmpty() && ships.size() > 1)
        {
            FormUpShips(ships, FindFormation(id.id), start);
        }

        foreach (NpcShipInfo info in ships)
        {
            AddEncounterShip((PlayerShip?)spawn.@object, info);
        }
    }

    public bool update(float time)
    {
        bool first = last_time == -1.0f;
        bool reroll = first || time - last_time >= period;

        SystemInfo? sys = GetSystemInfo(system);

        if (first)
        {
            foreach (EncounterFormation formation in formations)
            {
                update_factions(formation);
            }
        }

        bool repicks(EncounterFormation formation)
        {
            switch (formation.reroll)
            {
                case 0:
                    return first;
                case 1:
                    return reroll;
                case 2:
                    return true;
            }
            return false;
        }

        foreach (EncounterFormation formation in formations)
        {
            StdVector<uint>.Iterator it = formation.spawned.begin();
            while (it != formation.spawned.end())
            {
                if (sys!.find_ship(it.Value) == null)
                {
                    it = formation.spawned.erase(it);
                }
                else
                {
                    ++it;
                }
            }
            if (reroll)
            {
                formation.created = 0;
            }
            if (formation.feeling_type != 1 && repicks(formation) && !pick_faction(formation))
            {
                return false;
            }
        }

        foreach (EncounterFormation formation in formations)
        {
            if (formation.feeling_type == 1 && repicks(formation) && !pick_faction(formation))
            {
                return false;
            }
        }

        if (reroll)
        {
            permutation = permutations.Pick();
        }
        last_time = time;
        return true;
    }

    public int spawn(SpawnLocation spawn, ref bool forced, StdList<EncounterDensity> density)
    {
        PlayerShip? ship = (PlayerShip?)spawn.@object;
        int count = 0;

        foreach (EncounterFormationRef @ref in permutation.Value.first)
        {
            EncounterFormation formation = formations[@ref.formation];
            float attitude = 0.0f;
            Pub.Reputation.GetReputation(ship!.rep!.get_rep(), formation.faction, ref attitude);
            if (Pub.SinglePlayer() && attitude <= REP_HOSTILE && !GetHostileClamp())
            {
                continue;
            }

            uint flags = FindPlayerByShip(ship.get_id())!.get_flags();
            if ((flags & 1) != 0 && attitude <= REP_HOSTILE)
            {
                continue;
            }
            if ((flags & 2) != 0 && attitude > REP_HOSTILE)
            {
                continue;
            }

            if (ship.is_in_combat())
            {
                SystemZone? zone_info = GetSystemInfo(system)!.find_zone(zone);
                if ((uint)ship.get_threat_count() >=
                    (uint)zone_info!.population.max_battle_size)
                {
                    continue;
                }
            }
            else
            {
                double peace_time = ship.get_peace_time();
                float peace = peace_time == -1.0 ? -1.0f : (float)(Globals.GetGameTime() - peace_time);
                if (peace > 0.0f)
                {
                    if (peace < GetSystemInfo(system)!.find_zone(zone)!.population.relief_time)
                    {
                        continue;
                    }
                }
                else if (peace_time != -1.0)
                {
                    continue;
                }
            }

            if (@ref.forced == forced && (formation.allow_simultaneous || formation.spawned.empty()) &&
                (formation.times_to_create == -1 || formation.created < formation.times_to_create) &&
                formation.faction != unchecked((uint)-1))
            {
                bool found = false;
                foreach (FormationShip formation_ship in formation.ships)
                {
                    if (formation_ship.npc_ship_arch.id == 0)
                    {
                        formation_ship.arch = PickNpcShipArch(formation.faction, formation_ship.classes, -1);
                    }
                    else
                    {
                        formation_ship.arch = FindNpcShipArch(formation_ship.npc_ship_arch.id, g_npc_ship_archs);
                    }
                    found = formation_ship.arch != null;
                    if (!found)
                    {
                        break;
                    }
                }

                if (found)
                {
                    formation.created++;
                    if (forced || check_density(spawn.transform, density, formation))
                    {
                        StdList<NpcShipInfo> ships = new();
                        StdList<NpcShip?> created = new();
                        MetaBehaviorRoute placement = new();

                        create_ships(spawn, placement, formation, ships);
                        if (!ships.empty())
                        {
                            SystemInfo? sys = GetSystemInfo(system);
                            if (placement.type == 2)
                            {
                                sys!.create_ships(ships, placement.home, created);
                            }
                            else
                            {
                                sys!.create_ships(ships, 0, created);
                                if (spawn.flag)
                                {
                                    GcsPhantomHandler handler = (GcsPhantomHandler)GetGcsHandler(0)!;
                                    foreach (NpcShip? npc in created)
                                    {
                                        handler.add(npc!.get_id(), ALL_OBJECTS, 30);
                                    }
                                }
                            }

                            foreach (NpcShip? npc in created)
                            {
                                npc!.encounter = nickname;
                                formation.spawned.push_back(npc.get_id());
                            }
                        }
                        count = ships.size();

                        foreach (NpcShipInfo info in ships)
                        {
                            info.Delete();
                        }
                    }
                }
            }

            if (count != 0 && !forced)
            {
                break;
            }
        }

        return count;
    }

    public bool check_density(in Transform position, StdList<EncounterDensity> density, EncounterFormation formation)
    {
        foreach (EncounterDensity restriction in density)
        {
            uint ship_class = restriction.ship_class.id;
            int count = 0;

            foreach (FormationShip ship in formation.ships)
            {
                if (ship.classes.contains(ship_class) || ship.make_class.contains(ship_class))
                {
                    count++;
                }
                else if (ship.npc_ship_arch.id != 0)
                {
                    NpcShipArch? arch = FindNpcShipArch(ship.npc_ship_arch.id, g_npc_ship_archs);
                    if (arch!.npc_class.contains(ship_class))
                    {
                        count++;
                    }
                }
            }

            int near_count = CountShipsInView(GetSystemInfo(system), position, g_density_range, g_density_range2,
                new global::System.ReadOnlySpan<uint>(in ship_class));
            if (count >= 1 && near_count + count > restriction.most)
            {
                return false;
            }
        }

        return true;
    }
}

internal static partial class EncounterSpawn_cpp
{
    internal static void SelectWeights(weighted_vector<uint> @out, weighted_vector<uint> weights, VectorSet<uint> keys)
    {
        foreach (StdPair<uint, float> entry in weights)
        {
            if (keys.contains(entry.first))
            {
                @out.push_back(entry);
            }
        }
    }

    internal static void SelectFactions(weighted_vector<uint> @out, weighted_vector<uint> factions, int feeling, uint other)
    {
        @out.clear();
        foreach (StdPair<uint, float> entry in factions)
        {
            bool match = feeling == 8 ? entry.first == other : (GetAttitude(entry.first, other) & feeling) != 0;
            if (match)
            {
                @out.push_back(entry);
            }
        }
    }

    internal static void NameShips(StdList<NpcShipInfo> ships, EncounterFormation formation)
    {
        StdList<NpcShipInfo>.Iterator it = ships.begin();
        NpcNameInfo name = new(it.Value.behavior.IsTrue() ? (uint)it.Value.behavior.ptr!.type : 0, ships.size(), 0, 0, 0);

        for (; it != ships.end(); ++it)
        {
            name.level = it.Value.level;
            name.ship_arch = it.Value.get_ship_arch();

            NpcRepInfo rep = new();
            PickNpcGender(formation.faction, rep);
            if (CreateNpcName(formation.faction, name, rep, true))
            {
                PickNpcLooks(formation.faction, rep.gender, it.Value);
                CreateNpcRep(rep, ref it.Value.rep.Out());
            }
            if (it == ships.begin())
            {
                int first_name = (int)name.first_name;
                GetFirstName(rep.name, rep.call_sign, ref first_name);
                name.first_name = (uint)first_name;
                int last_name = (int)name.last_name;
                GetLastName(rep.name, rep.call_sign, ref last_name);
                name.last_name = (uint)last_name;
            }
            name.number++;
        }
    }
}
