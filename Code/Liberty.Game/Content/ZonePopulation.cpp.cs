
namespace Liberty.Game.Content;

public partial class ZonePopulation
{
    public ZonePopulation()
    {
        density = 0;
        repop_time = 10.0f;
        populated = false;
        tradelane_attack = 0.0f;
        population_additive = true;
        max_battle_size = 0;
        relief_time = 15.0f;
        system = null;
    }

    public void read(INI_Reader ini, SystemInfo? system, SystemZone? zone)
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

            if (encounter.factions.Count == 0)
            {
                weighted_vector<uint> factions = [];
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
                    factions.Add((group, ini.get_value_float(1)));
                }
                encounter.factions.CopyFrom(factions);
            }

            encounters.Add((encounter, weight));
        }
        else if (ini.is_value("density_restriction"))
        {
            EncounterDensity restriction = new();
            restriction.most = ini.get_value_int(0);
            restriction.ship_class = ini.get_value_string(1);
            density_restrictions.Add(restriction);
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
            return;
        }

        populated = true;
    }

    public int spawn(SpawnLocation spawn, float time, float scale, uint density)
    {
        int spawned = UpdateEncounters(spawn, time);

        int picked = 0;
        if (check_spawn(spawn.transform, scale, density))
        {
            weighted_vector<int> choices = [];
            for (int index = 0; index < encounters.Count; index++)
            {
                choices.Add((index, encounters[index].weight));
            }

            int choice;
            while ((choice = choices.Pick()) != -1 && picked == 0)
            {
                bool forced = false;
                picked = encounters[choices[choice].value].value.spawn(spawn, ref forced, density_restrictions);
                choices.RemoveAt(choice);
            }
        }

        return picked + spawned;
    }

    public bool check_spawn(in Transform position, float scale, uint density)
    {
        uint most = density == unchecked((uint)-1) ? this.density : density;
        int count = CountShipsInView(system, position, Pub.SinglePlayer() ? DENSITY_RANGE : DENSITY_RANGE_MP,
            DENSITY_VIEW_RANGE, default);
        if ((uint)count >= most)
        {
            return false;
        }

        float chance = ((float)most * scale - (float)count) * 0.33333334f /
            (repop_time / scale * 0.33333334f);
        chance = chance > 0.0f ? chance : 0.0f;
        chance = chance < 1.0f ? chance : 1.0f;

        return RandomChance(chance);
    }

    public int spawn_ships(SpawnLocation spawn, float time, uint most)
    {
        int spawned = UpdateEncounters(spawn, time);

        int picked = 0;
        weighted_vector<uint> choices = [];
        for (int index = 0; index < encounters.Count; index++)
        {
            choices.Add(((uint)index, encounters[index].weight));
        }

        int choice;
        while ((choice = choices.Pick()) != -1 && (uint)(picked + spawned) < most)
        {
            Encounter encounter = encounters[(int)choices[choice].value].value;
            encounter.update(time);

            bool forced = false;
            int ships = encounter.spawn(spawn, ref forced, density_restrictions);
            if (ships != 0)
            {
                picked += ships;
            }
            else
            {
                choices.RemoveAt(choice);
            }
        }

        return picked + spawned;
    }

    private int UpdateEncounters(SpawnLocation spawn, float time)
    {
        int spawned = 0;
        for (int index = 0; index < encounters.Count;)
        {
            Encounter encounter = encounters[index].value;
            if (encounter.update(time))
            {
                bool forced = true;
                spawned += encounter.spawn(spawn, ref forced, density_restrictions);
                ++index;
            }
            else
            {
                encounters.RemoveAt(index);
            }
        }
        return spawned;
    }

    public uint get_density()
    {
        return density;
    }

    public void update_encounters()
    {
        foreach ((Encounter encounter, float _) in encounters)
        {
            if (!encounter.update(0.0f))
            {
                return;
            }
        }
    }
}
