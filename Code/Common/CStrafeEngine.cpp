#include <DACOM/DACOM.h>

#include "Archetype.h"
#include "CShip.h"
#include "CStrafeEngine.h"
#include "PhySysIVP.h"

/*
 * CStrafeEngine.cpp
 *
 * A ship's strafe controller. The directions: 1 left (-x), 2 right (+x),
 * 3 up (+y), 4 down (-y); 0 none.
 */

CStrafeEngine::CStrafeEngine() : owner(nullptr), strafe(static_cast<StrafeDir>(0))
{
}

bool CStrafeEngine::EnableController()
{
	return ControlObject(owner);
}

// A new direction other than none wakes the controller.
void CStrafeEngine::SetStrafe(StrafeDir direction)
{
	if (direction != strafe)
	{
		strafe = direction;
		if (strafe != 0)
		{
			wakeup();
		}
	}
}

// While strafing each step draws the ship's strafe power from its thrust
// power and pushes the ship sideways with the strafe force; without the
// power the strafe stops.
void CStrafeEngine::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	if (strafe == 0)
	{
		return;
	}
	CShip* const ship = owner;
	const float usage = ship->shiparch()->strafePowerUsage * event->delta_time;
	const float power = ship->get_thrust_power();
	if (usage > power)
	{
		strafe = static_cast<StrafeDir>(0);
		return;
	}
	ship->set_thrust_power(power - usage);

	Vector force;
	switch (strafe)
	{
	case 1:
		force = -owner->get_orientation().get_i();
		break;
	case 2:
		force = owner->get_orientation().get_i();
		break;
	case 3:
		force = owner->get_orientation().get_j();
		break;
	case 4:
		force = -owner->get_orientation().get_j();
		break;
	default:
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "No strafe direction!");
		return;
	}
	force *= owner->shiparch()->strafeForce;
	push(force, event->delta_time);
}
