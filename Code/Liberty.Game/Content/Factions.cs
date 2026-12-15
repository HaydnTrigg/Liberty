using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public static class Factions
{
    public static void FindHostile(List<(ReputationGroupId faction, float weight)> factions, int reputation, List<(ReputationGroupId faction, float weight)> hostile)
    {
        hostile.Clear();
        foreach ((ReputationGroupId faction, float weight) in factions)
        {
            if (GetAttitude(faction, reputation) == Attitude.Hostile)
            {
                hostile.Add((faction, weight));
            }
        }
    }

    public static void FindInZone(WeightedVector<ReputationGroupId> population, VectorSet<ReputationGroupId> factions, List<(ReputationGroupId faction, float weight)> candidates)
    {
        foreach ((ReputationGroupId faction, float weight) in population)
        {
            if (factions.Contains(faction))
            {
                candidates.Add((faction, weight));
            }
        }
    }

    public static Attitude GetAttitude(ReputationGroupId group, ReputationGroupId other)
    {
        float reputation = 0;
        Reputations.GetReputation(group, other, ref reputation);
        return AttitudeOf(reputation);
    }

    public static Attitude GetAttitude(ReputationGroupId group, int reputationId)
    {
        float reputation = 0;
        Reputations.GetReputation(reputationId, group, ref reputation);
        return AttitudeOf(reputation);
    }

    public static float GetHostileToShare(WeightedVector<ReputationGroupId> factions, ReputationGroupId group)
    {
        if (factions.Count == 0)
        {
            return 0.0f;
        }

        float hostileWeight = 0.0f;
        float totalWeight = 0.0f;
        foreach ((ReputationGroupId faction, float weight) in factions)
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

    public static void FindWithShips(VectorSet<uint> ships, VectorSet<ReputationGroupId> factions)
    {
        factions.Clear();
        foreach (ReputationGroupId group in FactionProperties.GetGroups())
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

    public static void FindWithClass(VectorSet<uint> classes, VectorSet<ReputationGroupId> factions)
    {
        factions.Clear();
        foreach (ReputationGroupId group in FactionProperties.GetGroups())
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

    public static void FindWithClasses(VectorSet<uint> classes, VectorSet<ReputationGroupId> factions)
    {
        factions.Clear();
        foreach (ReputationGroupId group in FactionProperties.GetGroups())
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

    public static bool HasShipClasses(VectorSet<uint> classes, [NotNullWhen(true)] NpcShipArchetype? archetype)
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

    public static bool HasShipClass(ReputationGroupId faction, VectorSet<uint> classes)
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

    public static void FindNpcShipArchetypes(ReputationGroupId faction, VectorSet<uint> classes, List<NpcShipArchetype> archetypes)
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

    public static NpcShipArchetype? PickNpcShipArchetype(ReputationGroupId faction, VectorSet<uint> classes, int level)
    {
        NpcShipArchetype? nearest = null;
        List<NpcShipArchetype> archetypes = new();

        if (FactionProperties.Find(faction) != null)
        {
            FindNpcShipArchetypes(faction, classes, archetypes);

            if (level > 0)
            {
                foreach (NpcShipArchetype archetype in archetypes)
                {
                    if (nearest == null || global::System.Math.Abs(level - archetype.GetLevel()) < global::System.Math.Abs(level - nearest.GetLevel()))
                    {
                        nearest = archetype;
                    }
                }
                archetypes.RemoveAll(candidate => candidate.GetLevel() < level - 1 || candidate.GetLevel() > level + 1);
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
