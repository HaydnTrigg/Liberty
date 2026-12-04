#include <math.h>
#include <stdint.h>
#include <stdio.h>

#include <EngBase/IHardpoint.h>

#include "Archetype.h"
#include "CEEngine.h"
#include "CShip.h"
#include "Common.h"
#include "EngineEquipConsts.h"
#include "ExhaustNozzleInfo.h"

/*
 * CEEngine.cpp
 *
 * A ship's engine: thrust, the cruise drive and the exhaust nozzles; its
 * controller pushes the ship. The engine tuning values (EngineEquipConsts)
 * live here; the constants file sets those without a value.
 */

namespace EngineEquipConsts
{
	float CRUISING_SPEED = 300.0f;
	float CRUISE_ACCEL_TIME = 5.0f;
	float CRUISE_DRAG = 3.0f;
	float MAX_DELTA_FX_THROTTLE = 0.1f;
	float MAX_ENGINE_FX_THROTTLE = 0.9f;

	float CRUISE_DISRUPT_TIME = 0.0f;
	float THROTTLE_STEADY_TIME = 0.0f;
	float THROTTLE_ATTEN_MOD_RANGE = 0.0f;
	float DELTA_THROTTLE_ATTEN_MOD_CHANGING = 0.0f;
	float DELTA_THROTTLE_ATTEN_MOD_STEADY = 0.0f;
	float CRUISE_STEADY_TIME = 0.0f;
	float DELTA_CRUISE_ATTEN_MOD_STEADY = 0.0f;
	float CRUISE_ATTEN_MOD_RANGE = 0.0f;
}

namespace
{
	// The states of the cruise drive (INotify::CRUISE_STATE).
	enum CruiseState
	{
		CRUISE_OFF = 0,
		CRUISE_DISRUPTED = 1,
		CRUISE_CHARGING = 2,
		CRUISE_CHARGED = 3,
	};
}

// The nozzle's frame in object space, if it is on a hardpoint.
bool ExhaustNozzleInfo::GetHardpointOffset_NS(Transform& offset) const
{
	if (subObjID == SUBOBJ_ID_NONE)
	{
		return false;
	}
	offset.set_orientation(orientation);
	offset.set_position(position);
	return true;
}

// One nozzle per HpEngine0<n> hardpoint the ship has (n up to the ship's
// num_exhaust_nozzles); the engine is switched on.
CEEngine::CEEngine(CShip* ship, unsigned short id, const Archetype::Engine* archetype, bool temporary) :
	CInternalEquip(ENGINE_TYPE, ship, id, archetype, temporary), lastThrottle(0.0f), cruiseAccelTimeElapsed(0.0f),
	cruiseChargeTimeElapsed(0.0f), cruiseEngaged(false)
{
	CacheString hp_name;
	INSTANCE_INDEX hardpoint = -1;
	const int count = ship->shiparch()->numExhaustNozzles;
	for (int i = 1; i <= count; i++)
	{
		BuildNozzleHPName(i, hp_name);
		HardpointInfo info;
		if (FindHardpoint_OS(owner->get_index(), hp_name.get_string(), hardpoint, info))
		{
			ExhaustNozzleInfo nozzle;
			nozzle.subObjID = ship->inst_to_subobj_id(hardpoint);
			nozzle.number = i;
			nozzle.hardpoint = hardpoint;
			nozzle.orientation = info.orientation;
			nozzle.position = info.point;
			nozzles.push_back(nozzle);
		}
	}
	Activate(true);
}

CEEngine::~CEEngine()
{
	Destroy();
}

const Archetype::Engine* CEEngine::EngineArch() const
{
	return static_cast<const Archetype::Engine*>(archetype);
}

CEEngine* CEEngine::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == ENGINE_TYPE)
	{
		return static_cast<CEEngine*>(equip);
	}
	return nullptr;
}

const CEEngine* CEEngine::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

void CEEngine::BuildNozzleHPName(int number, CacheString& name)
{
	char buffer[32];
	sprintf(buffer, "HpEngine0%d", number);
	name.value = StringAlloc(buffer, false);
}

// An engine works while it has a nozzle left (or cannot lose them) and its
// controller is on.
bool CEEngine::IsFunctioning() const
{
	const bool thrust = nozzles.size() == 0 ? EngineArch()->indestructible : true;
	return CEquip::IsFunctioning() && IsControllerEnabled() && thrust;
}

// Switching the engine off ends the cruise; the controller follows the
// state.
bool CEEngine::Activate(bool on)
{
	if (!on)
	{
		EngageCruise(false, false);
	}
	const bool active = CEquip::Activate(on);
	if (active)
	{
		EnableController();
	}
	else
	{
		DisableController();
	}
	return active;
}

// The cruise charge time runs (charging again when a disruption has worn
// off, charged when the charge time is reached); a disruption wears off
// while the cruise is off. A new throttle wakes the controller.
bool CEEngine::Update(float delta, unsigned int flags)
{
	if (IsFunctioning())
	{
		if (cruiseEngaged)
		{
			if (cruiseChargeTimeElapsed < EngineArch()->cruiseChargeTime)
			{
				const float elapsed = cruiseChargeTimeElapsed;
				cruiseChargeTimeElapsed += delta;
				if (elapsed < 0.0f)
				{
					if (cruiseChargeTimeElapsed >= 0.0f)
					{
						int state = EngineArch()->cruiseChargeTime > 0.0f ? CRUISE_CHARGING : CRUISE_CHARGED;
						Notify(INotify::CRUISE_STATE, &state);
					}
				}
				else
				{
					const float charge_time = EngineArch()->cruiseChargeTime;
					if (elapsed < charge_time && cruiseChargeTimeElapsed >= charge_time)
					{
						int state = CRUISE_CHARGED;
						Notify(INotify::CRUISE_STATE, &state);
					}
				}
			}
		}
		else if (cruiseChargeTimeElapsed < 0.0f)
		{
			cruiseChargeTimeElapsed += delta;
			if (cruiseChargeTimeElapsed > 0.0f)
			{
				cruiseChargeTimeElapsed = 0.0f;
			}
		}

		if ((flags & CObject::NO_DYNAMICS) == 0)
		{
			const float throttle = CShip::cast(owner)->get_throttle();
			if (throttle != lastThrottle && throttle != 0.0f)
			{
				wakeup();
				lastThrottle = throttle;
			}
		}
	}
	return CEquip::Update(delta, flags);
}

// The nozzles of a destroyed group are gone (each announced with the
// group).
void CEEngine::NotifyArchGroupDestroyed(unsigned short group)
{
	std::vector<ExhaustNozzleInfo>::iterator it = nozzles.begin();
	while (it != nozzles.end())
	{
		if (it->subObjID == group)
		{
			it = nozzles.erase(it);
			Notify(INotify::ARCH_GROUP_DESTROYED, reinterpret_cast<void*>(static_cast<uintptr_t>(group)));
		}
		else
		{
			++it;
		}
	}
}

// An active engine controls its owner.
bool CEEngine::EnableController()
{
	if (IsActive())
	{
		return ControlObject(owner);
	}
	return false;
}

bool CEEngine::DisableController()
{
	return CPhysControllerEquip::DisableController();
}

bool CEEngine::IsControllerEnabled() const
{
	return CPhysControllerEquip::IsControllerEnabled();
}

float CEEngine::GetLinearDrag() const
{
	return EngineArch()->linearDrag;
}

// Reverse thrust is the reverse fraction of the force.
float CEEngine::GetThrust(float throttle) const
{
	if (throttle < 0.0f)
	{
		throttle *= EngineArch()->reverseFraction;
	}
	return throttle * EngineArch()->maxForce;
}

// Nothing while the engine does not work.
float CEEngine::GetPowerDraw(float throttle) const
{
	if (IsFunctioning())
	{
		return fabsf(throttle) * EngineArch()->powerUsage;
	}
	return 0.0f;
}

float CEEngine::GetCruiseDrag() const
{
	return GetLinearDrag() + EngineEquipConsts::CRUISE_DRAG;
}

// What holds the ship at cruising speed against its linear drag.
float CEEngine::GetCruiseThrust(float throttle) const
{
	return CShip::cast(owner)->get_linear_drag() * EngineEquipConsts::CRUISING_SPEED * throttle;
}

float CEEngine::GetCruisePowerDraw() const
{
	return EngineArch()->cruisePowerUsage;
}

// Engaging sets full throttle and starts the charge (at once: charged); the
// acceleration ramp starts at the share of the cruise thrust the engine's own
// full thrust makes. Disengaging (at once: a disruption, which has to wear
// off before the next charge) stops it; as shipped it also sets full
// throttle. The engine reports the state and wakes its controller.
bool CEEngine::EngageCruise(bool on, bool instant)
{
	if (!IsActive() || cruiseEngaged == on)
	{
		return cruiseEngaged;
	}
	cruiseEngaged = on;
	if (on)
	{
		CShip::cast(owner)->set_throttle(1.0f);
		if (instant)
		{
			cruiseChargeTimeElapsed = GetCruiseChargeTime();
			int state = CRUISE_CHARGED;
			Notify(INotify::CRUISE_STATE, &state);
			wakeup();
			return cruiseEngaged;
		}

		const float thrust = GetThrust(1.0f);
		const float cruise_thrust = GetCruiseThrust(1.0f);
		cruiseAccelTimeElapsed = EngineEquipConsts::CRUISE_ACCEL_TIME * thrust / cruise_thrust;
		if (cruiseChargeTimeElapsed >= 0.0f)
		{
			int state = CRUISE_CHARGING;
			Notify(INotify::CRUISE_STATE, &state);
			wakeup();
			return cruiseEngaged;
		}
	}
	else
	{
		CShip::cast(owner)->set_throttle(1.0f);
		if (instant)
		{
			cruiseChargeTimeElapsed = -EngineEquipConsts::CRUISE_DISRUPT_TIME;
			int state = CRUISE_DISRUPTED;
			Notify(INotify::CRUISE_STATE, &state);
		}
		else
		{
			if (cruiseChargeTimeElapsed > 0.0f)
			{
				cruiseChargeTimeElapsed = 0.0f;
			}
			int state = CRUISE_OFF;
			Notify(INotify::CRUISE_STATE, &state);
		}
		cruiseAccelTimeElapsed = 0.0f;
	}
	wakeup();
	return cruiseEngaged;
}

// The engine pushes the ship along its z axis while the ship has the power
// for the step: while the cruise charges the normal thrust at the cruise
// power draw, then the cruise thrust ramped up over CRUISE_ACCEL_TIME.
void CEEngine::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	if (!IsFunctioning())
	{
		return;
	}
	CShip* const ship = CShip::cast(owner);
	float thrust;
	float draw;
	if (cruiseEngaged)
	{
		if (cruiseChargeTimeElapsed < EngineArch()->cruiseChargeTime)
		{
			thrust = GetThrust(ship->get_throttle());
		}
		else
		{
			cruiseAccelTimeElapsed += event->delta_time;
			float ramp = 1.0f;
			if (cruiseAccelTimeElapsed < EngineEquipConsts::CRUISE_ACCEL_TIME)
			{
				ramp = cruiseAccelTimeElapsed / EngineEquipConsts::CRUISE_ACCEL_TIME;
			}
			thrust = GetCruiseThrust(ship->get_throttle()) * ramp;
		}
		draw = GetCruisePowerDraw();
	}
	else
	{
		const float throttle = ship->get_throttle();
		draw = GetPowerDraw(throttle);
		thrust = GetThrust(throttle);
	}

	const float power = ship->get_power() - draw * event->delta_time;
	if (power >= 0.0f)
	{
		ship->set_power(power);
		if (thrust != 0.0f)
		{
			push(ship->get_orientation().get_k(), -(thrust * event->delta_time));
		}
	}
}
