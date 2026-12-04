#include <algorithm>

#include <Common/Archetype.h>
#include <Common/CArchGroup.h>
#include <Common/CArchGroupManager.h>
#include <Common/CArchGrpTraverser.h>
#include <Common/CAttachedEquip.h>
#include <Common/CECounterMeasureDropper.h>
#include <Common/CEGun.h>
#include <Common/CEMineDropper.h>
#include <Common/CERepairDroid.h>
#include <Common/CEqObj.h>
#include <Common/CEquipTraverser.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/ProjLaunchInfo.h>
#include <Common/TractorArm.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/EqObj.h"
#include "Space/ProjectileLaunch.h"
#include "Space/SpaceDefs.h"
#include "Space/SrvCounterMeasureDropper.h"
#include "Space/SrvGun.h"
#include "Space/SrvMineDropper.h"
#include "Space/SrvRepairDroid.h"
#include "Space/SrvThruster.h"
#include "Space/SrvTractor.h"

/*
 * ServerEquip.cpp
 *
 * The server side of the equipment: the plain one, the thrusters, the repair
 * droid, the tractor and the launchers (guns, mine and countermeasure
 * droppers), which turn the shots of the objects into objects of the star
 * system.
 */

namespace
{
	// How often a repair droid repairs (seconds).
	const float REPAIR_INTERVAL = 2.0f;

	// Where a shot without a target goes: far ahead of the barrels.
	Vector ForwardTarget(CEquip* equip)
	{
		const CELauncher* launcher = static_cast<CELauncher*>(equip);
		Vector direction = launcher->GetAvgBarrelDirWS();
		direction.resize(1.0e10f);
		return launcher->GetAvgBarrelPosWS() + direction;
	}

	// Where each projectile of a shot goes.
	std::vector<ProjLaunchInfo> LaunchInfo(const CELauncher* launcher, const Vector& target)
	{
		std::vector<ProjLaunchInfo> launches;
		launcher->ComputeLaunchInfo(launches, target);
		return launches;
	}

	// A launch record of the owner of a launcher, for each projectile.
	template <class Launch>
	void FillLaunch(Launch& launch, const ProjLaunchInfo& info)
	{
		launch.position = info.position;
		launch.orientation = info.orientation;
		launch.velocity = info.velocity;
	}
}

//-----------------------------------------------------------------------------
// ServerEquip
//-----------------------------------------------------------------------------

ServerEquip::ServerEquip(CEquip* equip, EqObj* owner) : equip(equip), owner(owner)
{
	equip->ConnectServerEquip(this);
}

ServerEquip::~ServerEquip()
{
	if (equip != nullptr)
	{
		equip->NotifyDisconnecting(this);
	}
}

bool ServerEquip::update(float)
{
	return equip != nullptr;
}

void ServerEquip::notify(Event event, void*)
{
	if (event == EQUIP_DISCONNECTING)
	{
		equip->NotifyDisconnecting(this);
		equip = nullptr;
	}
}

//-----------------------------------------------------------------------------
// SrvThruster
//-----------------------------------------------------------------------------

void SrvThruster::notify(Event event, void* data)
{
	if (event != NOT_ENOUGH_POWER)
	{
		ServerEquip::notify(event, data);
		return;
	}

	if (owner->csimple()->GetOwnerPlayer() == 0)
	{
		owner->toggle_thrusters(false, 0);
	}
}

//-----------------------------------------------------------------------------
// SrvTractor
//-----------------------------------------------------------------------------

void SrvTractor::notify(Event event, void* data)
{
	if (event == TRACTORED_LOOT_ARRIVED)
	{
		CLoot* loot = static_cast<TractorArm*>(data)->GetTarget();
		if (loot != nullptr)
		{
			// As much as the hold has room for.
			const int count = CObjectCast<CShip>(owner)->get_space_for_cargo_type(loot->contents_arch());
			if (count != 0)
			{
				GameObject* object = owner->starSystem->find(loot->get_id(), OBJ_LOOT);
				if (object != nullptr && !object->is_dead())
				{
					owner->starSystem->tractor_in(object, owner, count, equip->GetID());
				}
			}
		}
	}

	ServerEquip::notify(event, data);
}

//-----------------------------------------------------------------------------
// SrvRepairDroid
//-----------------------------------------------------------------------------

bool SrvRepairDroid::update(float delta)
{
	CERepairDroid* droid = static_cast<CERepairDroid*>(equip);
	if (droid == nullptr)
	{
		return false;
	}

	if (!droid->IsActive())
	{
		return true;
	}

	if (target == SUBOBJ_ID_NONE)
	{
		target = find_target();
	}
	if (target == SUBOBJ_ID_NONE)
	{
		return true;
	}

	timer += delta;
	if (timer <= REPAIR_INTERVAL)
	{
		return true;
	}

	CEqObj* eqobj = equip->GetOwner();
	float relativeHealth;
	float hitPts;
	if (!eqobj->get_sub_obj_relative_health(target, relativeHealth) || relativeHealth >= 1.0f ||
		!eqobj->get_sub_obj_hit_pts(target, hitPts))
	{
		// Repaired, or gone: the next part.
		target = SUBOBJ_ID_NONE;
		timer = 0.0f;
		return true;
	}

	DamageList damage;
	damage.set_cause(DC_REPAIR);
	damage.set_inflictor_id(owner->get_id());
	damage.set_inflictor_owner_player(owner->csimple()->GetOwnerPlayer());

	// The droid spends its own hit points on the repair.
	const float repair = droid->RepairDroidArch()->repairRate * timer;
	damage.add_damage_entry(droid->GetID(), (std::max)(droid->GetHitPoints() - repair, 0.0f), DamageEntry::SOF_ALIVE);

	float maxHitPts = 0.0f;
	if (relativeHealth > 0.0f)
	{
		maxHitPts = hitPts / relativeHealth;
	}
	else
	{
		eqobj->get_sub_obj_max_hit_pts(target, maxHitPts);
	}
	damage.add_damage_entry(target, (std::min)(repair + hitPts, maxHitPts), DamageEntry::SOF_ALIVE);

	owner->apply_damage_list(damage);
	timer = 0.0f;
	return true;
}

unsigned short SrvRepairDroid::find_target() const
{
	float lowest = 1.0f;
	unsigned short part = SUBOBJ_ID_NONE;
	const CEqObj* eqobj = equip->GetOwner();

	CEquipTraverser traverser;
	for (const CEquip* e = eqobj->equipManager.Traverse(traverser); e != nullptr; e = eqobj->equipManager.Traverse(traverser))
	{
		if (CAttachedEquip::cast(e) != nullptr && e->GetType() != EQUIP_SHIELD)
		{
			const float health = e->GetRelativeHealth();
			if (health < lowest)
			{
				lowest = health;
				part = e->GetID();
			}
		}
	}

	CArchGrpTraverser groups;
	for (const CArchGroup* group = eqobj->archGroupManager.Traverse(groups); group != nullptr;
		group = eqobj->archGroupManager.Traverse(groups))
	{
		const float health = group->GetRelativeHealth();
		if (health < lowest)
		{
			lowest = health;
			part = group->GetID();
		}
	}

	return part;
}

//-----------------------------------------------------------------------------
// SrvLauncher
//-----------------------------------------------------------------------------

bool SrvLauncher::fire_forward(unsigned int)
{
	return fire(ForwardTarget(equip));
}

bool SrvLauncher::can_fire_remote(const Vector&)
{
	if (equip == nullptr || equip->IsDestroyed() || owner->is_dead())
	{
		return false;
	}

	CELauncher* launcher = static_cast<CELauncher*>(equip);
	++shots;
	if (!SinglePlayer())
	{
		if (!launcher->AmmoNeedsMet())
		{
			return false;
		}

		launcher->ConsumeFireResources();
	}

	// A player's ammunition leaves its cargo.
	const unsigned int client = owner->csimple()->GetOwnerPlayer();
	const unsigned int ship = owner->get_id();
	if (Players.is_valid_ship_owner(client, ship))
	{
		const Archetype::Projectile* projectile = launcher->ProjectileArch();
		if (projectile->requiresAmmo)
		{
			const unsigned int count = launcher->GetProjectilesPerFire();
			Players[client].remove_cargo(projectile->get_id(), count, 1.0f, false);
		}
	}
	return true;
}

//-----------------------------------------------------------------------------
// SrvMineDropper
//-----------------------------------------------------------------------------

bool SrvMineDropper::fire(const Vector& target)
{
	if (equip == nullptr || equip->IsDestroyed() || owner->is_dead())
	{
		return false;
	}

	CEMineDropper* dropper = static_cast<CEMineDropper*>(equip);
	if (dropper->Fire(target) != FIRE_SUCCESS)
	{
		return false;
	}
	dropper->ConsumeFireResources();
	++shots;
	launch(target);
	return true;
}

bool SrvMineDropper::fire_remote(const Vector& target)
{
	if (!can_fire_remote(target))
	{
		return false;
	}
	launch(target);
	return true;
}

void SrvMineDropper::launch(const Vector& target)
{
	CEMineDropper* dropper = static_cast<CEMineDropper*>(equip);

	MineLaunch mine;
	mine.ownerPlayer = owner->csimple()->GetOwnerPlayer();
	mine.ownerID = owner->get_id();
	mine.mine = dropper->MineArch();
	mine.launcherID = equip->GetID();

	for (const ProjLaunchInfo& info : LaunchInfo(dropper, target))
	{
		FillLaunch(mine, info);
		owner->starSystem->launch_mine(mine);
	}
}

//-----------------------------------------------------------------------------
// SrvCounterMeasureDropper
//-----------------------------------------------------------------------------

void SrvCounterMeasureDropper::notify(Event event, void* data)
{
	if (event != COUNTERMEASURE_AUTOFIRE)
	{
		ServerEquip::notify(event, data);
		return;
	}

	if (owner->csimple()->GetOwnerPlayer() == 0)
	{
		const unsigned short id = equip->GetID();
		owner->fire_weapons(&id, 1, nullptr, -1);
	}
}

bool SrvCounterMeasureDropper::fire(const Vector& target)
{
	if (equip == nullptr || equip->IsDestroyed() || owner->is_dead())
	{
		return false;
	}

	CECounterMeasureDropper* dropper = static_cast<CECounterMeasureDropper*>(equip);
	if (dropper->Fire(target) != FIRE_SUCCESS)
	{
		return false;
	}
	dropper->ConsumeFireResources();
	++shots;
	launch(target);
	return true;
}

bool SrvCounterMeasureDropper::fire_remote(const Vector& target)
{
	if (!can_fire_remote(target))
	{
		return false;
	}
	launch(target);
	return true;
}

void SrvCounterMeasureDropper::launch(const Vector& target)
{
	CECounterMeasureDropper* dropper = static_cast<CECounterMeasureDropper*>(equip);

	CounterMeasureLaunch counterMeasure;
	counterMeasure.ownerPlayer = owner->csimple()->GetOwnerPlayer();
	counterMeasure.ownerID = owner->get_id();
	counterMeasure.counterMeasure = dropper->CounterMeasureArch();
	counterMeasure.launcherID = equip->GetID();

	for (const ProjLaunchInfo& info : LaunchInfo(dropper, target))
	{
		FillLaunch(counterMeasure, info);
		owner->starSystem->launch_countermeasure(counterMeasure);
	}
}

//-----------------------------------------------------------------------------
// SrvGun
//-----------------------------------------------------------------------------

bool SrvGun::fire(const Vector& target)
{
	if (equip == nullptr || equip->IsDestroyed() || owner->is_dead())
	{
		return false;
	}

	CEGun* gun = static_cast<CEGun*>(equip);
	if (gun->Fire(target) != FIRE_SUCCESS)
	{
		return false;
	}
	gun->ConsumeFireResources();
	++shots;

	// A missile is an object of the star system; bullets only on a
	// multiplayer server (in single player the client has them).
	if (gun->MunitionArch()->seeker != Archetype::Munition::SeekerType::None)
	{
		launch_munitions(target);
	}
	else if (!SinglePlayer())
	{
		launch_projectiles(target);
	}
	return true;
}

bool SrvGun::fire_forward(unsigned int client)
{
	Vector target = ForwardTarget(equip);
	const bool fired = fire(target);

	StarSystem* system = owner->get_system();
	if (fired && system != nullptr)
	{
		// A multiplayer client gets the target position relative to the
		// gun's target.
		if (!SinglePlayer())
		{
			CSimple* object = nullptr;
			unsigned short part = SUBOBJ_ID_NONE;
			static_cast<CEGun*>(equip)->GetTarget(object, part);
			if (object != nullptr)
			{
				target = object->get_transform().inverse_rotate_translate(target);
			}
		}

		std::vector<unsigned short> guns;
		guns.push_back(equip->GetID());
		system->guns_fired(owner->get_id(), guns, target, client);
	}
	return fired;
}

bool SrvGun::fire_remote(const Vector& target)
{
	if (!can_fire_remote(target))
	{
		return false;
	}

	if (static_cast<CEGun*>(equip)->MunitionArch()->seeker != Archetype::Munition::SeekerType::None)
	{
		launch_munitions(target);
	}
	return true;
}

void SrvGun::launch_munitions(const Vector& target)
{
	CEGun* gun = static_cast<CEGun*>(equip);

	MunitionLaunch munition;
	munition.ownerPlayer = owner->csimple()->GetOwnerPlayer();
	munition.ownerID = owner->get_id();
	munition.munition = gun->MunitionArch();
	munition.launcherID = equip->GetID();

	for (const ProjLaunchInfo& info : LaunchInfo(gun, target))
	{
		FillLaunch(munition, info);
		munition.targetID = info.target != nullptr ? info.target->get_id() : 0;
		munition.targetSubObj = info.targetSubObj;
		owner->starSystem->launch_munition(munition);
	}
}

void SrvGun::launch_projectiles(const Vector& target)
{
	CEGun* gun = static_cast<CEGun*>(equip);
	StarSystem* system = owner->starSystem;

	ProjectileLaunch projectile;
	projectile.ownerID = owner->get_id();
	projectile.munition = gun->MunitionArch();
	projectile.launcherID = equip->GetID();

	for (const ProjLaunchInfo& info : LaunchInfo(gun, target))
	{
		FillLaunch(projectile, info);
		system->launch_projectiles(projectile);
	}
}
