using System.Collections.Generic;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content;

public class ZonePopulation
{
    public uint Density;
    public float RepopulationTime;
    public bool Populated;
    public float TradeLaneAttackWeight;
    public List<EncounterDensity> DensityRestrictions = new();
    public WeightedVector<Encounter> Encounters = new();
    public bool PopulationAdditive;
    public int MaxBattleSize;
    public float ReliefTime;
    public SystemInfo? System;
    public SystemInfo RequiredSystem => System ?? throw new global::System.InvalidOperationException("The zone has no star system.");

    public ZonePopulation()
    {
        Density = 0;
        RepopulationTime = 10.0f;
        Populated = false;
        TradeLaneAttackWeight = 0.0f;
        PopulationAdditive = true;
        MaxBattleSize = 0;
        ReliefTime = 15.0f;
        System = null;
    }

    public void Read(IniFileReader ini, SystemInfo system, SystemZone zone)
    {
        this.System = system;

        if (ini.IsValue("encounter"))
        {
            uint id = NicknameId.Create(ini.GetValueString(0));
            int difficulty = FloatToInt(ini.GetValueFloat(1));
            float weight = ini.GetValueFloat(2);

            Encounter encounter = new();
            system.GetZoneEncounter(id, encounter);
            encounter.Zone = zone.Zone;
            encounter.SetDifficulty(difficulty);

            if (encounter.Factions.Count == 0)
            {
                WeightedVector<ReputationGroupId> factions = [];
                IniFileReader.State state = new();
                for (;;)
                {
                    ini.GetState(state);
                    if (!ini.ReadValue())
                    {
                        break;
                    }
                    if (!ini.IsValue("faction"))
                    {
                        ini.SetState(state);
                        break;
                    }

                    ReputationGroupId group = default;
                    Reputations.GetReputationGroup(ref group, ini.GetValueString(0));
                    factions.Add((group, ini.GetValueFloat(1)));
                }
                encounter.Factions.CopyFrom(factions);
            }

            Encounters.Add((encounter, weight));
        }
        else if (ini.IsValue("density_restriction"))
        {
            EncounterDensity restriction = new();
            restriction.MostShips = ini.GetValueInt(0);
            restriction.ShipClass = ini.GetValueString(1);
            DensityRestrictions.Add(restriction);
        }
        else if (ini.IsValue("population_additive"))
        {
            PopulationAdditive = ini.GetValueBool(0);
        }
        else if (ini.IsValue("tradelane_attack"))
        {
            TradeLaneAttackWeight = (float)(ini.GetValueFloat(0) * 0.01);
        }
        else if (ini.IsValue("max_battle_size"))
        {
            MaxBattleSize = ini.GetValueInt(0);
        }
        else if (ini.IsValue("relief_time"))
        {
            ReliefTime = ini.GetValueFloat(0);
            if (ReliefTime < 0.0f)
            {
                ReliefTime = 0.0f;
            }
        }
        else
        {
            return;
        }

        Populated = true;
    }

    public int Spawn(SpawnLocation spawn, float time, float scale, uint density)
    {
        int spawned = UpdateEncounters(spawn, time);

        int picked = 0;
        if (CheckSpawn(spawn.Transform, scale, density))
        {
            WeightedVector<int> choices = [];
            for (int index = 0; index < Encounters.Count; index++)
            {
                choices.Add((index, Encounters[index].weight));
            }

            int choice;
            while ((choice = choices.Pick()) != -1 && picked == 0)
            {
                bool forced = false;
                picked = Encounters[choices[choice].value].value.Spawn(spawn, ref forced, DensityRestrictions);
                choices.RemoveAt(choice);
            }
        }

        return picked + spawned;
    }

    public bool CheckSpawn(in Transform place, float scale, uint density)
    {
        uint most = density == unchecked((uint)-1) ? this.Density : density;
        int count = NpcGroups.CountShipsInView(RequiredSystem, place, GameApi.SinglePlayer() ? NpcRanges.Density : NpcRanges.DensityMultiplayer,
            NpcRanges.DensityView, default);
        if ((uint)count >= most)
        {
            return false;
        }

        float chance = ((float)most * scale - (float)count) * 0.33333334f /
            (RepopulationTime / scale * 0.33333334f);
        chance = chance > 0.0f ? chance : 0.0f;
        chance = chance < 1.0f ? chance : 1.0f;

        return GameRandom.Chance(chance);
    }

    public int SpawnShips(SpawnLocation spawn, float time, uint most)
    {
        int spawned = UpdateEncounters(spawn, time);

        int picked = 0;
        WeightedVector<uint> choices = [];
        for (int index = 0; index < Encounters.Count; index++)
        {
            choices.Add(((uint)index, Encounters[index].weight));
        }

        int choice;
        while ((choice = choices.Pick()) != -1 && (uint)(picked + spawned) < most)
        {
            Encounter encounter = Encounters[(int)choices[choice].value].value;
            encounter.Update(time);

            bool forced = false;
            int ships = encounter.Spawn(spawn, ref forced, DensityRestrictions);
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
        for (int index = 0; index < Encounters.Count;)
        {
            Encounter encounter = Encounters[index].value;
            if (encounter.Update(time))
            {
                bool forced = true;
                spawned += encounter.Spawn(spawn, ref forced, DensityRestrictions);
                ++index;
            }
            else
            {
                Encounters.RemoveAt(index);
            }
        }
        return spawned;
    }

    public uint GetDensity()
    {
        return Density;
    }

    public void UpdateZoneEncounters()
    {
        foreach ((Encounter encounter, float _) in Encounters)
        {
            if (!encounter.Update(0.0f))
            {
                return;
            }
        }
    }
}
