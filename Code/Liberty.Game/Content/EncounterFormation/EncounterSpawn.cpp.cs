
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.EncounterSpawn_cpp;

public partial class Encounter
{
    public void update_factions(EncounterFormation formation)
    {
        formation.factions.Clear();

        VectorSet<uint> class_factions = new();
        VectorSet<uint> both;
        VectorSet<uint> archs = new();
        bool have_arch = false;
        bool have_class = false;

        foreach (FormationShip ship in formation.ships)
        {
            if (ship.npc_ship_arch.id != 0)
            {
                have_arch = true;
                archs.Add(ship.npc_ship_arch.id);
            }
            else
            {
                VectorSet<uint> factions = new();
                GetFactionsWithClasses(ship.classes, factions);
                if (!have_class)
                {
                    class_factions = factions;
                    have_class = true;
                }
                else
                {
                    class_factions = Intersection(class_factions, factions);
                }
            }
        }

        if (have_arch)
        {
            VectorSet<uint> arch_factions = new();
            GetFactionsWithShips(archs, arch_factions);
            both = have_class ? Intersection(class_factions, arch_factions) : arch_factions;
        }
        else
        {
            both = class_factions;
        }

        if (both.Count == 0)
        {
            return;
        }

        SelectWeights(formation.factions, this.factions, both);
    }

    public bool pick_faction(EncounterFormation formation)
    {
        if (formation.factions.Count == 0)
        {
            return false;
        }

        if (formation.feeling_type == 1)
        {
            weighted_vector<uint> choices = new();
            SelectFactions(choices, formation.factions, formation.feeling, formations[formation.target].faction);
            if (choices.Count == 0)
            {
                return false;
            }

            int choice = choices.Pick();
            if (choice != -1)
            {
                formation.faction = choices[choice].value;
                return true;
            }
        }
        else
        {
            int choice = formation.factions.Pick();
            if (choice != -1)
            {
                formation.faction = formation.factions[choice].value;
                return true;
            }
        }

        return false;
    }

    public void make_ships(EncounterFormation formation, List<NpcShipInfo> ships, SystemZone? zone, uint controller)
    {
        for (int index = 0; index < formation.ships.Count; index++)
        {
            FormationShip ship = formation.ships[index];
            NpcShipInfo info = new();
            info.controller = controller;

            MetaBehaviorParams behavior = new();
            info.behavior = behavior;
            info.level = ship.arch!.level;
            if (index == 0)
            {
                behavior.zone = new uint[] { zone!.zone };
                behavior.type = formation.behavior;
            }
            else
            {
                info.behavior = null;
            }

            info.despawn_time = (float)formation.longevity;
            info.despawn_timer = info.despawn_time + info.despawn_time;

            int count = (int)RandomRange(ship.lowest, ship.highest);
            for (int i = 0; i < count; i++)
            {
                ApplyNpcShipArch(info, ship.arch, null, ship.pilot.IsEmpty() ? null : ship.pilot);
                if (i > 0)
                {
                    info.behavior = null;
                }
                foreach (uint member in ship.make_class)
                {
                    info.members.AddUnique(member);
                }
                ships.Add(info.Clone());
            }

            info.Delete();
        }
    }

    private static readonly uint CLASS_FREIGHTER = CreateID("class_freighter");
    private static readonly uint CLASS_TRANSPORT = CreateID("class_transport");

    public void create_ships(SpawnLocation spawn, MetaBehaviorRoute placement, EncounterFormation formation, List<NpcShipInfo> ships)
    {
        SystemInfo? sys = GetSystemInfo(system);
        SystemZone? zone = sys!.find_zone(this.zone);

        make_ships(formation, ships, zone, spawn.controller);
        if (Pub.SinglePlayer() && spawn.nearby && ships.Count != 0)
        {
            ships[0].despawn_timer = 76.0f;
        }

        if (!ArriveEncounter(spawn, sys, zone, formation.creation_distance, formation.arrival, placement, formation.faction,
            ships))
        {
            foreach (NpcShipInfo info in ships)
            {
                info.Delete();
            }
            ships.Clear();
            return;
        }

        NameShips(ships, formation);
        SetNpcRoute(sys, placement, ships[0]);
        if (ships[0].behavior != null)
        {
            ((MetaBehaviorParams)ships[0].behavior).route.CopyFrom(placement);
            if (ships[0].behavior.type == 2)
            {
                weighted_vector<GoodCount> cargo = new();
                PickCargo(ships[0], cargo);
                if (cargo.Count != 0)
                {
                    for (int i = 1; i < ships.Count; i++)
                    {
                        NpcShipInfo escort = ships[i];
                        if (escort.members.Contains(CLASS_FREIGHTER) ||
                            escort.members.Contains(CLASS_TRANSPORT))
                        {
                            (GoodCount first, float weight) = cargo[0];
                            first.count = 1;
                            cargo[0] = (first, weight);
                            FitCargo(escort.ship_arch, cargo);
                            foreach ((GoodCount good, float _) in cargo)
                            {
                                escort.cargo.Add(good);
                            }
                        }
                    }
                }
            }
        }

        Vector start_position = ships[0].position;
        Matrix3 start_orientation = ships[0].orientation;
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

        if (!id.IsEmpty() && ships.Count > 1)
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
            formation.spawned.RemoveAll(ship => sys!.find_ship(ship) == null);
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

    public int spawn(SpawnLocation spawn, ref bool forced, List<EncounterDensity> density)
    {
        PlayerShip? ship = (PlayerShip?)spawn.@object;
        int count = 0;

        foreach (EncounterFormationRef @ref in permutations[permutation].value)
        {
            EncounterFormation formation = formations[@ref.formation];
            float attitude = 0.0f;
            Pub.Reputation.GetReputation(ship!.rep!.get_rep(), formation.faction, ref attitude);
            if (Pub.SinglePlayer() && attitude <= REP_HOSTILE && !GetHostileClamp())
            {
                continue;
            }

            PlayerFlags flags = FindPlayerByShip(ship.get_id())!.get_flags();
            if (flags.HasFlag(PlayerFlags.NoHostileFormations) && attitude <= REP_HOSTILE)
            {
                continue;
            }
            if (flags.HasFlag(PlayerFlags.NoOtherFormations) && attitude > REP_HOSTILE)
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

            if (@ref.forced == forced && (formation.allow_simultaneous || formation.spawned.Count == 0) &&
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
                        formation_ship.arch = FindNpcShipArch(formation_ship.npc_ship_arch.id, ContentModule.Current.g_npc_ship_archs);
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
                        List<NpcShipInfo> ships = new();
                        List<NpcShip?> created = new();
                        MetaBehaviorRoute placement = new();

                        create_ships(spawn, placement, formation, ships);
                        if (ships.Count != 0)
                        {
                            SystemInfo? sys = GetSystemInfo(system);
                            if (placement.type == 2)
                            {
                                sys!.create_ships(ships, placement.home, created);
                            }
                            else
                            {
                                sys!.create_ships(ships, 0, created);
                                if (spawn.nearby)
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
                                formation.spawned.Add(npc.get_id());
                            }
                        }
                        count = ships.Count;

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

    public bool check_density(in Transform position, List<EncounterDensity> density, EncounterFormation formation)
    {
        foreach (EncounterDensity restriction in density)
        {
            uint ship_class = restriction.ship_class.id;
            int count = 0;

            foreach (FormationShip ship in formation.ships)
            {
                if (ship.classes.Contains(ship_class) || ship.make_class.Contains(ship_class))
                {
                    count++;
                }
                else if (ship.npc_ship_arch.id != 0)
                {
                    NpcShipArch? arch = FindNpcShipArch(ship.npc_ship_arch.id, ContentModule.Current.g_npc_ship_archs);
                    if (arch!.npc_class.Contains(ship_class))
                    {
                        count++;
                    }
                }
            }

            int near_count = CountShipsInView(GetSystemInfo(system), position, DENSITY_RANGE, DENSITY_VIEW_RANGE,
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
        foreach ((uint value, float weight) entry in weights)
        {
            if (keys.Contains(entry.value))
            {
                @out.Add(entry);
            }
        }
    }

    internal static void SelectFactions(weighted_vector<uint> @out, weighted_vector<uint> factions, int feeling, uint other)
    {
        @out.Clear();
        foreach ((uint value, float weight) entry in factions)
        {
            bool match = feeling == 8 ? entry.value == other : (GetAttitude(entry.value, other) & (Attitude)feeling) != 0;
            if (match)
            {
                @out.Add(entry);
            }
        }
    }

    internal static void NameShips(List<NpcShipInfo> ships, EncounterFormation formation)
    {
        NpcNameInfo name = new(ships[0].behavior != null ? (uint)ships[0].behavior.type : 0, ships.Count, 0, 0, 0);

        for (int index = 0; index < ships.Count; index++)
        {
            NpcShipInfo ship = ships[index];
            name.level = ship.level;
            name.ship_arch = ship.get_ship_arch();

            NpcRepInfo rep = new();
            PickNpcGender(formation.faction, rep);
            if (CreateNpcName(formation.faction, name, rep, true))
            {
                PickNpcLooks(formation.faction, rep.gender, ship);
                ship.rep.release();
                CreateNpcRep(rep, ref ship.rep.@object);
            }
            if (index == 0)
            {
                int first_name = (int)name.first_name;
                GetFirstName(rep.name, ref first_name);
                name.first_name = (uint)first_name;
                int last_name = (int)name.last_name;
                GetLastName(rep.name, ref last_name);
                name.last_name = (uint)last_name;
            }
            name.number++;
        }
    }
}
