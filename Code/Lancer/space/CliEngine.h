#pragma once

#ifndef LANCER_SPACE_CLIENGINE_H
#define LANCER_SPACE_CLIENGINE_H

#include <vector>

#include <Common/CEEngine.h>

#include "cmn/CliArch.h"
#include "cmn/Sound.h"
#include "space/ClientEquip.h"
#include "space/Effect.h"

/*
 * space/CliEngine.h
 *
 * The engine of a ship on the client: the flame and trail effects at its
 * exhaust nozzles (Common.dll's CEEngine, its NozzleInfos), as strong as the
 * throttle, and its sounds - the rumble by the speed, the character by the
 * throttle, the cruise loop. The archetype's client object is a CliEQEngine
 * (the sounds, the flame and trail effects, cruise_disrupt_effect).
 */

// One of the engine's sounds: placed at the middle of the nozzles, it keeps
// its archetype (a reference).
struct EngineSource : public Sound::Source3D
{
	EngineSource(Archetype::ISound* sound);

	// Stopped, the archetype let go.
	~EngineSource();

	// Played from its start.
	void play()
	{
		Source::play(sound, 0);
	}

	Archetype::ISound* sound;
};

// The trail of a nozzle of another ship than the player's (the player's own
// is a plain ParticleEffect). Its members are space/Effect.cpp's.
struct EngineTrailEffect : public ParticleEffect
{
	EngineTrailEffect() : ParticleEffect(0), strength(1.0f)
	{
	}

	// ParticleEffect's sphere, its radius scaled by the strength (10 at least).
	float get_sphere(Vector& center) override;

	// The strength kept, then ParticleEffect's.
	void set_strength(float strength) override;

	// ParticleEffect's; when that does not show it, its level of detail runs
	// down at half a unit per second and it counts as shown until the level
	// reaches 0 (the trail fades out instead of vanishing).
	bool update_visibility(float seconds, ICamera* camera) override;

	float strength;
	unsigned char unknown88[8];
};

// A reference to an effect (null: none).
struct EffectRef
{
	EffectRef() : effect(nullptr)
	{
	}

	EffectRef(const EffectRef& other) : effect(other.effect)
	{
		if (effect)
		{
			effect->addref();
		}
	}

	~EffectRef()
	{
		release();
	}

	EffectRef& operator=(const EffectRef& other)
	{
		release();
		effect = other.effect;
		if (effect)
		{
			effect->addref();
		}
		return *this;
	}

	EffectRef& operator=(Effect* other)
	{
		if (effect != other)
		{
			release();
			effect = other;
			effect->addref();
		}
		return *this;
	}

	void release()
	{
		if (effect)
		{
			effect->release();
			effect = nullptr;
		}
	}

	Effect* operator->() const
	{
		return effect;
	}

	operator Effect*() const
	{
		return effect;
	}

	Effect* effect;
};

// The effects at an exhaust nozzle.
struct EngineNozzle
{
	unsigned short archGroup;		// the nozzle's (ExhaustNozzleInfo's)
	EffectRef flame;				// flame_effect
	EffectRef trail;				// trail_effect (an EngineTrailEffect) / trail_effect_player (the player's ship)
};

// The engine's cruise state (INotify::CRUISE_STATE: the data points to it).
enum CruiseState
{
	CRUISE_OFF = 0,
	CRUISE_DISRUPTED = 1,
	CRUISE_CHARGING = 2,
	CRUISE_ON = 3
};

struct CliEngine : public ClientEquip
{
	// The nozzles' effects, the sounds.
	CliEngine(CEquip* equip, GameObject* owner);
	~CliEngine();

	void notify(Event event, void* data) override;

	// Each frame: the effects' and the sounds' strength.
	bool update(float dt) override;

	// The effects' throttle a frame closer to the target.
	float next_throttle(float target, float dt);

	// The rumble by the speed, the character by the throttle, the cruise loop.
	void update_sounds(float throttle, float dt);

	void set_cruise_state(int state);

	// (EQUIP_ACTIVATED / EQUIP_DEACTIVATED) the engine's sounds stopped / started.
	void set_killed(bool killed);

	// The flame and the trail at each nozzle.
	void create_effects();

	// The middle of the nozzles in the owner's frame; their number.
	int get_nozzle_center(Vector& center);

	void create_sounds();
	void release_sounds();

	// The sounds moved to the middle of the nozzles left.
	void update_sound_offsets();

	// The archetype's client object (null once disconnected).
	const Archetype::CliEQEngine* cliarch()
	{
		return equip ? static_cast<const Archetype::CliEQEngine*>(equip->EquipArch()->cliObj) : nullptr;
	}

	// The nozzles' effects stopped at once and let go.
	void remove_effects()
	{
		for (EngineNozzle& nozzle : nozzles)
		{
			if (nozzle.flame)
			{
				nozzle.flame->stop();
				nozzle.flame.release();
			}
			if (nozzle.trail)
			{
				nozzle.trail->stop();
				nozzle.trail.release();
			}
		}
		nozzles.clear();
	}

	CEEngine* engine()
	{
		return static_cast<CEEngine*>(equip);
	}

	const Archetype::Engine* engine_arch()
	{
		return static_cast<const Archetype::Engine*>(equip->EquipArch());
	}

	std::vector<EngineNozzle> nozzles;	// those with a hardpoint
	float throttle;					// the effects' throttle (it follows the ship's at MAX_DELTA_FX_THROTTLE)
	float steadyTime;				// since the throttle last changed
	float cruiseTime;				// since the cruise loop started
	float attenuation;				// the character loop's (dB, -THROTTLE_ATTEN_MOD_RANGE .. 0)
	float maxSpeed;					// the ship's top speed (the rumble's pitch and volume by the speed)
	int cruiseState;				// CruiseState
	EngineSource* rumble;			// rumble_sound (looping)
	EngineSource* characterStart;	// character_start_sound
	EngineSource* characterLoop;	// character_loop_sound (looping)
	EngineSource* engineKill;		// engine_kill_sound
	EngineSource* cruiseStart;		// cruise_start_sound
	EngineSource* cruiseLoop;		// cruise_loop_sound (looping)
	EngineSource* cruiseStop;		// cruise_stop_sound
	EngineSource* cruiseDisrupt;	// cruise_disrupt_sound
	EngineSource* cruiseBackfire;	// cruise_backfire_sound
	EffectArch* disruptEffect;		// cruise_disrupt_effect (a reference)
};

#endif // LANCER_SPACE_CLIENGINE_H
