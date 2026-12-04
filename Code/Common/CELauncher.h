#pragma once

#ifndef CELAUNCHER_H
#define CELAUNCHER_H

#include <vector>

#include <x86math/3dMath.h>

#include "CAttachedEquip.h"
#include "Common.h"
#include "ProjLaunchInfo.h"

/*
 * CELauncher.h
 *
 * Equipment that launches projectiles: the guns, the mine droppers and the
 * countermeasure droppers. Fire() launches when CanFire() allows it (power,
 * ammunition, refire delay ...); ComputeLaunchInfo() says where the
 * projectiles of a shot go, one per barrel (the fire hardpoints HpFire01 -
 * HpFire08 that Connect finds).
 */

namespace Archetype
{
	struct Launcher;
	struct Projectile;
}

// The result of Fire / CanFire.
enum FireResult : int
{
	FIRE_OBJECT_DESTROYED = 0,
	FIRE_OBJECT_DISABLED,
	FIRE_REFIRE_DELAY,
	FIRE_AMMO_REQUIREMENTS,
	FIRE_POWER_REQUIREMENTS,
	FIRE_GUN_ANGLE,
	FIRE_CRUISE_ACTIVE,
	FIRE_TRADELANE,
	FIRE_CLOAK_ACTIVE,
	FIRE_SUCCESS,
};

class COMMON_DEC CELauncher : public CAttachedEquip
{
public:
	// One fire hardpoint (a free one holds -1).
	struct Barrel
	{
		INSTANCE_INDEX hardpoint;						// the hardpoint's index (FindHardpoint_OS)
		Matrix orientation;					// the hardpoint's (from its HardpointInfo)
		Vector position;
	};

	virtual FireResult Fire(const Vector& target);
	virtual void ConsumeFireResources();
	virtual void ComputeLaunchInfo(std::vector<ProjLaunchInfo>& launches, const Vector& target) const;
	virtual float GetPowerDrawPerFire() const;
	virtual int GetAmmoCount() const;
	virtual bool AmmoNeedsMet() const;

protected:
	virtual void ComputeLaunchInfo_OneBarrel(ProjLaunchInfo& launch, int barrel, const Vector& target) const;
	virtual FireResult CanFire(const Vector& target) const;
	virtual bool PowerNeedsMet() const;
	virtual void DrawPower(int count);
	virtual void DrawAmmoFromCargo(int count);
	virtual bool RefireDelayElapsed() const;

public:
	virtual ~CELauncher();

	void ComputeProjectilePosAndVelocity_OneBarrel(Vector& position, Vector& velocity, int barrel, const Vector& target) const;
	virtual bool Connect(const char* hardpoint);
	Vector GetAvgBarrelDirWS() const;
	Vector GetAvgBarrelPosWS() const;
	Vector GetBarrelDirWS(unsigned int barrel) const;
	const Barrel* GetBarrelInfo(unsigned int barrel) const;
	Vector GetBarrelPosWS(unsigned int barrel) const;
	unsigned int GetProjectilesPerFire() const;
	virtual void GetStatus(EquipStatus& status) const;
	virtual bool IsDisabled() const;
	const Archetype::Launcher* LauncherArch() const;

	const Archetype::Projectile* ProjectileArch() const
	{
		return projectileArch;
	}

	virtual bool Update(float delta, unsigned int flags);

	static CELauncher* cast(CEquip* equip);
	static const CELauncher* cast(const CEquip* equip);

protected:
	CELauncher(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Launcher* archetype, bool temporary);

	virtual void Disconnect();

public:
	Archetype::Projectile* projectileArch;	// (not const: the destructor releases it)
	float timeSinceFire;					// Update counts it up to 10000, Fire restarts it
	std::vector<Barrel> barrels;
};

#endif // CELAUNCHER_H
