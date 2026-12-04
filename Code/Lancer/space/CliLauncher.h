#pragma once

#ifndef LANCER_SPACE_CLILAUNCHER_H
#define LANCER_SPACE_CLILAUNCHER_H

#include <Common/CEGun.h>
#include <Common/CELauncher.h>
#include <Common/ExplosionArch.h>
#include <Common/ID_String.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "cmn/Sound.h"
#include "space/ClientEquip.h"
#include "space/Effect.h"

/*
 * space/CliLauncher.h
 *
 * The launchers of a ship on the client: the guns (Common.dll's CEGun),
 * mine droppers and countermeasure droppers (CELauncher). A launcher fires
 * (the server is told), plays its use animation, its flash or light at the
 * barrels and the projectile's one-shot sound, and (multiplayer) sparks
 * while it is disabled. A gun's shots are Beams (space/Munition.h). The
 * archetypes' client objects are CliEQLauncher / CliEQGun, the projectile
 * archetype's a CliProj.
 */

struct EffectArch;

// A script instance (DALib::Anim), stopped and released with its holder.
struct ScriptHandle
{
	ScriptHandle() : handle(-1)
	{
	}

	~ScriptHandle()
	{
		release();
	}

	// A script instance of the script on the instance.
	void create(SCRIPT_SET_ARCH scripts, INSTANCE_INDEX root, const char* name)
	{
		handle = DALib::Anim->create_script_inst(scripts, root, name, 0, 0);
	}

	void release()
	{
		if (handle != -1)
		{
			DALib::Anim->script_stop(handle);
			DALib::Anim->release_script_inst(handle);
			handle = -1;
		}
	}

	SCRIPT_INST handle;				// -1: none
};

struct CliLauncher : public ClientEquip
{
	CliLauncher(CEquip* equip, GameObject* owner);
	virtual ~CliLauncher();

	// (EQUIP_DISCONNECTING) the script, the sparks and the flash let go.
	void notify(Event event, void* data) override;

	// (Multiplayer) the sparks while it is disabled.
	bool update(float dt) override;

	// Fired at the target; true if it fired.
	virtual bool fire(const Vector& target);

	// Fired along the barrels' average direction; the server is told.
	virtual bool fire_ahead();

	// (The server's report) the shot's effects.
	virtual void fired(const Vector& target);

	// The projectile's one_shot_sound.
	void play_one_shot(const Vector& position, int count);
	ID_String one_shot_sound();

	// The use animation, then the light (inside) or the flash.
	void fire_effects();

	// The Common.dll equipment.
	CELauncher* launcher()
	{
		return static_cast<CELauncher*>(equip);
	}

	// The archetype's client object (null once disconnected).
	const Archetype::CliEQLauncher* cliarch()
	{
		if (equip && equip->EquipArch())
		{
			return static_cast<const Archetype::CliEQLauncher*>(equip->EquipArch()->cliObj);
		}
		return nullptr;
	}

	// The projectile's archetype and its client object.
	const Archetype::Projectile* projarch()
	{
		return equip ? launcher()->ProjectileArch() : nullptr;
	}

	const Archetype::CliProj* cliproj()
	{
		const Archetype::Projectile* arch = projarch();
		return arch ? static_cast<const Archetype::CliProj*>(arch->cliObj) : nullptr;
	}

	ScriptHandle script;					// the archetype's use_animation
	Archetype::ISound* dryFireSound;		// dry_fire_sound (AddRef / Release)
	Archetype::ISound* oneShotSound;		// the projectile's one_shot_sound
	Sound::Source* source;					// (a Sound::Source3D) where the one-shot sound plays
	EffectArch* constEffect;				// the projectile's const_effect (AddRef / Release)
	Archetype::Explosion* explosion;		// the projectile's explosion_arch (Explosion_AddRef / Release)
	ParticleEffect* flash;					// flash_particle_name, at the first barrel
	EffectArch* sparksArch;					// multi_sparks02 (AddRef / Release)
	EffectInstance sparks;					// (multiplayer) while it is disabled
};

struct CliMineDropper : public CliLauncher
{
	CliMineDropper(CEquip* equip, GameObject* owner);

	// (EQUIP_DISCONNECTING) the player's voice line.
	void notify(Event event, void* data) override;
};

struct CliCounterMeasureDropper : public CliLauncher
{
	CliCounterMeasureDropper(CEquip* equip, GameObject* owner);

	// The player's voice line; (COUNTERMEASURE_AUTOFIRE) dropped.
	void notify(Event event, void* data) override;
};

struct CliGun : public CliLauncher
{
	// The turret sound.
	CliGun(CEquip* equip, GameObject* owner);
	~CliGun() override;

	// The player's voice line, the turret sound.
	void notify(Event event, void* data) override;

	// The turret sound while the turret turns.
	bool update(float dt) override;

	// And the bullets.
	bool fire(const Vector& target) override;
	void fired(const Vector& target) override;

	// A Beam for each barrel.
	void launch_beams(const Vector& target);

	// The Common.dll equipment.
	CEGun* gun()
	{
		return static_cast<CEGun*>(equip);
	}

	// The archetype's client object.
	const Archetype::CliEQGun* cliarch()
	{
		return static_cast<const Archetype::CliEQGun*>(equip->EquipArch()->cliObj);
	}

	// The munition's archetype (null once disconnected).
	const Archetype::Munition* munition()
	{
		return equip ? gun()->MunitionArch() : nullptr;
	}

	Sound::Source* turretSound;				// (a Sound::Source3D) the archetype's turret_sound, at the root (looping)
};

#endif // LANCER_SPACE_CLILAUNCHER_H
