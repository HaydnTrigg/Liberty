#include "Archetype.h"
#include "CEThruster.h"
#include "CShip.h"
#include "ID_String.h"
#include "PhySysIVP.h"
#include "ThrusterEquipConsts.h"

/*
 * CEThruster.cpp
 *
 * A thruster pushes its ship forward on the ship's thrust power. The
 * thruster tuning values (ThrusterEquipConsts) live here; the constants file
 * reads them.
 */

float ThrusterEquipConsts::MAX_VOLUME_FORCE = 20000.0f;
float ThrusterEquipConsts::MIN_VOLUME_FORCE = 5000.0f;
float ThrusterEquipConsts::INSIDE_CONE_ANGLE = 60.0f;
float ThrusterEquipConsts::OUTSIDE_CONE_ANGLE = 220.0f;
float ThrusterEquipConsts::OUTSIDE_CONE_ATTENUATION = -10.0f;
ID_String ThrusterEquipConsts::INTERIOR_SOUND_NAME("interior_thruster_sound");
ID_String ThrusterEquipConsts::EXTERIOR_SOUND_NAME("exterior_thruster_sound");

// The thruster controls its owner from the start.
CEThruster::CEThruster(CEqObj* owner, unsigned short id, const Archetype::Thruster* archetype, bool temporary) :
	CAttachedEquip(THRUSTER_TYPE, owner, id, archetype, temporary), couldThrust(false)
{
	EnableController();
}

CEThruster::~CEThruster()
{
	Destroy();
}

CEThruster* CEThruster::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == THRUSTER_TYPE)
	{
		return static_cast<CEThruster*>(equip);
	}
	return nullptr;
}

const CEThruster* CEThruster::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// An activated thruster wakes its controller; a deactivated one stops
// thrusting.
bool CEThruster::Activate(bool on)
{
	const bool result = CEquip::Activate(on);
	if (result)
	{
		wakeup();
	}
	else
	{
		couldThrust = false;
	}
	return result;
}

bool CEThruster::EnableController()
{
	return ControlObject(owner);
}

bool CEThruster::DisableController()
{
	return CPhysControllerEquip::DisableController();
}

bool CEThruster::IsControllerEnabled() const
{
	return CPhysControllerEquip::IsControllerEnabled();
}

float CEThruster::GetThrust() const
{
	return ThrusterArch()->maxForce;
}

float CEThruster::GetPowerDraw() const
{
	return ThrusterArch()->powerUsage;
}

bool CEThruster::CouldThrust() const
{
	return couldThrust;
}

// Each simulation step a functioning thruster draws its power from the
// ship's thrust power and pushes the ship forward (-z) with its force;
// without the power it reports NOT_ENOUGH_POWER.
void CEThruster::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	couldThrust = false;
	if (!IsFunctioning())
	{
		return;
	}
	CShip* const ship = CShip::cast(owner);
	const float power = GetPowerDraw() * event->delta_time;
	const float available = ship->get_thrust_power();
	if (power <= available)
	{
		ship->set_thrust_power(available - power);
		push(-owner->get_orientation().get_k(), GetThrust() * event->delta_time);
		couldThrust = true;
	}
	else
	{
		Notify(INotify::NOT_ENOUGH_POWER, nullptr);
	}
}
