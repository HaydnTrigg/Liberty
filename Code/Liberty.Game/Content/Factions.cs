using System.Collections.Generic;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public static class Factions
{
    public static void FindHostile(List<(uint faction, float weight)> factions, int reputation, List<(uint faction, float weight)> hostile)
    {
        hostile.Clear();
        foreach ((uint faction, float weight) in factions)
        {
            if (GetAttitude(faction, reputation) == Attitude.Hostile)
            {
                hostile.Add((faction, weight));
            }
        }
    }

    public static void FindInZone(WeightedVector<uint> population, VectorSet<uint> factions, List<(uint faction, float weight)> candidates)
    {
        foreach ((uint faction, float weight) in population)
        {
            if (factions.Contains(faction))
            {
                candidates.Add((faction, weight));
            }
        }
    }

    public static Attitude GetAttitude(uint group, uint other)
    {
        float reputation = 0;
        Reputations.GetReputation(group, other, ref reputation);
        return AttitudeOf(reputation);
    }

    public static Attitude GetAttitude(uint group, int reputationId)
    {
        float reputation = 0;
        Reputations.GetReputation(reputationId, group, ref reputation);
        return AttitudeOf(reputation);
    }

    public static float GetHostileToShare(WeightedVector<uint> factions, uint group)
    {
        if (factions.Count == 0)
        {
            return 0.0f;
        }

        float hostileWeight = 0.0f;
        float totalWeight = 0.0f;
        foreach ((uint faction, float weight) in factions)
        {
            if (GetAttitude(faction, group) == Attitude.Hostile)
            {
                hostileWeight += weight;
            }
            totalWeight += weight;
        }

        float scale = 1.0f / totalWeight;
        return scale * hostileWeight;
    }

    public static void FindWithShips(VectorSet<uint> ships, VectorSet<uint> factions)
    {
        factions.Clear();
        foreach (uint group in FactionProperties.GetGroups())
        {
            FactionProperties? properties = FactionProperties.Find(group);
            if (properties == null)
            {
                continue;
            }

            bool hasAllShips = true;
            foreach (uint ship in ships)
            {
                if (!properties.NpcShips.Contains(ship))
                {
                    hasAllShips = false;
                    break;
                }
            }
            if (hasAllShips)
            {
                factions.AddUnique(group);
            }
        }
    }

    public static void FindWithClass(VectorSet<uint> classes, VectorSet<uint> factions)
    {
        factions.Clear();
        foreach (uint group in FactionProperties.GetGroups())
        {
            FactionProperties? properties = FactionProperties.Find(group);
            if (properties == null)
            {
                continue;
            }
            foreach (uint ship in properties.NpcShips)
            {
                NpcShipArchetype? archetype = NpcShipArchetype.Find(ship, ContentModule.Current._npcShipArchetypes);
                if (archetype != null && VectorSet.Intersection(classes, archetype.NpcClass).Count != 0)
                {
                    factions.AddUnique(group);
                    break;
                }
            }
        }
    }

    public static void FindWithClasses(VectorSet<uint> classes, VectorSet<uint> factions)
    {
        factions.Clear();
        foreach (uint group in FactionProperties.GetGroups())
        {
            FactionProperties? properties = FactionProperties.Find(group);
            if (properties == null)
            {
                continue;
            }
            foreach (uint ship in properties.NpcShips)
            {
                if (HasShipClasses(classes, NpcShipArchetype.Find(ship, ContentModule.Current._npcShipArchetypes)))
                {
                    factions.AddUnique(group);
                    break;
                }
            }
        }
    }

    public static bool HasShipClasses(VectorSet<uint> classes, NpcShipArchetype? archetype)
    {
        if (archetype == null)
        {
            return false;
        }
        foreach (uint shipClass in classes)
        {
            VectorSet<uint>? members = ShipClasses.Find(shipClass);
            if (members == null)
            {
                if (archetype.NpcClass.Contains(shipClass))
                {
                    continue;
                }

                VectorSet<uint> properties = new();
                ShipClasses.Get(archetype.ShipArchetype, properties);
                if (!properties.Contains(shipClass))
                {
                    return false;
                }
            }
            else
            {
                bool hasMember = false;
                foreach (uint member in members)
                {
                    if (archetype.NpcClass.Contains(member))
                    {
                        hasMember = true;
                        break;
                    }
                }
                if (!hasMember)
                {
                    return false;
                }
            }
        }
        return true;
    }

    public static bool HasShipClass(uint faction, VectorSet<uint> classes)
    {
        FactionProperties? properties = FactionProperties.Find(faction);
        if (properties == null)
        {
            return false;
        }

        foreach (uint ship in properties.NpcShips)
        {
            NpcShipArchetype? archetype = NpcShipArchetype.Find(ship, ContentModule.Current._npcShipArchetypes);
            if (archetype == null)
            {
                continue;
            }
            foreach (uint shipClass in classes)
            {
                if (archetype.NpcClass.Contains(shipClass))
                {
                    return true;
                }
            }
        }
        return false;
    }

    public static void FindNpcShipArchetypes(uint faction, VectorSet<uint> classes, List<NpcShipArchetype?> archetypes)
    {
        archetypes.Clear();
        FactionProperties? properties = FactionProperties.Find(faction);
        if (properties == null)
        {
            return;
        }
        foreach (uint ship in properties.NpcShips)
        {
            NpcShipArchetype? archetype = NpcShipArchetype.Find(ship, ContentModule.Current._npcShipArchetypes);
            if (HasShipClasses(classes, archetype))
            {
                archetypes.Add(archetype);
            }
        }
    }

    public static NpcShipArchetype? PickNpcShipArchetype(uint faction, VectorSet<uint> classes, int level)
    {
        NpcShipArchetype? nearest = null;
        List<NpcShipArchetype?> archetypes = new();

        if (FactionProperties.Find(faction) != null)
        {
            FindNpcShipArchetypes(faction, classes, archetypes);

            if (level > 0)
            {
                foreach (NpcShipArchetype? archetype in archetypes)
                {
                    if (nearest == null || global::System.Math.Abs(level - archetype!.GetLevel()) < global::System.Math.Abs(level - nearest.GetLevel()))
                    {
                        nearest = archetype;
                    }
                }
                archetypes.RemoveAll(candidate => candidate!.GetLevel() < level - 1 || candidate.GetLevel() > level + 1);
            }

            if (archetypes.Count == 0 && nearest != null)
            {
                archetypes.Add(nearest);
            }
        }

        return archetypes.Count != 0 ? archetypes[GameRandom.ElementIndex(archetypes)] : nearest;
    }

    private static Attitude AttitudeOf(float reputation)
    {
        if (reputation >= ReputationScale.NeutralMaximum)
        {
            return Attitude.Friendly;
        }
        return reputation > ReputationScale.NeutralMinimum ? Attitude.Neutral : Attitude.Hostile;
    }
}
