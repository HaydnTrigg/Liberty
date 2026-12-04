#pragma once

#ifndef CEENGINE_H
#define CEENGINE_H

#include <vector>

#include "Archetype.h"
#include "CInternalEquip.h"
#include "CPhysControllerEquip.h"
#include "Common.h"
#include "ExhaustNozzleInfo.h"

/*
 * CEEngine.h
 *
 * A ship's engine: thrust, the cruise drive, and the exhaust nozzles (one
 * per HpEngine hardpoint of the ship). Its controller part (the
 * CPhysControllerEquip at +0x20) pushes the ship.
 */

struct CShip;
struct CacheString;

class COMMON_DEC CEEngine : public CInternalEquip, public CPhysControllerEquip
{
public:
	CEEngine(CShip* owner, unsigned short id, const Archetype::Engine* archetype, bool temporary);
	virtual ~CEEngine();

	virtual bool Activate(bool on);
	static void BuildNozzleHPName(int number, CacheString& name);
	virtual bool DisableController();
	virtual bool EnableController();
	bool EngageCruise(bool on, bool disrupted);
	const Archetype::Engine* EngineArch() const;

	bool IsCruiseEngaged() const
	{
		return cruiseEngaged;
	}

	float GetCruiseChargeTime() const
	{
		return EngineArch()->cruiseChargeTime;
	}

	float GetCruiseChargeTimeElapsed() const
	{
		return cruiseChargeTimeElapsed;
	}

	float GetCruiseDrag() const;
	float GetCruisePowerDraw() const;
	float GetCruiseThrust(float throttle) const;
	float GetLinearDrag() const;
	float GetPowerDraw(float throttle) const;
	float GetThrust(float throttle) const;
	virtual bool IsControllerEnabled() const;
	virtual bool IsFunctioning() const;
	virtual void NotifyArchGroupDestroyed(unsigned short group);

	const std::vector<ExhaustNozzleInfo>& NozzleInfos() const
	{
		return nozzles;
	}

	virtual bool Update(float delta, unsigned int flags);

	static CEEngine* cast(CEquip* equip);
	static const CEEngine* cast(const CEquip* equip);

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

public:
	std::vector<ExhaustNozzleInfo> nozzles;	// one per exhaust hardpoint of the ship
	float lastThrottle;						// the ship's throttle when the controller was last woken (Update)
	float unknown48;						// (not initialised)
	float cruiseAccelTimeElapsed;			// the time spent accelerating to the cruising speed
	float cruiseChargeTimeElapsed;			// GetCruiseChargeTimeElapsed; below 0: disrupted
	bool cruiseEngaged;						// IsCruiseEngaged
};

#endif // CEENGINE_H
