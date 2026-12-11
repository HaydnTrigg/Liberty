
namespace Liberty.Client;
using static Liberty.Client.HitEffect_cpp;

public static partial class Archetype_Client
{
    public partial class HitEffect
    {
        public EffectArch? Pick()
        {
            if (effects.Count == 0)
            {
                return null;
            }
            return effects[GameRandom.Next(effects.Count)];
        }

        public void Load()
        {
            if (effects.Count != 0)
            {
                Unload();
            }

            foreach (uint id in ids)
            {
                EffectArch? effect = EffectArch_Find(id);
                if (effect != null)
                {
                    effect.AddRef();
                    effects.Add(effect);
                }
            }
        }

        public void Unload()
        {
            foreach (EffectArch? effect in effects)
            {
                effect.Release();
            }
            effects.Clear();
        }
    }
}

internal static partial class HitEffect_cpp
{
}
