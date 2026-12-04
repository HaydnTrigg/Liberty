#include "Archetype.h"
#include "CShip.h"
#include "CSteering.h"
#include "PhySysIVP.h"

/*
 * CSteering.cpp
 *
 * A ship's steering controller.
 */

namespace
{
	float clamp(float value, float low, float high)
	{
		if (value < low)
		{
			return low;
		}
		if (value > high)
		{
			return high;
		}
		return value;
	}
}

// The smallest change of the axis throttle that counts.
const float CSteering::AXIS_CHANGE_THRESHOLD = 1e-6f;

CSteering::CSteering() : owner(nullptr), active(false), axisThrottle(0.0f, 0.0f, 0.0f)
{
}

bool CSteering::Activate(bool on)
{
	active = on;
	return on;
}

void CSteering::SetOwner(CShip* ship)
{
	owner = ship;
}

bool CSteering::EnableController()
{
	return ControlObject(owner);
}

// The ship's steering torque about one axis (0 - 2: x, y, z) at a throttle;
// 0 while inactive.
float CSteering::GetAxisSteeringTorque(unsigned int axis, float throttle) const
{
	if (!IsActive())
	{
		return 0.0f;
	}
	float torque = 0.0f;
	const Vector& steering_torque = owner->shiparch()->steeringTorque;
	if (axis == 0)
	{
		torque = steering_torque.x;
	}
	else if (axis == 1)
	{
		torque = steering_torque.y;
	}
	else if (axis == 2)
	{
		torque = steering_torque.z;
	}
	return torque * throttle;
}

// The throttle clamped to [-1, 1] in each axis; one that differs from the
// current one by more than AXIS_CHANGE_THRESHOLD in some axis is kept and
// wakes the controller.
void CSteering::SetAxisThrottle(const Vector& throttle)
{
	const Vector clamped(clamp(throttle.x, -1.0f, 1.0f), clamp(throttle.y, -1.0f, 1.0f), clamp(throttle.z, -1.0f, 1.0f));
	if (!axisThrottle.equal(clamped, AXIS_CHANGE_THRESHOLD))
	{
		axisThrottle = clamped;
		wakeup();
	}
}

// While active, a throttle other than zero turns the ship: the throttle
// taken into the ship's frame, scaled by the ship's steering torque per axis
// and turned back.
void CSteering::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	if (IsActive() && axisThrottle.magnitude_squared() != 0.0f)
	{
		Vector torque = owner->get_transform().inverse_rotate(axisThrottle);
		const Vector& steering_torque = owner->shiparch()->steeringTorque;
		torque.x *= steering_torque.x;
		torque.y *= steering_torque.y;
		torque.z *= steering_torque.z;
		rotate(owner->get_transform().rotate(torque), event->delta_time);
	}
}
