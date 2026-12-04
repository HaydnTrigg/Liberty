#pragma once

#ifndef LANCER_SPACE_CREATEEFFECT_H
#define LANCER_SPACE_CREATEEFFECT_H

#include <DACOM/DACOM.h>
#include <Common/ID_String.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/EffectArch.h"
#include "cmn/Sound.h"
#include "cmn/VisEffectArch.h"
#include "space/Effect.h"
#include "space/GameLit.h"
#include "space/GameObject.h"

/*
 * space/CreateEffect.h
 *
 * The effect factories: each makes the three parts of an effect archetype -
 * the visual effect, its sound and its light - of its own classes, and sets
 * them up from the archetype. The makers attach the parts to an object's
 * instance (and keep them in the object's effects) or place them free at a
 * transform, moving with a velocity. Nothing is made while effects are
 * switched off (CONFIG_EFFECTS); the visual part needs CONFIG_PARTICLES.
 *
 * The space objects use the global factories: basicEffectFactory (particle
 * effects, 3D sounds) and cameraEffectFactory (the camera's flash, sounds
 * heard everywhere).
 */

struct IObjRW;

struct CreateEffectFactory
{
	// An effect of the archetype attached to the owner's instance at the
	// transform, kept in the owner's effects and copied to the instance
	// (either may be null); true if it was made (whether its parts play or
	// not: see the definition).
	bool create(EffectArch* arch, IObjRW* owner, INSTANCE_INDEX index, const Transform* transform, EffectInstance* instance);

	// An effect of the archetype not attached, at the transform and moving with
	// the velocity, copied to the instance (may be null); true if it was made.
	bool create(EffectArch* arch, const Transform& transform, const Vector& velocity, EffectInstance* instance);

	// The two makers by the archetype's nickname: nothing made for an empty one.
	bool create(const ID_String& name, IObjRW* owner, INSTANCE_INDEX index, const Transform& transform, EffectInstance* instance)
	{
		bool made = false;
		if (!name.IsEmpty())
		{
			made = create(EffectArch_Find(name.id), owner, index, &transform, instance);
		}
		return made;
	}

	bool create(const ID_String& name, const Transform& transform, const Vector& velocity, EffectInstance* instance)
	{
		bool made = false;
		if (!name.IsEmpty())
		{
			made = create(EffectArch_Find(name.id), transform, velocity, instance);
		}
		return made;
	}

	// The parts made for the archetype set up from it: the effect started, the
	// sound played (looping as the archetype; let go without the archetype's
	// sound), the light a point light of the archetype's colour and radius
	// playing the archetype's animation (let go with a warning if it cannot be
	// turned on). True if a part still plays.
	bool setup(EffectInstance* instance, EffectArch* arch);

	virtual Effect* create_effect() = 0;
	virtual Sound::Source* create_sound() = 0;
	virtual GameLight* create_light() = 0;
};

// Particle effects, 3D sounds, lights.
struct basic_effect_factory : public CreateEffectFactory
{
	Effect* create_effect() override
	{
		return new ParticleEffect(0);
	}

	Sound::Source* create_sound() override
	{
		return new Sound::Source3D;
	}

	GameLight* create_light() override
	{
		return new GameLight;
	}
};

// The camera's flash, sounds heard everywhere, lights.
struct camera_effect_factory : public CreateEffectFactory
{
	Effect* create_effect() override
	{
		return new CameraParticles;
	}

	Sound::Source* create_sound() override
	{
		return new Sound::Source(1);
	}

	GameLight* create_light() override
	{
		return new GameLight;
	}
};

extern basic_effect_factory basicEffectFactory;
extern camera_effect_factory cameraEffectFactory;

inline bool CreateEffectFactory::setup(EffectInstance* instance, EffectArch* arch)
{
	if (instance->effect)
	{
		if (!instance->effect->start_effect(arch))
		{
			instance->effect->release();
			instance->effect = nullptr;
		}
	}
	if (instance->sound)
	{
		instance->sound->set_loop(arch->looping);
		if (!arch->snd_effect || !instance->sound->play(arch->snd_effect, 0))
		{
			instance->sound->Release();
			instance->sound = nullptr;
		}
	}
	if (instance->light)
	{
		instance->light->set_type(EngineLight::POINT, true);
		instance->light->set_color(reinterpret_cast<const RGB&>(arch->lgt_color));
		instance->light->set_falloff(arch->lgt_radius);
		if (!instance->light->enable())
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: couldnt open light for %s", __FILE__, __LINE__,
				arch->nickname.get_string());
			instance->light->release();
			instance->light = nullptr;
		}
		else if (arch->lgt_effect.name.len)
		{
			Light::AnimationArch* anim = Light::FindAnimation(arch->lgt_effect.name);
			instance->light->play(anim, arch->lgt_effect.range_scale, arch->lgt_effect.time_scale, 0.0f);
		}
	}
	return instance->alive();
}

inline bool CreateEffectFactory::create(EffectArch* arch, IObjRW* owner, INSTANCE_INDEX index, const Transform* transform, EffectInstance* instance)
{
	if (!GetConfigOption(CONFIG_EFFECTS) || !arch)
	{
		return false;
	}

	EffectInstance effect(arch, nullptr, nullptr, nullptr);
	if (GetConfigOption(CONFIG_PARTICLES) && arch->vis_effect && *arch->vis_effect->nickname.value)
	{
		effect.effect = create_effect();
	}
	if (arch->snd_effect)
	{
		effect.sound = create_sound();
	}
	if (arch->lgt_radius > 0.0f)
	{
		effect.light = create_light();
	}

	effect.attach(owner, index, *transform);

	// Liberty: setup's result is ignored (w0dk4's crash fix for lights on
	// beams) - the instance is kept, copied and added to the owner's effects
	// even when none of its parts plays. Shipped: let go, false returned.
	setup(&effect, arch);

	if (instance)
	{
		*instance = effect;
	}
	if (owner)
	{
		static_cast<GameObject*>(owner)->effects.add(effect);
	}
	return true;
}

inline bool CreateEffectFactory::create(EffectArch* arch, const Transform& transform, const Vector& velocity, EffectInstance* instance)
{
	if (!GetConfigOption(CONFIG_EFFECTS) || !arch)
	{
		return false;
	}

	EffectInstance effect(arch, nullptr, nullptr, nullptr);
	if (GetConfigOption(CONFIG_PARTICLES) && arch->vis_effect && *arch->vis_effect->nickname.value)
	{
		effect.effect = create_effect();
	}
	if (arch->snd_effect)
	{
		effect.sound = create_sound();
	}
	if (arch->lgt_radius > 0.0f)
	{
		effect.light = create_light();
	}

	effect.set_transform(transform);
	effect.set_velocity(velocity);

	if (!setup(&effect, arch))
	{
		return false;
	}

	if (instance)
	{
		*instance = effect;
	}
	return true;
}

#endif // LANCER_SPACE_CREATEEFFECT_H
