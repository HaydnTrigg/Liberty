#pragma once

#ifndef CEREPAIRDROID_H
#define CEREPAIRDROID_H

#include "CInternalEquip.h"
#include "Common.h"

/*
 * CERepairDroid.h
 *
 * Nanobots that repair the hull and the collision groups of their owner.
 */

namespace Archetype
{
	struct RepairDroid;
}

class COMMON_DEC CERepairDroid : public CInternalEquip
{
public:
	CERepairDroid(CEqObj* owner, unsigned short id, const Archetype::RepairDroid* archetype, bool temporary);
	virtual ~CERepairDroid();

	virtual float GetHitPoints() const
	{
		return hit_points;
	}

	const Archetype::RepairDroid* RepairDroidArch() const;
	virtual void SetHitPoints(float hit_pts);

	static CERepairDroid* cast(CEquip* equip);
	static const CERepairDroid* cast(const CEquip* equip);

protected:
	float hit_points;
};

#endif // CEREPAIRDROID_H
