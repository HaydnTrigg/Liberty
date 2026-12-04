#include "Archetype.h"
#include "CNudgeEngine.h"
#include "CShip.h"
#include "PhySysIVP.h"

/*
 * CNudgeEngine.cpp
 *
 * A ship's nudge controller.
 */

const float CNudgeEngine::NUDGE_CHANGE_THRESHOLD = 0.0001f;

CNudgeEngine::CNudgeEngine() : owner(nullptr), active(false), nudgeVec(0.0f, 0.0f, 0.0f)
{
}

bool CNudgeEngine::Activate(bool on)
{
	active = on;
	return on;
}

void CNudgeEngine::SetOwner(CShip* ship)
{
	owner = ship;
}

bool CNudgeEngine::EnableController()
{
	return ControlObject(owner);
}

// A nudge that differs from the current one by more than
// NUDGE_CHANGE_THRESHOLD in some axis wakes the controller and is kept,
// scaled down to length 1 if longer.
void CNudgeEngine::SetNudgeVec(const Vector& nudge)
{
	if (nudgeVec.equal(nudge, NUDGE_CHANGE_THRESHOLD))
	{
		return;
	}
	wakeup();
	const float length = nudge.magnitude();
	nudgeVec = nudge;
	if (length > 1.0)
	{
		nudgeVec *= 1.0f / length;
	}
}

// While active, a nudge other than zero pushes the ship with its nudge
// force, the nudge turned by the ship's orientation.
void CNudgeEngine::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	if (IsActive() && nudgeVec.magnitude_squared() != 0.0f)
	{
		Vector force = owner->get_transform().rotate(nudgeVec);
		force *= owner->shiparch()->nudgeForce;
		push(force, event->delta_time);
	}
}
