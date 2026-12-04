#pragma once

#ifndef CECARGO_H
#define CECARGO_H

#include "CInternalEquip.h"
#include "Common.h"

/*
 * CECargo.h
 *
 * A stack of goods in a ship's hold, or in a cargo pod (its container;
 * CECargoPod's FillPod / EmptyPod set it).
 */

class CECargoPod;
struct CacheString;

class COMMON_DEC CECargo : public CInternalEquip
{
	friend class CECargoPod;

public:
	virtual unsigned int GetType() const;
	virtual void Init(float hit_pts, unsigned int count, const CacheString& hardpoint);

	CECargo(CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype, bool temporary);
	virtual ~CECargo();

	void AddToStack(unsigned int units, float hit_pts);
	virtual void Destroy();

	const CECargoPod* GetContainer() const
	{
		return container;
	}

	unsigned int GetCount() const
	{
		return count;
	}

	float GetDecayDamagePerSecond() const;
	virtual bool GetEquipDesc(EquipDesc& desc) const;
	virtual float GetHitPoints() const;
	virtual bool IsDestroyed() const;
	void RemoveFromStack(unsigned int units);
	void SetCount(unsigned int units);
	virtual void SetHitPoints(float hit_pts);

	static CECargo* cast(CEquip* equip);
	static const CECargo* cast(const CEquip* equip);

protected:
	CECargoPod* container;
	float hit_points;
	unsigned int count;
};

#endif // CECARGO_H
