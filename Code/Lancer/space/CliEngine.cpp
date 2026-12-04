#include <math.h>
#include <stdint.h>

#include <algorithm>

#include <Common/CEEngine.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/EngineEquipConsts.h>
#include <Common/ExhaustNozzleInfo.h>
#include <DALib/DALib.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/EffectArch.h"
#include "cmn/SoundArch.h"
#include "nn/NN_Messaging.h"
#include "nn/Player.h"
#include "space/CliEngine.h"
#include "space/CreateEffect.h"
#include "space/GameObject.h"
#include "space/Space.h"

/*
 * space/CliEngine.cpp
 *
 * The client side of a ship's engine: the flame and the trail at each
 * exhaust nozzle of the engine (the player's own ship has a trail of its
 * own), their strength following the ship's throttle - full while it
 * cruises; the engine's sounds at the middle of the nozzles - the rumble by
 * the ship's speed, the character by the throttle, the cruise sounds by the
 * cruise state, the kill sound when the engine is switched off; the disrupt
 * effect at the nozzles when the cruise is disrupted, and the ship
 * computer's voice line when the engine of the player's living ship is
 * destroyed. A destroyed arch group takes its nozzles' effects with it.
 */

namespace
{
	const unsigned int ENGINE_DESTROYED = CreateID("engine_destroyed");

	// The audio option at 2: the rumble by the speed the ship makes with its
	// thrusters, at most its full pitch and volume.
	const int AUDIO_THRUSTER_SPEED = 2;

	// A sound of the engine by its nickname (null for an empty name or an
	// unknown sound).
	EngineSource* CreateEngineSound(const ID_String& name)
	{
		if (!name.IsEmpty())
		{
			Archetype::ISound* sound = SoundArch_Find(name);
			if (sound)
			{
				return new EngineSource(sound);
			}
		}
		return nullptr;
	}

	// A sound played again from its start (started if it does not play).
	void RestartSound(EngineSource* sound)
	{
		if (sound)
		{
			if (sound->is_on())
			{
				sound->set_offset(0);
			}
			else
			{
				sound->play();
			}
		}
	}

	void StopSound(EngineSource* sound)
	{
		if (sound)
		{
			sound->stop();
		}
	}

	// Started unless it plays.
	void PlaySound(EngineSource* sound)
	{
		if (sound && !sound->is_on())
		{
			sound->play();
		}
	}

	void ReleaseSound(EngineSource*& sound)
	{
		if (sound)
		{
			sound->stop();
			sound->Release();
			sound = nullptr;
		}
	}

	// The throttle the engine runs at: none while it is off, full while it
	// cruises.
	float TargetThrottle(CliEngine* engine)
	{
		if (!engine->equip->IsActive())
		{
			return 0.0f;
		}
		if (engine->engine()->IsCruiseEngaged())
		{
			return 1.0f;
		}
		return CShip::cast(engine->owner)->get_throttle();
	}
}

//----------------------------------------------------------------------------
// EngineSource
//----------------------------------------------------------------------------

EngineSource::EngineSource(Archetype::ISound* sound) : sound(sound)
{
	sound->AddRef();
}

EngineSource::~EngineSource()
{
	stop();
	sound->Release();
}

//----------------------------------------------------------------------------
// CliEngine
//----------------------------------------------------------------------------

// The ship's top speed, the disrupt effect; the nozzles' effects and the
// sounds.
CliEngine::CliEngine(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner), throttle(0.0f), steadyTime(0.0f),
	cruiseTime(0.0f), attenuation(0.0f), maxSpeed(0.0f), cruiseState(CRUISE_OFF), rumble(nullptr),
	characterStart(nullptr), characterLoop(nullptr), engineKill(nullptr), cruiseStart(nullptr), cruiseLoop(nullptr),
	cruiseStop(nullptr), cruiseDisrupt(nullptr), cruiseBackfire(nullptr), disruptEffect(nullptr)
{
	maxSpeed = CShip::cast(this->owner)->get_speed(1.0f, IObject::ThrustEquipType_Normal);
	if (GetConfigOption(CONFIG_AUDIO) == AUDIO_THRUSTER_SPEED)
	{
		maxSpeed = CShip::cast(this->owner)->get_speed(1.0f, IObject::ThrustEquipType_Thruster);
	}

	if (!cliarch()->cruiseDisruptEffect.IsEmpty())
	{
		disruptEffect = EffectArch_Find(cliarch()->cruiseDisruptEffect.id);
		disruptEffect->AddRef(false);
	}

	create_effects();
	create_sounds();
}

CliEngine::~CliEngine()
{
	remove_effects();
	release_sounds();
	if (disruptEffect)
	{
		disruptEffect->Release();
	}
}

// Switched on / off, disconnected (the effects, the sounds; the voice line
// while the player's ship lives), an arch group destroyed (its nozzles'
// effects stopped and let go; the sounds moved), the cruise state.
void CliEngine::notify(Event event, void* data)
{
	switch (event)
	{
	case EQUIP_DEACTIVATED:
		set_killed(true);
		break;

	case EQUIP_ACTIVATED:
		set_killed(false);
		break;

	case EQUIP_DISCONNECTING:
		remove_effects();
		release_sounds();
		if (owner_is_living_player())
		{
			Messaging_Say(ENGINE_DESTROYED, false);
		}
		break;

	case ARCH_GROUP_DESTROYED:
	{
		// The data is the arch group's id.
		const unsigned short group = static_cast<unsigned short>(reinterpret_cast<uintptr_t>(data));
		for (EngineNozzle& nozzle : nozzles)
		{
			if (nozzle.archGroup == group)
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
		}
		update_sound_offsets();
		break;
	}

	case CRUISE_STATE:
		set_cruise_state(*static_cast<int*>(data));
		break;

	default:
		break;
	}

	ClientEquip::notify(event, data);
}

// The effects' throttle moved towards the target, by MAX_DELTA_FX_THROTTLE a
// second at most.
float CliEngine::next_throttle(float target, float dt)
{
	const float delta = (target - throttle) * dt;
	const float maxDelta = dt * EngineEquipConsts::MAX_DELTA_FX_THROTTLE;
	if (fabs(delta) < maxDelta)
	{
		return target;
	}
	if (delta > 0.0f)
	{
		return maxDelta + throttle;
	}
	return throttle - maxDelta;
}

// Each frame: the effects' throttle follows the ship's, the effects as
// strong as it (MAX_ENGINE_FX_THROTTLE; while the cruise charges, from there
// to full); the sounds.
bool CliEngine::update(float dt)
{
	if (equip)
	{
		const float value = next_throttle(TargetThrottle(this), dt);

		if (value == throttle)
		{
			steadyTime += dt;
		}
		else
		{
			steadyTime = 0.0f;
		}

		float strength = value * EngineEquipConsts::MAX_ENGINE_FX_THROTTLE;
		if (engine()->IsCruiseEngaged())
		{
			const float elapsed = engine()->cruiseChargeTimeElapsed;
			if (elapsed > 0.0f)
			{
				const float chargeTime = engine()->EngineArch()->cruiseChargeTime;
				if (chargeTime > 0.0f)
				{
					strength = (1.0f - EngineEquipConsts::MAX_ENGINE_FX_THROTTLE) * (elapsed / chargeTime) +
						value * EngineEquipConsts::MAX_ENGINE_FX_THROTTLE;
				}
				else
				{
					strength = value;
				}
			}
		}

		for (EngineNozzle& nozzle : nozzles)
		{
			if (nozzle.flame)
			{
				nozzle.flame->set_strength((std::max)(strength, 0.0f));
			}
			if (nozzle.trail)
			{
				nozzle.trail->set_strength((std::max)(strength, 0.0f));
			}
		}

		update_sounds(value, dt);
		throttle = value;
	}

	return ClientEquip::update(dt);
}

// (The engine on) out of cruise: the rumble as high and loud as the ship is
// fast (not in a trade lane), the character loop as high as the throttle,
// softer while the throttle is steady. In cruise: the cruise loop softer once
// the cruise is steady.
void CliEngine::update_sounds(float throttle, float dt)
{
	if (!equip->IsActive())
	{
		return;
	}

	const Archetype::CliEQEngine* cli = cliarch();
	if (!engine()->IsCruiseEngaged())
	{
		if (rumble)
		{
			bool inLane = false;
			owner->is_using_tradelane(&inLane);
			float speed = owner->get_velocity().magnitude();
			if (speed > 0.001 && !inLane)
			{
				PlaySound(rumble);

				speed = speed / maxSpeed;
				if (GetConfigOption(CONFIG_AUDIO) == AUDIO_THRUSTER_SPEED)
				{
					speed = (std::min)(speed, 1.0f);
				}
				const double pitchRange = cli->rumblePitchMax - cli->rumblePitchMin;
				rumble->set_pitch(static_cast<float>(pitchRange * speed) + cli->rumblePitchMin);
				const double attenRange = cli->rumbleAttenMax - cli->rumbleAttenMin;
				rumble->set_volume(static_cast<float>(attenRange * speed) + cli->rumbleAttenMin);
			}
			else if (rumble->is_on())
			{
				rumble->stop();
			}
		}

		if (characterLoop)
		{
			PlaySound(characterLoop);
			if (characterLoop->is_on())
			{
				const double pitchRange = cli->characterPitchMax - cli->characterPitchMin;
				characterLoop->set_pitch(static_cast<float>(pitchRange * throttle) + cli->characterPitchMin);
			}
			if (steadyTime < EngineEquipConsts::THROTTLE_STEADY_TIME)
			{
				attenuation += dt * EngineEquipConsts::DELTA_THROTTLE_ATTEN_MOD_CHANGING;
				attenuation = (std::min)(0.0f, attenuation);
			}
			else
			{
				attenuation += dt * EngineEquipConsts::DELTA_THROTTLE_ATTEN_MOD_STEADY;
				attenuation = (std::max)(-EngineEquipConsts::THROTTLE_ATTEN_MOD_RANGE, attenuation);
			}
			characterLoop->set_volume(attenuation);
		}
	}
	else if (cruiseLoop && cruiseLoop->is_on())
	{
		cruiseTime += dt;
		float volume = 0.0f;
		if (cruiseTime > EngineEquipConsts::CRUISE_STEADY_TIME)
		{
			volume = (cruiseTime - EngineEquipConsts::CRUISE_STEADY_TIME) *
				EngineEquipConsts::DELTA_CRUISE_ATTEN_MOD_STEADY;
			volume = (std::max)(-EngineEquipConsts::CRUISE_ATTEN_MOD_RANGE, volume);
		}
		cruiseLoop->set_volume(volume);
	}
	else
	{
		cruiseTime = 0.0f;
	}
}

// The cruise sounds of the change; the engine's own sounds stop while it
// cruises; the disrupt effect at the nozzles.
void CliEngine::set_cruise_state(int state)
{
	switch (state)
	{
	case CRUISE_OFF:
		if (cruiseState == CRUISE_ON || cruiseState == CRUISE_CHARGING)
		{
			if (cruiseState == CRUISE_ON)
			{
				RestartSound(cruiseStop);
				StopSound(cruiseLoop);
			}
			else
			{
				StopSound(cruiseStart);
			}
			PlaySound(rumble);
			PlaySound(characterLoop);
		}
		break;

	case CRUISE_DISRUPTED:
		if (cruiseState == CRUISE_ON)
		{
			StopSound(cruiseLoop);
			RestartSound(cruiseDisrupt);
		}
		else
		{
			StopSound(cruiseStart);
			RestartSound(cruiseBackfire);
		}
		PlaySound(rumble);
		PlaySound(characterLoop);

		if (disruptEffect)
		{
			Transform offset;
			for (const ExhaustNozzleInfo& nozzle : engine()->nozzles)
			{
				if (nozzle.GetHardpointOffset_NS(offset))
				{
					basicEffectFactory.create(disruptEffect, owner, nozzle.hardpoint, &offset, nullptr);
				}
			}
		}
		break;

	case CRUISE_CHARGING:
		StopSound(rumble);
		StopSound(characterStart);
		StopSound(characterLoop);
		StopSound(engineKill);
		RestartSound(cruiseStart);
		break;

	case CRUISE_ON:
		StopSound(rumble);
		StopSound(characterStart);
		StopSound(characterLoop);
		StopSound(engineKill);
		if (cruiseLoop)
		{
			cruiseLoop->play();
		}
		break;

	default:
		break;
	}

	if (state != CRUISE_ON)
	{
		cruiseTime = 0.0f;
	}
	cruiseState = state;
}

// Switched off: the engine's sounds stopped, the kill sound (unless the
// cruise stop sound plays). Switched on: the engine's sounds again.
void CliEngine::set_killed(bool killed)
{
	if (killed)
	{
		StopSound(rumble);
		StopSound(characterLoop);
		StopSound(characterStart);
		if (cruiseStop && cruiseStop->is_on())
		{
			return;
		}
		RestartSound(engineKill);
	}
	else
	{
		StopSound(engineKill);
		if (rumble)
		{
			rumble->play();
		}
		if (characterLoop)
		{
			characterLoop->play();
		}
		RestartSound(characterStart);
	}
}

// At each nozzle with a hardpoint the flame and the trail (the player's
// ship: trail_effect_player).
void CliEngine::create_effects()
{
	const Archetype::CliEQEngine* cli = cliarch();

	EffectArch* flameArch = nullptr;
	if (!cli->flameEffect.IsEmpty())
	{
		flameArch = EffectArch_Find(cli->flameEffect.id);
	}

	EffectArch* trailArch = nullptr;
	EffectArch* playerTrailArch = nullptr;
	if (owner->get_id() != playerShip)
	{
		if (!cli->trailEffect.IsEmpty())
		{
			trailArch = EffectArch_Find(cli->trailEffect.id);
		}
	}
	else if (!cli->trailEffectPlayer.IsEmpty())
	{
		playerTrailArch = EffectArch_Find(cli->trailEffectPlayer.id);
	}

	if (!flameArch && !trailArch && !playerTrailArch)
	{
		return;
	}

	// The effect of the archetype at the nozzle (null: it would not start).
	auto startEffect = [this](Effect* effect, EffectArch* arch, const ExhaustNozzleInfo& info, const Transform& offset,
		EffectRef& ref)
	{
		effect->attach(owner, info.hardpoint, offset);
		if (effect->start_effect(arch))
		{
			ref = effect;
		}
		effect->release();
	};

	Transform offset;
	for (const ExhaustNozzleInfo& info : engine()->nozzles)
	{
		if (!info.GetHardpointOffset_NS(offset))
		{
			continue;
		}

		nozzles.push_back(EngineNozzle());
		EngineNozzle& nozzle = nozzles.back();
		nozzle.archGroup = info.subObjID;

		if (flameArch)
		{
			startEffect(new ParticleEffect(0), flameArch, info, offset, nozzle.flame);
		}
		if (trailArch)
		{
			startEffect(new EngineTrailEffect, trailArch, info, offset, nozzle.trail);
		}
		else if (playerTrailArch)
		{
			startEffect(new ParticleEffect(0), playerTrailArch, info, offset, nozzle.trail);
		}
	}
}

// The middle of the nozzles with a hardpoint, in the owner's frame, added to
// the centre; their number.
int CliEngine::get_nozzle_center(Vector& center)
{
	CEEngine* eng = engine();
	if (eng->nozzles.empty())
	{
		return 0;
	}

	int count = 0;
	Transform offset;
	for (const ExhaustNozzleInfo& info : eng->nozzles)
	{
		if (info.GetHardpointOffset_NS(offset))
		{
			const Transform world = DALib::Engine->get_transform(info.hardpoint) * offset;
			const Transform local = owner->get_transform().get_inverse() * world;
			center += local.get_position();
			count++;
		}
	}

	if (count)
	{
		center /= static_cast<float>(count);
	}
	return count;
}

// The sounds at the middle of the nozzles (none without nozzles, unless the
// engine is indestructible), in the archetype's cone; those of the state the
// engine is in started.
void CliEngine::create_sounds()
{
	Vector center(0.0f, 0.0f, 0.0f);
	if (!get_nozzle_center(center) && !engine_arch()->indestructible)
	{
		return;
	}
	if (!DALib::Sound)
	{
		return;
	}

	Transform offset;
	offset.set_identity();
	offset.translation = center;

	const Archetype::CliEQEngine* cli = cliarch();
	const float inner = static_cast<float>(cli->insideSoundCone);
	const float outer = static_cast<float>(cli->outsideSoundCone);
	const float coneAttenuation = cli->outsideConeAttenuation;

	// The sound by its nickname at the offset; 'cone': in the archetype's
	// cone.
	auto createSound = [&](const ID_String& name, bool cone, bool loop)
	{
		EngineSource* sound = CreateEngineSound(name);
		if (sound)
		{
			if (cone)
			{
				sound->set_cone_angles(inner, outer);
				sound->set_cone_outside_volume(coneAttenuation);
			}
			sound->attach(owner->get_index(), offset);
			sound->set_loop(loop);
		}
		return sound;
	};

	rumble = createSound(cli->rumbleSound, true, true);
	characterStart = createSound(cli->characterStartSound, true, false);
	characterLoop = createSound(cli->characterLoopSound, true, true);
	engineKill = createSound(cli->engineKillSound, false, false);
	cruiseStart = createSound(cli->cruiseStartSound, true, false);
	cruiseLoop = createSound(cli->cruiseLoopSound, true, true);
	cruiseStop = createSound(cli->cruiseStopSound, true, false);
	cruiseDisrupt = createSound(cli->cruiseDisruptSound, false, false);
	cruiseBackfire = createSound(cli->cruiseBackfireSound, false, false);

	if (engine()->IsCruiseEngaged())
	{
		if (cruiseLoop)
		{
			cruiseLoop->play();
		}
	}
	else
	{
		if (rumble)
		{
			rumble->play();
		}
		if (characterStart)
		{
			characterStart->play();
		}
		if (characterLoop)
		{
			characterLoop->play();
		}
	}
}

void CliEngine::release_sounds()
{
	ReleaseSound(rumble);
	ReleaseSound(characterStart);
	ReleaseSound(characterLoop);
	ReleaseSound(engineKill);
	ReleaseSound(cruiseStart);
	ReleaseSound(cruiseLoop);
	ReleaseSound(cruiseStop);
	ReleaseSound(cruiseDisrupt);
	ReleaseSound(cruiseBackfire);
}

// (An arch group destroyed) the sounds at the middle of the nozzles left -
// let go when none is left, unless the engine is indestructible.
void CliEngine::update_sound_offsets()
{
	Vector center(0.0f, 0.0f, 0.0f);
	if (!get_nozzle_center(center) && !engine_arch()->indestructible)
	{
		release_sounds();
	}

	const Transform offset(center);
	for (EngineSource* sound : { rumble, characterStart, characterLoop, engineKill, cruiseStart, cruiseLoop, cruiseStop,
		cruiseDisrupt, cruiseBackfire })
	{
		if (sound)
		{
			sound->attach(owner->get_index(), offset);
		}
	}
}
