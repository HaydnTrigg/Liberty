#include <stdlib.h>

#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"

/*
 * space/HitEffect.cpp
 *
 * Archetype::HitEffect (cmn/CliArch.h): one of the effects that the
 * archetype's surface_hit_effects / shield_hit_effects name for a range of
 * hit values, found and referenced while the archetype is loaded and picked
 * at random for each hit. The same as CliMunition's hit effects, on the hit
 * effect's own lists.
 */

namespace Archetype
{
	EffectArch* HitEffect::Pick() const
	{
		if (effects.empty())
		{
			return nullptr;
		}
		const int count = static_cast<int>(effects.size());
		return effects[count * rand() / (RAND_MAX + 1)];
	}

	void HitEffect::Load(bool param)
	{
		if (!effects.empty())
		{
			Unload();
		}

		effects.reserve(ids.size());
		for (unsigned int id : ids)
		{
			EffectArch* effect = EffectArch_Find(id);
			if (effect != nullptr)
			{
				effect->AddRef(param);
				effects.push_back(effect);
			}
		}
	}

	void HitEffect::Unload()
	{
		for (EffectArch* effect : effects)
		{
			effect->Release();
		}
		effects.clear();
	}
}
