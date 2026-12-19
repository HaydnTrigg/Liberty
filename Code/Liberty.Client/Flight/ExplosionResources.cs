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
            EffectArchetype.Find(effect.EffectId.Id)?.AddRef();
        }
        foreach (IdString name in explosion.InnardsDebrisObjects)
        {
            Archetype.GetSimple(new ArchetypeId(name.Id))?.Load();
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
            EffectArchetype.Find(effect.EffectId.Id)?.Release();
        }
        foreach (IdString name in explosion.InnardsDebrisObjects)
        {
            Archetype.GetSimple(new ArchetypeId(name.Id))?.Release();
        }
    }
}
