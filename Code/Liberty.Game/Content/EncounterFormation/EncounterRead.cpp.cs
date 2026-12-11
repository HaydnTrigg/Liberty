
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public partial class Encounter
{
    public Encounter()
    {
        system = 0;
        zone = 0;
        period = 0.0f;
        last_time = -1.0f;
        difficulty = -1;
    }

    public Encounter(INI_Reader ini, uint system)
    {
        this.system = system;
        zone = 0;
        period = 0.0f;
        last_time = -1.0f;
        difficulty = -1;
        permutation = -1;
        read(ini);
    }

    public void set_difficulty(int level)
    {
        if (difficulty != -1)
        {
            return;
        }

        difficulty = level;
        foreach (EncounterFormation formation in formations)
        {
            foreach (FormationShip ship in formation.ships)
            {
                if (ship.classes.Count != 0)
                {
                    int ship_difficulty = ship.difficulty + difficulty;
                    string name = $"diff{(ship_difficulty < 1 ? 1 : ship_difficulty)}";
                    ship.classes.AddUnique(CreateID(name));
                }
            }
        }
    }

    public void read(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (ini.is_header("EncounterFormation"))
            {
                formations.Add(new EncounterFormation(ini));
            }
            else if (ini.is_header("Creation"))
            {
                read_creation(ini);
            }
        }

        if (permutations.Count == 0)
        {
            List<EncounterFormationRef> all = new();
            for (uint i = 0; i < (uint)formations.Count; i++)
            {
                EncounterFormationRef entry = default;
                entry.formation = (int)i;
                entry.forced = false;
                all.Add(entry);
            }
            permutations.Add((all, 1.0f));
        }
    }

    public void read_creation(INI_Reader ini)
    {
        List<EncounterFormationRef> list = new();
        EncounterFormationRef entry = default;

        while (ini.read_value())
        {
            list.Clear();
            if (!ini.is_value("permutation"))
            {
                continue;
            }

            string text = ini.get_value_string(0)!;
            int length = text.Length;
            int i = 0;

            while (i < length && text[i] == ' ')
            {
                i++;
            }
            entry.forced = false;
            entry.formation = DoubleToInt(ParseNumber(text.Substring(i)));
            list.Add(entry);
            while (i < length && text[i] >= '0' && text[i] <= '9')
            {
                i++;
            }
            while (i < length)
            {
                while (i < length && (text[i] == ' ' || text[i] == '+'))
                {
                    i++;
                }
                if (i == length)
                {
                    break;
                }
                if (text[i] == '*')
                {
                    CollectionsMarshal.AsSpan(list)[^1].forced = true;
                    i++;
                    continue;
                }
                if (text[i] < '0' || text[i] > '9')
                {
                    i++;
                    continue;
                }
                entry.formation = DoubleToInt(ParseNumber(text.Substring(i)));
                entry.forced = false;
                list.Add(entry);
                while (i < length && text[i] >= '0' && text[i] <= '9')
                {
                    i++;
                }
            }

            float weight = (float)ini.get_value_int(1);
            permutations.Add((new List<EncounterFormationRef>(list), weight));
            if (!ini.is_value_empty(2))
            {
                period = (float)ini.get_value_int(2);
            }
        }
    }
}

public partial class EncounterFormation
{
    public EncounterFormation(INI_Reader ini)
    {
        feeling_type = 0;
        reroll = 2;
        feeling = 7;
        target = -1;
        faction = unchecked((uint)-1);
        behavior = 0;
        creation_distance = 1500.0;
        times_to_create = -1;
        allow_simultaneous = true;
        created = 0;
        longevity = 24;
        Array.Fill(arrival, true);
        read(ini);
    }

    public void read_feeling(INI_Reader ini)
    {
        target = -1;
        if (ini.is_value("group_reroll_frequency"))
        {
            string? value = ini.get_value_string(0);
            if (value == null)
            {
                reroll = 2;
            }
            else if (string.CompareOrdinal(value, "synch") == 0)
            {
                reroll = 1;
            }
            else if (string.CompareOrdinal(value, "every") == 0)
            {
                reroll = 2;
            }
            else if (string.CompareOrdinal(value, "once") == 0)
            {
                reroll = 0;
            }
        }
        else if (ini.is_value("feeling_to_formation"))
        {
            feeling_type = 1;

            string? value = ini.get_value_string(0);
            if (value == null)
            {
                value = "";
            }
            if (string.CompareOrdinal(value, "friendly") == 0)
            {
                feeling = 1;
            }
            else if (string.CompareOrdinal(value, "hostile") == 0)
            {
                feeling = 4;
            }
            else if (string.CompareOrdinal(value, "same") == 0)
            {
                feeling = 8;
            }
            else if (string.CompareOrdinal(value, "any") == 0)
            {
                feeling = 7;
            }
            reroll = 2;
            target = ini.get_value_int(1);
        }
    }

    public void read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("ship_by_class"))
            {
                FormationShip ship = new();
                ship.lowest = ini.get_value_int(0);
                ship.highest = ini.get_value_int(1);
                ship.classes.AddUnique(CreateID(ini.get_value_string(2)));
                if (!ini.is_value_empty(3))
                {
                    ship.difficulty = ini.get_value_int(3);
                }
                ships.Add(ship);
            }
            else if (ini.is_value("ship_by_npc_arch"))
            {
                FormationShip ship = new();
                ship.lowest = ini.get_value_int(0);
                ship.highest = ini.get_value_int(1);
                ship.npc_ship_arch = ini.get_value_string(2);
                ships.Add(ship);
            }
            else if (ini.is_value("make_class"))
            {
                if (ships.Count != 0)
                {
                    FormationShip ship = ships[^1];
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        ship.make_class.AddUnique(CreateID(ini.get_value_string(i)));
                    }
                }
            }
            else if (ini.is_value("pilot"))
            {
            }
            else if (ini.is_value("pilot_job"))
            {
                if (ships.Count != 0)
                {
                    ships[^1].pilot = ini.get_value_string();
                }
            }
            else if (ini.is_value("formation"))
            {
                if (formation.IsEmpty() && formation_by_class.IsEmpty())
                {
                    formation = ini.get_value_string();
                }
            }
            else if (ini.is_value("formation_by_class"))
            {
                if (formation_by_class.IsEmpty() && formation.IsEmpty())
                {
                    formation_by_class = ini.get_value_string();
                }
            }
            else if (ini.is_value("behavior"))
            {
                behavior = GetMetaBehaviorType(ini.get_value_string());
            }
            else if (ini.is_value("arrival"))
            {
                read_arrival(ini);
            }
            else if (ini.is_value("longevity"))
            {
                longevity = ini.get_value_int(0);
            }
            else if (ini.is_value("allow_simultaneous_creation"))
            {
                string? value = ini.get_value_string();
                if (value == null)
                {
                    value = "";
                }
                if (string.CompareOrdinal(value, "yes") == 0 || string.CompareOrdinal(value, "true") == 0)
                {
                    allow_simultaneous = true;
                }
                else if (string.CompareOrdinal(value, "no") == 0 || string.CompareOrdinal(value, "false") == 0)
                {
                    allow_simultaneous = false;
                }
            }
            else if (ini.is_value("zone_creation_distance"))
            {
                creation_distance = ini.get_value_int(0);
            }
            else if (ini.is_value("times_to_create"))
            {
                string? value = ini.get_value_string();
                if (value != null && string.CompareOrdinal(value, "infinite") == 0)
                {
                    times_to_create = -1;
                }
                else
                {
                    times_to_create = ini.get_value_int(0);
                }
            }
            else if ((ini.is_value("feeling_to_local") || ini.is_value("feeling_to_group") ||
                ini.is_value("feeling_to_formation") || ini.is_value("explicit_group")) && feeling_type == 0)
            {
                read_feeling(ini);
            }
        }
    }

    public void read_arrival(INI_Reader ini)
    {
        Array.Fill(arrival, false);

        for (uint i = 0; !ini.is_value_empty(i); i++)
        {
            string value = ini.get_value_string(i)!;
            bool on = !value.StartsWith('-');
            string name = "";

            TStringCopy(ref name, 50, on ? value : value.Substring(1));
            if (string.Equals(name, "all", StringComparison.OrdinalIgnoreCase))
            {
                for (int method = 1; method <= 8; method++)
                {
                    arrival[method] = on;
                }
            }
            else if (string.Equals(name, "tradelane", StringComparison.OrdinalIgnoreCase))
            {
                arrival[1] = on;
            }
            else if (string.Equals(name, "object_all", StringComparison.OrdinalIgnoreCase))
            {
                arrival[3] = on;
                arrival[4] = on;
                arrival[5] = on;
                arrival[6] = on;
            }
            else if (string.Equals(name, "object_docking_ring", StringComparison.OrdinalIgnoreCase))
            {
                arrival[3] = on;
            }
            else if (string.Equals(name, "object_capital", StringComparison.OrdinalIgnoreCase))
            {
                arrival[6] = on;
            }
            else if (string.Equals(name, "object_jump_gate", StringComparison.OrdinalIgnoreCase))
            {
                arrival[4] = on;
            }
            else if (string.Equals(name, "object_station", StringComparison.OrdinalIgnoreCase))
            {
                arrival[5] = on;
            }
            else if (string.Equals(name, "cruise", StringComparison.OrdinalIgnoreCase))
            {
                arrival[7] = on;
            }
            else if (string.Equals(name, "buzz", StringComparison.OrdinalIgnoreCase))
            {
                arrival[8] = on;
            }
        }
    }
}
