#include <vector>

#include <Common/AnimDB.h>
#include <Common/Archetype.h>
#include <Common/CBeam.h>
#include <Common/CEGun.h>
#include <Common/CELauncher.h>
#include <Common/CEqObj.h>
#include <Common/CProjectile.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/ProjLaunchInfo.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/RGBA.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "network/ServerConnect.h"
#include "nn/NN_Messaging.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/CliLauncher.h"
#include "space/CreateEffect.h"
#include "space/Explosion.h"
#include "space/GameLit.h"
#include "space/Munition.h"
#include "space/ObjDB.h"
#include "space/Space.h"
#include "space/StarSys.h"

/*
 * space/CliLauncher.cpp
 *
 * The client side of a ship's launchers (space/CliLauncher.h): the
 * archetype's use_animation, the projectile's one_shot_sound, const_effect
 * and explosion held; a shot's effects (the use animation, a light of the
 * archetype's light_anim, its flash particle at the first barrel); the dry
 * fire sound; the sparks of a disabled launcher (multiplayer); the server
 * told of the shots; the player's voice lines when a launcher is destroyed;
 * a gun's turret sound and its bullets (space/Munition.h's Beam, one per
 * barrel).
 */

namespace
{
	// The sparks of a disabled launcher.
	const unsigned int MULTI_SPARKS = CreateID("multi_sparks02");

	// The player's voice lines.
	const unsigned int MINE_DROPPER_DESTROYED = CreateID("mine_dropper_destroyed");
	const unsigned int COUNTERMEASURE_DROPPER_DESTROYED = CreateID("countermeasure_dropper_destroyed");
	const unsigned int GUN_DESTROYED = CreateID("gun_destroyed");
	const unsigned int LAUNCHER_DESTROYED = CreateID("launcher_destroyed");
	const unsigned int TURRET_DESTROYED = CreateID("turret_destroyed");

	// A point far ahead of the barrels (fire_ahead).
	const float FIRE_AHEAD_DISTANCE = 1e10f;
}

// ---- CliLauncher -----------------------------------------------------------

CliLauncher::CliLauncher(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner), dryFireSound(nullptr),
	oneShotSound(nullptr), source(nullptr), constEffect(nullptr), explosion(nullptr), flash(nullptr), sparksArch(nullptr)
{
	const Archetype::Launcher* arch = static_cast<const Archetype::Launcher*>(this->equip->EquipArch());
	if (*arch->useAnimation.value)
	{
		script.create(arch->scriptIndex, launcher()->GetRootIndex(), arch->useAnimation.value);
	}

	if (!cliarch()->dryFireSound.IsEmpty())
	{
		dryFireSound = SoundArch_Find(cliarch()->dryFireSound);
		if (dryFireSound)
		{
			dryFireSound->AddRef();
		}
	}

	const Archetype::CliProj* proj = cliproj();
	if (!proj->oneShotSound.IsEmpty())
	{
		oneShotSound = SoundArch_Find(proj->oneShotSound);
		if (oneShotSound)
		{
			oneShotSound->AddRef();
		}
	}
	if (!proj->constEffect.IsEmpty())
	{
		constEffect = EffectArch_Find(proj->constEffect.id);
		if (constEffect)
		{
			constEffect->AddRef(1);
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
				"%s(%d) : *** ERROR: %s: [Effect] const_effect_name %s is missing from effects.ini.", __FILE__, __LINE__,
				projarch()->archID.get_string(), proj->constEffect.get_string());
		}
	}

	if (!projarch()->explosionArch.IsEmpty())
	{
		explosion = Archetype::GetExplosion(projarch()->explosionArch);
		if (explosion)
		{
			Explosion_AddRef(explosion);
		}
	}

	sparksArch = EffectArch_Find(MULTI_SPARKS);
	if (sparksArch)
	{
		sparksArch->AddRef(1);
	}
}

CliLauncher::~CliLauncher()
{
	if (source)
	{
		source->stop();
		source->Release();
		source = nullptr;
	}
	if (flash)
	{
		flash->attach(nullptr, -1, Transform());
		flash->stop();
		flash->release();
		flash = nullptr;
	}
	if (explosion)
	{
		Explosion_Release(explosion);
	}
	if (constEffect)
	{
		constEffect->Release();
	}
	if (oneShotSound)
	{
		oneShotSound->Release();
	}
	if (dryFireSound)
	{
		dryFireSound->Release();
	}
	AnimDB::Rem(script.handle);
	script.release();
	if (sparksArch)
	{
		sparksArch->Release();
	}
	sparks.release();
}

void CliLauncher::notify(Event event, void* data)
{
	if (event == EQUIP_DISCONNECTING)
	{
		AnimDB::Rem(script.handle);
		script.release();
		owner->effects.remove(sparks);
		if (flash)
		{
			flash->stop();
			flash->release();
			flash = nullptr;
		}
	}

	ClientEquip::notify(event, data);
}

// (Multiplayer) the sparks while the launcher is connected but disabled.
bool CliLauncher::update(float dt)
{
	if (!SinglePlayer() && equip)
	{
		CELauncher* launcher = this->launcher();
		if (launcher->IsConnected() && launcher->IsDisabled())
		{
			if (!sparks.alive())
			{
				Transform transform;
				basicEffectFactory.create(EffectArch_Find(MULTI_SPARKS), owner, launcher->GetRootIndex(), &transform, &sparks);
			}
		}
		else if (sparks.alive())
		{
			owner->effects.remove(sparks);
		}
	}

	return ClientEquip::update(dt);
}

// The projectile's one-shot sound at the position, its volume taken count - 1
// times (dB), at its pitch; played, or started again where it plays already.
void CliLauncher::play_one_shot(const Vector& position, int count)
{
	if (oneShotSound == nullptr)
	{
		return;
	}

	if (source == nullptr)
	{
		source = new Sound::Source3D;
	}
	source->set_position(position);
	source->set_volume(static_cast<float>(-(oneShotSound->get_attenuation() * (count - 1))));
	source->set_pitch(oneShotSound->get_pitch());
	if (!source->is_on())
	{
		source->play(oneShotSound, 0);
	}
	else
	{
		source->set_offset(0);
	}
}

// The nickname of the sound the one-shot sound plays (empty: none).
ID_String CliLauncher::one_shot_sound()
{
	ID_String name;
	if (oneShotSound)
	{
		Archetype::ISound* sound = oneShotSound->get_lod_sound();
		if (sound)
		{
			name = sound->nickname;
		}
	}
	return name;
}

// A shot: the use animation; on the player's own ship a light of the
// archetype's light_anim at the first barrel; the flash particle there.
//
// Liberty (w0dk4's "[gun] light_anim" patch): the light is made in every view
// of the player's own ship and the flash follows it. Shipped: in the cockpit
// view of the player's own ship the light only, in every other case the flash
// only. As patched, a launcher of the player's ship without a light_anim (or
// whose light fails) shows no flash at all.
void CliLauncher::fire_effects()
{
	const Archetype::CliEQLauncher* cli = cliarch();
	if (!equip || equip->IsDestroyed())
	{
		return;
	}
	Vector position = launcher()->GetBarrelPosWS(0);

	if (script.handle != -1)
	{
		DALib::Anim->script_start(script.handle, 0, 0.0f, 1.0f, 0.0f, 1.0f, 1.0f, nullptr);
		AnimDB::Add(script.handle);
	}

	if (CShip::cast(Space_GetPlayer()) == equip->GetOwner())
	{
		if (cli->lightAnim.len == 0)
		{
			return;
		}

		Light::AnimationArch* anim = Light::FindAnimation(cli->lightAnim);
		if (anim == nullptr)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: light animation (%s) is not defined\n",
				__FILE__, __LINE__, static_cast<const char*>(cli->lightAnim));
			return;
		}

		GameLight* light = GameLight_Create(position, RGBA(255, 255, 255, 255), cli->flashRadius);
		if (light == nullptr)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Light creation for gun failed: %s\n",
				__FILE__, __LINE__, equip->EquipArch()->archID.get_string());
			return;
		}

		light->set_velocity(owner->get_velocity());
		if (!light->play(anim, 1.0f, 1.0f, 0.0f))
		{
			light->disable();
		}
		light->release();
	}

	if (cli->flashParticleName.IsEmpty())
	{
		return;
	}

	if (flash)
	{
		flash->release_alchemy();
		flash->stop();
		flash->release();
		flash = nullptr;
	}

	for (auto& barrel : launcher()->barrels)
	{
		EffectArch* arch = EffectArch_Find(cli->flashParticleName.id);
		flash = new ParticleEffect(0);
		flash->attach(owner, barrel.hardpoint, Transform(barrel.orientation, barrel.position));
		if (!flash->start_effect(arch))
		{
			flash->release();
			flash = nullptr;
		}
	}
}

// A shot along the barrels' average direction; the server is told.
bool CliLauncher::fire_ahead()
{
	Vector position = launcher()->GetAvgBarrelPosWS();
	Vector direction = launcher()->GetAvgBarrelDirWS();
	direction.resize(FIRE_AHEAD_DISTANCE);
	Vector target = position + direction;
	bool fired = fire(target);
	if (fired)
	{
		XFireWeaponInfo info;
		info.object = owner->get_id();
		info.hpIds.push_back(equip->GetID());
		info.target = target;
		g_pServer->FireWeapon(clientID, info);
	}
	return fired;
}

// Fired: the shot's effects and its ammunition (from the player's cargo). Not
// fired: the player's ship told (cruise, trade lane, cloak), or the dry fire
// sound (no ammunition; the player's own in the cockpit view).
bool CliLauncher::fire(const Vector& target)
{
	CELauncher* launcher = this->launcher();
	FireResult result = launcher->Fire(target);
	if (result == FIRE_SUCCESS)
	{
		fire_effects();
		launcher->ConsumeFireResources();
		if (Space_IsPlayerShip(owner->get_id()) && launcher->projectileArch->requiresAmmo)
		{
			EquipDesc* ammo = Player_FindCargo(launcher->projectileArch->get_id());
			if (ammo)
			{
				int count = static_cast<int>(launcher->GetProjectilesPerFire());
				Player_RemoveItem(ammo->count > count ? 1 : 0, ammo->id, count);
			}
		}
		StarSys_OnPlayerFired(owner->get_id());
		return true;
	}

	switch (result)
	{
	case FIRE_CRUISE_ACTIVE:
	case FIRE_TRADELANE:
	case FIRE_CLOAK_ACTIVE:
		if (owner == Space_GetPlayer())
		{
			static_cast<Ship*>(owner)->fire_failed();
		}
		break;

	case FIRE_AMMO_REQUIREMENTS:
		if (owner == Space_GetPlayer() && Space_IsInside())
		{
			Sound_Play(dryFireSound, nullptr, nullptr, false);
		}
		break;

	default:
		break;
	}
	return false;
}

// (The server's report) the shot's effects.
void CliLauncher::fired(const Vector& target)
{
	CELauncher* launcher = this->launcher();
	if (launcher)
	{
		fire_effects();
		if (!SinglePlayer())
		{
			launcher->ConsumeFireResources();
		}
		StarSys_OnPlayerFired(owner->get_id());
	}
}

// ---- CliMineDropper ----------------------------------------------------------

CliMineDropper::CliMineDropper(CEquip* equip, GameObject* owner) : CliLauncher(equip, owner)
{
}

void CliMineDropper::notify(Event event, void* data)
{
	if (event == EQUIP_DISCONNECTING && owner_is_living_player())
	{
		Messaging_Say(MINE_DROPPER_DESTROYED, false);
	}

	CliLauncher::notify(event, data);
}

// ---- CliCounterMeasureDropper ------------------------------------------------

CliCounterMeasureDropper::CliCounterMeasureDropper(CEquip* equip, GameObject* owner) : CliLauncher(equip, owner)
{
}

void CliCounterMeasureDropper::notify(Event event, void* data)
{
	switch (event)
	{
	case COUNTERMEASURE_AUTOFIRE:
		if (owner->owner_player() == clientID)
		{
			unsigned short id = equip->GetID();
			owner->fire_weapons(&id, 1, nullptr, clientID);
		}
		break;

	case EQUIP_DISCONNECTING:
		if (owner_is_living_player())
		{
			Messaging_Say(COUNTERMEASURE_DROPPER_DESTROYED, false);
		}
		break;

	default:
		break;
	}

	CliLauncher::notify(event, data);
}

// ---- CliGun ----------------------------------------------------------------

CliGun::CliGun(CEquip* equip, GameObject* owner) : CliLauncher(equip, owner), turretSound(nullptr)
{
	if (!cliarch()->turretSound.IsEmpty() && DALib::Sound)
	{
		Sound_AddRef(cliarch()->turretSound, 1);
		turretSound = new Sound::Source3D;
		turretSound->set_loop(true);
		turretSound->attach(gun()->GetRootIndex(), Transform());
	}
}

CliGun::~CliGun()
{
	if (turretSound)
	{
		turretSound->stop();
		turretSound->Release();
	}
}

// Destroyed while the player's ship is still alive: the voice line of a
// turret, a missile launcher or a gun. The turret sound stops.
void CliGun::notify(Event event, void* data)
{
	if (event == EQUIP_DISCONNECTING)
	{
		if (owner_is_living_player())
		{
			CEGun* gun = this->gun();
			if (gun->GunArch()->autoTurret)
			{
				Messaging_Say(TURRET_DESTROYED, false);
			}
			else if (gun->MunitionArch()->is_guided())
			{
				Messaging_Say(LAUNCHER_DESTROYED, false);
			}
			else
			{
				Messaging_Say(GUN_DESTROYED, false);
			}
		}
		if (turretSound)
		{
			turretSound->stop();
			turretSound->attach(-1, Transform());
			if (!cliarch()->turretSound.IsEmpty())
			{
				Sound_Release(cliarch()->turretSound);
			}
		}
	}

	CliLauncher::notify(event, data);
}

// The turret sound while the turret turns.
bool CliGun::update(float dt)
{
	if (equip && turretSound)
	{
		if (gun()->IsJointInMotion())
		{
			turretSound->play(SoundArch_Find(cliarch()->turretSound), 0);
		}
		else
		{
			turretSound->stop();
			turretSound->attach(-1, Transform());
		}
	}

	return CliLauncher::update(dt);
}

// The bullets too (not for guided munitions).
bool CliGun::fire(const Vector& target)
{
	bool fired = CliLauncher::fire(target);
	if (fired && !munition()->is_guided())
	{
		launch_beams(target);
	}
	return fired;
}

// (The server's report) the shot's effects, another player's gun's target
// point, the bullets.
void CliGun::fired(const Vector& target)
{
	CELauncher* launcher = this->launcher();
	if (launcher)
	{
		fire_effects();
		if (!SinglePlayer())
		{
			launcher->ConsumeFireResources();
		}
		StarSys_OnPlayerFired(owner->get_id());
		if (owner->owner_player())
		{
			gun()->SetTargetPoint(target);
		}
		if (!munition()->is_guided())
		{
			launch_beams(target);
		}
	}
}

// A bullet (Beam) for each barrel; the player's own leave with the barrel's
// own position and velocity.
void CliGun::launch_beams(const Vector& target)
{
	std::vector<ProjLaunchInfo> infos;
	launcher()->ComputeLaunchInfo(infos, target);
	unsigned int count = static_cast<unsigned int>(infos.size());
	for (unsigned int i = 0; i < count; i++)
	{
		Beam* beam = new Beam;
		Archetype::Projectile* arch = const_cast<Archetype::Projectile*>(projarch());
		arch->load();
		beam->make_cobject(arch);
		arch->Release();

		CProjectile::CreateParms parms;
		parms.objectDB = clientObjDB;
		parms.ownerPlayer = clientID;
		parms.id = 0;
		parms.position = infos[i].position;
		parms.orientation = infos[i].orientation;
		parms.velocity = infos[i].velocity;
		parms.owner = equip->GetOwner()->get_id();
		beam->cbeam()->init(parms);

		bool player = false;
		Vector position;
		Vector velocity;
		if (owner == Space_GetPlayer())
		{
			player = true;
			launcher()->ComputeProjectilePosAndVelocity_OneBarrel(position, velocity, i, target);
		}
		else
		{
			velocity = parms.velocity;
		}
		beam->start(velocity, player);
		static_cast<Archetype::CliRoot*>(arch->cliObj)->load(true);
		ObjDB_Add(beam, false);
	}
}
