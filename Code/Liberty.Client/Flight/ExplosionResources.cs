using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class ExplosionResources
{
    public static void AddReference(Archetype.Explosion? explosion)
    {
        if (explosion == null)
        {
            return;
        }

        foreach (Archetype.Explosion.Effect effect in explosion.Effects)
        {
            EffectArchetype? effectArchetype = EffectArchetype.Find(effect.EffectId.Id);
            if (effectArchetype != null)
            {
                effectArchetype.AddRef();
            }
        }
        foreach (IdString name in explosion.InnardsDebrisObjects)
        {
            Archetype.Root? root = Archetype.GetSimple(new ArchetypeId(name.Id));
            if (root != null)
            {
                root.Load();
            }
        }
    }

    public static void Release(Archetype.Explosion? explosion)
    {
        if (explosion == null)
        {
            return;
        }

        foreach (Archetype.Explosion.Effect effect in explosion.Effects)
        {
            EffectArchetype? effectArchetype = EffectArchetype.Find(effect.EffectId.Id);
            if (effectArchetype != null)
            {
                effectArchetype.Release();
            }
        }
        foreach (IdString name in explosion.InnardsDebrisObjects)
        {
            Archetype.Root? root = Archetype.GetSimple(new ArchetypeId(name.Id));
            if (root != null)
            {
                root.Release();
            }
        }
    }
}
