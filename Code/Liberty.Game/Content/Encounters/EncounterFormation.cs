using System;
using System.Collections.Generic;
using Liberty.Game.Content.MetaBehaviors;

namespace Liberty.Game.Content.Encounters;

public class EncounterFormation
{
    public int FeelingType;
    public int Reroll;
    public int Feeling;
    public int TargetFormationIndex;
    public WeightedVector<uint> Factions = new();
    public uint Faction;
    public List<FormationShip> Ships = new();
    public IdString Formation = new();
    public IdString FormationByClass = new();
    public int Behavior;
    public bool[] Arrival = new bool[9];
    public double CreationDistance;
    public List<uint> Spawned = new();
    public int TimesToCreate;
    public bool AllowSimultaneous;
    public int CreatedSinceReroll;
    public int Longevity;

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    private EncounterFormation(EncounterFormation other)
    {
        CopyFrom(other);
    }

    public EncounterFormation Clone()
    {
        return new EncounterFormation(this);
    }

    public void CopyFrom(EncounterFormation other)
    {
        FeelingType = other.FeelingType;
        Reroll = other.Reroll;
        Feeling = other.Feeling;
        TargetFormationIndex = other.TargetFormationIndex;
        Factions.CopyFrom(other.Factions);
        Faction = other.Faction;
        Ships.Clear();
        Ships.AddRange(other.Ships.ConvertAll(ship => ship.Clone()));
        Formation = other.Formation;
        FormationByClass = other.FormationByClass;
        Behavior = other.Behavior;
        other.Arrival.CopyTo(Arrival, 0);
        CreationDistance = other.CreationDistance;
        Spawned.Clear();
        Spawned.AddRange(other.Spawned);
        TimesToCreate = other.TimesToCreate;
        AllowSimultaneous = other.AllowSimultaneous;
        CreatedSinceReroll = other.CreatedSinceReroll;
        Longevity = other.Longevity;
    }

    public EncounterFormation(IniFileReader ini)
    {
        FeelingType = 0;
        Reroll = 2;
        Feeling = 7;
        TargetFormationIndex = -1;
        Faction = unchecked((uint)-1);
        Behavior = 0;
        CreationDistance = 1500.0;
        TimesToCreate = -1;
        AllowSimultaneous = true;
        CreatedSinceReroll = 0;
        Longevity = 24;
        Array.Fill(Arrival, true);
        Read(ini);
    }

    public void ReadFeeling(IniFileReader ini)
    {
        TargetFormationIndex = -1;
        if (ini.IsValue("group_reroll_frequency"))
        {
            string? value = ini.GetValueString(0);
            if (value == null)
            {
                Reroll = 2;
            }
            else if (string.CompareOrdinal(value, "synch") == 0)
            {
                Reroll = 1;
            }
            else if (string.CompareOrdinal(value, "every") == 0)
            {
                Reroll = 2;
            }
            else if (string.CompareOrdinal(value, "once") == 0)
            {
                Reroll = 0;
            }
        }
        else if (ini.IsValue("feeling_to_formation"))
        {
            FeelingType = 1;

            string? value = ini.GetValueString(0);
            if (value == null)
            {
                value = "";
            }
            if (string.CompareOrdinal(value, "friendly") == 0)
            {
                Feeling = 1;
            }
            else if (string.CompareOrdinal(value, "hostile") == 0)
            {
                Feeling = 4;
            }
            else if (string.CompareOrdinal(value, "same") == 0)
            {
                Feeling = 8;
            }
            else if (string.CompareOrdinal(value, "any") == 0)
            {
                Feeling = 7;
            }
            Reroll = 2;
            TargetFormationIndex = ini.GetValueInt(1);
        }
    }

    public void Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("ship_by_class"))
            {
                FormationShip ship = new();
                ship.MinCount = ini.GetValueInt(0);
                ship.MaxCount = ini.GetValueInt(1);
                ship.Classes.AddUnique(NicknameId.Create(ini.GetValueString(2)));
                if (!ini.IsValueEmpty(3))
                {
                    ship.Difficulty = ini.GetValueInt(3);
                }
                Ships.Add(ship);
            }
            else if (ini.IsValue("ship_by_npc_arch"))
            {
                FormationShip ship = new();
                ship.MinCount = ini.GetValueInt(0);
                ship.MaxCount = ini.GetValueInt(1);
                ship.NpcShipArchetype = ini.GetValueString(2);
                Ships.Add(ship);
            }
            else if (ini.IsValue("make_class"))
            {
                if (Ships.Count != 0)
                {
                    FormationShip ship = Ships[^1];
                    for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                    {
                        ship.MakeClass.AddUnique(NicknameId.Create(ini.GetValueString(valueIndex)));
                    }
                }
            }
            else if (ini.IsValue("pilot"))
            {
            }
            else if (ini.IsValue("pilot_job"))
            {
                if (Ships.Count != 0)
                {
                    Ships[^1].Pilot = ini.GetValueString();
                }
            }
            else if (ini.IsValue("formation"))
            {
                if (Formation.IsEmpty() && FormationByClass.IsEmpty())
                {
                    Formation = ini.GetValueString();
                }
            }
            else if (ini.IsValue("formation_by_class"))
            {
                if (FormationByClass.IsEmpty() && Formation.IsEmpty())
                {
                    FormationByClass = ini.GetValueString();
                }
            }
            else if (ini.IsValue("behavior"))
            {
                Behavior = MetaBehavior.GetTypeByName(ini.GetValueString());
            }
            else if (ini.IsValue("arrival"))
            {
                ReadArrival(ini);
            }
            else if (ini.IsValue("longevity"))
            {
                Longevity = ini.GetValueInt(0);
            }
            else if (ini.IsValue("allow_simultaneous_creation"))
            {
                string? value = ini.GetValueString();
                if (value == null)
                {
                    value = "";
                }
                if (string.CompareOrdinal(value, "yes") == 0 || string.CompareOrdinal(value, "true") == 0)
                {
                    AllowSimultaneous = true;
                }
                else if (string.CompareOrdinal(value, "no") == 0 || string.CompareOrdinal(value, "false") == 0)
                {
                    AllowSimultaneous = false;
                }
            }
            else if (ini.IsValue("zone_creation_distance"))
            {
                CreationDistance = ini.GetValueInt(0);
            }
            else if (ini.IsValue("times_to_create"))
            {
                string? value = ini.GetValueString();
                if (value != null && string.CompareOrdinal(value, "infinite") == 0)
                {
                    TimesToCreate = -1;
                }
                else
                {
                    TimesToCreate = ini.GetValueInt(0);
                }
            }
            else if ((ini.IsValue("feeling_to_local") || ini.IsValue("feeling_to_group") ||
                ini.IsValue("feeling_to_formation") || ini.IsValue("explicit_group")) && FeelingType == 0)
            {
                ReadFeeling(ini);
            }
        }
    }

    public void ReadArrival(IniFileReader ini)
    {
        Array.Fill(Arrival, false);

        for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            string value = ini.GetValueString(valueIndex)!;
            bool enabled = !value.StartsWith('-');
            string name = "";

            TextConversions.CopyTruncated(ref name, 50, enabled ? value : value.Substring(1));
            if (string.Equals(name, "all", StringComparison.OrdinalIgnoreCase))
            {
                for (int method = 1; method <= 8; method++)
                {
                    Arrival[method] = enabled;
                }
            }
            else if (string.Equals(name, "tradelane", StringComparison.OrdinalIgnoreCase))
            {
                Arrival[1] = enabled;
            }
            else if (string.Equals(name, "object_all", StringComparison.OrdinalIgnoreCase))
            {
                Arrival[3] = enabled;
                Arrival[4] = enabled;
                Arrival[5] = enabled;
                Arrival[6] = enabled;
            }
            else if (string.Equals(name, "object_docking_ring", StringComparison.OrdinalIgnoreCase))
            {
                Arrival[3] = enabled;
            }
            else if (string.Equals(name, "object_capital", StringComparison.OrdinalIgnoreCase))
            {
                Arrival[6] = enabled;
            }
            else if (string.Equals(name, "object_jump_gate", StringComparison.OrdinalIgnoreCase))
            {
                Arrival[4] = enabled;
            }
            else if (string.Equals(name, "object_station", StringComparison.OrdinalIgnoreCase))
            {
                Arrival[5] = enabled;
            }
            else if (string.Equals(name, "cruise", StringComparison.OrdinalIgnoreCase))
            {
                Arrival[7] = enabled;
            }
            else if (string.Equals(name, "buzz", StringComparison.OrdinalIgnoreCase))
            {
                Arrival[8] = enabled;
            }
        }
    }
}
