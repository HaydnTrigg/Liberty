
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ZonePopulation_cpp;

public partial class ZonePopulation
{
    public ZonePopulation()
    {
        density = 0;
        repop_time = 10.0f;
        active = false;
        populated = false;
        tradelane_attack = 0.0f;
        unknown1C = 3.0f;
        unknown30 = -1.0f;
        population_additive = true;
        max_battle_size = 0;
        relief_time = 15.0f;
        system = null;
    }

    public bool read(INI_Reader ini, SystemInfo? system, SystemZone? zone)
    {
        this.system = system;

        if (ini.is_value("encounter"))
        {
            uint id = CreateID(ini.get_value_string(0));
            int difficulty = FloatToInt(ini.get_value_float(1));
            float weight = ini.get_value_float(2);

            Encounter encounter = new();
            system.get_zone_encounter(id, encounter);
            encounter.zone = zone.zone;
            encounter.set_difficulty(difficulty);

            if (encounter.factions.size() == 0)
            {
                weighted_vector<uint> factions = new();
                INI_Reader.State state = new();
                for (;;)
                {
                    ini.get_state(state);
                    if (!ini.read_value())
                    {
                        break;
                    }
                    if (!ini.is_value("faction"))
                    {
                        ini.set_state(state);
                        break;
                    }

                    uint group = 0;
                    Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(0));
                    factions.push_back(new StdPair<uint, float>(group, ini.get_value_float(1)));
                }
                encounter.factions.CopyFrom(factions);
            }

            encounters.push_back(new StdPair<Encounter, float>(encounter, weight));
        }
        else if (ini.is_value("density_restriction"))
        {
            EncounterDensity restriction = new();
            restriction.most = ini.get_value_int(0);
            restriction.ship_class = ini.get_value_string(1);
            density_restrictions.push_back(restriction);
        }
        else if (ini.is_value("population_additive"))
        {
            population_additive = ini.get_value_bool(0);
        }
        else if (ini.is_value("tradelane_attack"))
        {
            tradelane_attack = (float)(ini.get_value_float(0) * 0.01);
        }
        else if (ini.is_value("max_battle_size"))
        {
            max_battle_size = ini.get_value_int(0);
        }
        else if (ini.is_value("relief_time"))
        {
            relief_time = ini.get_value_float(0);
            if (relief_time < 0.0f)
            {
                relief_time = 0.0f;
            }
        }
        else
        {
            return false;
        }

        populated = true;
        return true;
    }

    public int spawn(SpawnLocation spawn, float time, float scale, uint density)
    {
        int spawned = 0;
        StdVector<StdPair<Encounter, float>>.Iterator it = encounters.begin();
        while (it != encounters.end())
        {
            if (it.Value.first.update(time))
            {
                bool forced = true;
                spawned += it.Value.first.spawn(spawn, ref forced, density_restrictions);
                ++it;
            }
            else
            {
                it = encounters.erase(it);
                if (encounters.size() == 0)
                {
                    active = false;
                }
            }
        }

        int picked = 0;
        if (check_spawn(spawn.transform, scale, density))
        {
            weighted_vector<int> choices = new();
            choices.reserve(encounters.size());
            int index = 0;
            for (it = encounters.begin(); it != encounters.end(); ++it, ++index)
            {
                choices.push_back(new StdPair<int, float>(index, it.Value.second));
            }

            StdVector<StdPair<int, float>>.Iterator choice;
            while ((choice = choices.Pick()) != choices.end() && picked == 0)
            {
                bool forced = false;
                picked = encounters[choice.Value.first].first.spawn(spawn, ref forced, density_restrictions);
                choices.erase(choice);
            }
        }

        return picked + spawned;
    }

    public bool check_spawn(in Transform position, float scale, uint density)
    {
        g_spawn_chance = -0.01f;

        uint most = density == unchecked((uint)-1) ? this.density : density;
        int count = CountShipsInView(system, position, Pub.SinglePlayer() ? g_density_range : g_density_range_mp,
            g_density_range2, default);
        if ((uint)count >= most)
        {
            return false;
        }

        float chance = ((float)most * scale - (float)count) * 0.33333334f /
            (repop_time / scale * 0.33333334f);
        chance = chance > 0.0f ? chance : 0.0f;
        chance = chance < 1.0f ? chance : 1.0f;

        g_spawn_chance = chance;
        return RandomChance(chance);
    }

    public int spawn_ships(SpawnLocation spawn, float time, uint most)
    {
        int spawned = 0;
        StdVector<StdPair<Encounter, float>>.Iterator it = encounters.begin();
        while (it != encounters.end())
        {
            if (it.Value.first.update(time))
            {
                bool forced = true;
                spawned += it.Value.first.spawn(spawn, ref forced, density_restrictions);
                ++it;
            }
            else
            {
                it = encounters.erase(it);
                if (encounters.size() == 0)
                {
                    active = false;
                }
            }
        }

        int picked = 0;
        weighted_vector<uint> choices = new();
        choices.reserve(encounters.size());
        uint index = 0;
        for (it = encounters.begin(); it != encounters.end(); ++it, ++index)
        {
            choices.push_back(new StdPair<uint, float>(index, it.Value.second));
        }

        StdVector<StdPair<uint, float>>.Iterator choice;
        while ((choice = choices.Pick()) != choices.end() && (uint)(picked + spawned) < most)
        {
            Encounter encounter = encounters[(int)choice.Value.first].first;
            encounter.update(time);

            bool forced = false;
            int ships = encounter.spawn(spawn, ref forced, density_restrictions);
            if (ships != 0)
            {
                picked += ships;
            }
            else
            {
                choices.erase(choice);
            }
        }

        return picked + spawned;
    }

    public uint get_density()
    {
        return density;
    }

    public bool update_encounters()
    {
        for (StdVector<StdPair<Encounter, float>>.Iterator it = encounters.begin(); it != encounters.end(); ++it)
        {
            if (!it.Value.first.update(0.0f))
            {
                active = false;
                return false;
            }
        }

        active = true;
        return true;
    }
}

internal static partial class ZonePopulation_cpp
{
}
