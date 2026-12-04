#pragma once

#ifndef CESHIELD_H
#define CESHIELD_H

#include <vector>

#include "CAttachedEquip.h"
#include "Common.h"
#include "DamageEntry.h"

/*
 * CEShield.h
 *
 * The shield of a ship: the hit points the shield generators feed (AddGen /
 * RemGen), how much of each weapon type's damage it takes, and the time it
 * stays down once it has gone offline.
 */

class CEShieldGenerator;
class CEShieldIntruderChecker;
struct ID_String;

namespace Archetype
{
	struct Shield;
	struct ShieldGenerator;
}

class COMMON_DEC CEShield : public CAttachedEquip
{
	friend class CEShieldGenerator;

public:
	CEShield(CEqObj* owner, unsigned short id, const Archetype::Shield* archetype, bool temporary);
	virtual ~CEShield();

	virtual bool Activate(bool on);
	void AttachIntruderChecker();
	virtual bool Connect(const char* hardpoint);
	virtual void Destroy();
	void DestroyIntruderChecker();

	virtual bool GetEquipDesc(EquipDesc& desc) const
	{
		return false;
	}

	virtual float GetHitPoints() const
	{
		return hitPoints;
	}

	virtual float GetMaxHitPoints() const
	{
		return maxHitPoints;
	}

	float GetOfflineThreshold() const
	{
		return offlineThreshold;
	}

	float GetOfflineRebuildTime() const
	{
		return offlineRebuildTime;
	}

	float GetWeaponModifier(const ID_String& weapon_type) const;
	virtual bool IsFunctioning() const;

	virtual bool IsLootable() const
	{
		return false;
	}

	virtual void SetFate(DamageEntry::SubObjFate fate);
	virtual void SetHitPoints(float hit_pts);
	const Archetype::Shield* ShieldArch() const;
	void ShieldBatteryBoost(float amount);

	const Archetype::ShieldGenerator* ShieldGenArch() const
	{
		return shieldGenArch;
	}

	virtual bool Update(float delta, unsigned int flags);

	static CEShield* cast(CEquip* equip);
	static const CEShield* cast(const CEquip* equip);

protected:
	bool Activate_Internal(bool on);
	void AddGen(CEShieldGenerator* generator);
	bool CanActivate() const;
	virtual void Disconnect();
	void RemGen(CEShieldGenerator* generator);

public:
	bool online;							// the shield is up (Update raises it again once rebuildTime has passed)
	float hitPoints;
	double rebuildTime;						// Update compares it with the clock; ShieldBatteryBoost clears it
	std::vector<CEShieldGenerator*> generators;	// AddGen / RemGen; Destroy unlinks them
	const Archetype::ShieldGenerator* shieldGenArch;
	float offlineThreshold;
	float offlineRebuildTime;
	float maxHitPoints;
	CEShieldIntruderChecker* intruderChecker;	// AttachIntruderChecker / DestroyIntruderChecker
};

#endif // CESHIELD_H
