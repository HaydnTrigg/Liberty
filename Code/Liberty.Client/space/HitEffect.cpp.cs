
namespace Liberty.Client;
using static Liberty.Client.HitEffect_cpp;

public static partial class Archetype_Client
{
    public partial class HitEffect
    {
        public EffectArch? Pick()
        {
            if (effects.empty())
            {
                return null;
            }
            int count = effects.size();
            return effects[count * CRuntime.rand() / (CRuntime.RAND_MAX + 1)];
        }

        public void Load(bool param)
        {
            if (!effects.empty())
            {
                Unload();
            }

            effects.reserve(ids.size());
            foreach (uint id in ids)
            {
                EffectArch? effect = EffectArch_Find(id);
                if (effect != null)
                {
                    effect.AddRef(param);
                    effects.push_back(effect);
                }
            }
        }

        public void Unload()
        {
            foreach (EffectArch? effect in effects)
            {
                effect.Release();
            }
            effects.clear();
        }
    }
}

internal static partial class HitEffect_cpp
{
}
