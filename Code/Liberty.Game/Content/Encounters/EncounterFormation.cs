using System;
using System.Collections.Generic;
using Liberty.Game.Content.MetaBehaviors;

namespace Liberty.Game.Content.Encounters;

public class EncounterFormation
{
    public bool HasFeelingToFormation;
    public RerollFrequency Reroll;
    public FormationFeeling Feeling;
    public int TargetFormationIndex;
    public WeightedVector<ReputationGroupId> Factions = new();
    public ReputationGroupId Faction;
    public List<FormationShip> Ships = new();
    public IdString Formation = new();
    public IdString FormationByClass = new();
    public MetaBehaviorType Behavior;
    public HashSet<ArrivalMethod> Arrival = new();
    public double CreationDistance;
    public List<ObjectId> Spawned = new();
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
        HasFeelingToFormation = other.HasFeelingToFormation;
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
        Arrival.Clear();
        Arrival.UnionWith(other.Arrival);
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
        HasFeelingToFormation = false;
        Reroll = RerollFrequency.Every;
        Feeling = FormationFeeling.Any;
        TargetFormationIndex = -1;
        Faction = ReputationGroupId.None;
        Behavior = MetaBehaviorType.None;
        CreationDistance = 1500.0;
        TimesToCreate = -1;
        AllowSimultaneous = true;
        CreatedSinceReroll = 0;
        Longevity = DefaultLongevity;
        Arrival.UnionWith(Enum.GetValues<ArrivalMethod>());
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
                Reroll = RerollFrequency.Every;
            }
            else if (string.CompareOrdinal(value, "synch") == 0)
            {
                Reroll = RerollFrequency.Synch;
            }
            else if (string.CompareOrdinal(value, "every") == 0)
            {
                Reroll = RerollFrequency.Every;
            }
            else if (string.CompareOrdinal(value, "once") == 0)
            {
                Reroll = RerollFrequency.Once;
            }
        }
        else if (ini.IsValue("feeling_to_formation"))
        {
            HasFeelingToFormation = true;

            string? value = ini.GetValueString(0);
            if (value == null)
            {
                value = "";
            }
            if (string.CompareOrdinal(value, "friendly") == 0)
            {
                Feeling = FormationFeeling.Friendly;
            }
            else if (string.CompareOrdinal(value, "hostile") == 0)
            {
                Feeling = FormationFeeling.Hostile;
            }
            else if (string.CompareOrdinal(value, "same") == 0)
            {
                Feeling = FormationFeeling.Same;
            }
            else if (string.CompareOrdinal(value, "any") == 0)
            {
                Feeling = FormationFeeling.Any;
            }
            Reroll = RerollFrequency.Every;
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
                ini.IsValue("feeling_to_formation") || ini.IsValue("explicit_group")) && !HasFeelingToFormation)
            {
                ReadFeeling(ini);
            }
        }
    }

    public void ReadArrival(IniFileReader ini)
    {
        Arrival.Clear();

        for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            string value = ini.GetValueString(valueIndex);
            bool enabled = !value.StartsWith('-');
            ArrivalMethod[] named = (enabled ? value : value.Substring(1)).ToLowerInvariant() switch
            {
                "all" => Enum.GetValues<ArrivalMethod>()[1..],
                "tradelane" => [ArrivalMethod.TradeLane],
                "object_all" => [ArrivalMethod.DockingRing, ArrivalMethod.JumpGate, ArrivalMethod.Station, ArrivalMethod.Capital],
                "object_docking_ring" => [ArrivalMethod.DockingRing],
                "object_capital" => [ArrivalMethod.Capital],
                "object_jump_gate" => [ArrivalMethod.JumpGate],
                "object_station" => [ArrivalMethod.Station],
                "cruise" => [ArrivalMethod.Cruise],
                "buzz" => [ArrivalMethod.Buzz],
                _ => [],
            };

            if (enabled)
            {
                Arrival.UnionWith(named);
            }
            else
            {
                Arrival.ExceptWith(named);
            }
        }
    }

    private const int DefaultLongevity = 24;
}
