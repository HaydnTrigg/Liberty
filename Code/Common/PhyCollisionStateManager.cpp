#include "Archetype.h"
#include "CObject.h"
#include "Common.h"
#include "CommonInternal.h"
#include "PhySys.h"
#include "PhySysIVP.h"

/*
 * PhyCollisionStateManager.cpp
 *
 * The collision state of a game object's IVP object. Collisions switched on
 * while something may intrude the object go through an IVP phantom that
 * counts the intruding mindists, until nothing intrudes and it can become a
 * real object again (update). An archetype with phantom physics stays a
 * phantom.
 */

PhySys::PhyCollisionStateManager::PhyCollisionStateManager(CObject* object) : cobject(object), intruders(0), intrudedTime(0.0f),
	phantomPhysics(false)
{
	if (const Archetype::Root* arch = object->get_archetype())
	{
		phantomPhysics = arch->phantomPhysics;
	}
}

PhySys::PhyCollisionStateManager::~PhyCollisionStateManager()
{
	IVP_Real_Object* physical = cobject->physical;
	if (physical && physical->get_controller_phantom())
	{
		physical->get_controller_phantom()->remove_listener_phantom(this);
	}
}

// On: at once, or (when 'force' is not given, or for phantom physics) as a
// phantom that becomes a real object when nothing intrudes it any more. Off:
// at once.
void PhySys::PhyCollisionStateManager::enable_collisions(bool enable, bool force)
{
	IVP_Real_Object* physical = cobject->physical;
	if (!physical)
	{
		return;
	}

	const bool enabled = physical->is_collision_detection_enabled() == IVP_TRUE;
	if (!enable)
	{
		if (enabled)
		{
			physical->enable_collision_detection(IVP_FALSE);
			intruders = 0;
			intrudedTime = 0.0f;
		}
		return;
	}

	if (!force && !phantomPhysics)
	{
		if (physical->get_controller_phantom())
		{
			physical->convert_phantom_to_object();
			intruders = 0;
			intrudedTime = 0.0f;
		}
		if (!enabled)
		{
			cobject->physical->enable_collision_detection(IVP_TRUE);
		}
	}
	else if (!enabled)
	{
		if (!physical->get_controller_phantom())
		{
			IVP_Template_Phantom templ;
			templ.full_collision = IVP_TRUE;
			cobject->physical->convert_to_phantom(&templ);
			cobject->physical->get_controller_phantom()->add_listener_phantom(this);
		}
		cobject->physical->enable_collision_detection(IVP_TRUE);

		physical = cobject->physical;
		if (physical && physical->get_controller_phantom() && !phantomPhysics &&
			physical->is_collision_detection_enabled() == IVP_TRUE && intruders == 0)
		{
			physical->convert_phantom_to_object();
			intrudedTime = 0.0f;
		}
	}
}

bool PhySys::PhyCollisionStateManager::get_desired_collision_state() const
{
	IVP_Real_Object* physical = cobject->physical;
	return physical && physical->is_collision_detection_enabled() == IVP_TRUE;
}

// On and not (or no longer) a phantom.
bool PhySys::PhyCollisionStateManager::get_actual_collision_state() const
{
	IVP_Real_Object* physical = cobject->physical;
	return physical && physical->is_collision_detection_enabled() == IVP_TRUE && physical->get_controller_phantom() == nullptr;
}

// A phantom waiting for its collisions becomes a real object when nothing
// intrudes it.
void PhySys::PhyCollisionStateManager::update(float delta)
{
	IVP_Real_Object* physical = cobject->physical;
	if (physical && physical->get_controller_phantom() && !phantomPhysics && physical->is_collision_detection_enabled() == IVP_TRUE)
	{
		if (intruders == 0)
		{
			physical->convert_phantom_to_object();
			intrudedTime = 0.0f;
		}
		else
		{
			intrudedTime += delta;
		}
	}
}

// Counts a game object entering the phantom - but not a static one while
// this object is a static phantom.
void PhySys::PhyCollisionStateManager::mindist_entered_volume(IVP_Controller_Phantom*, IVP_Mindist_Base* mindist)
{
	IVP_Real_Object* other = get_other_object(mindist);
	if (other->client_data)
	{
		const IVP_Movement_Type other_state = other->get_movement_state();
		if (cobject->physical->get_movement_state() != IVP_MT_STATIC_PHANTOM ||
			(other_state != IVP_MT_STATIC && other_state != IVP_MT_STATIC_PHANTOM))
		{
			intruders++;
		}
	}
}

void PhySys::PhyCollisionStateManager::mindist_left_volume(IVP_Controller_Phantom*, IVP_Mindist_Base* mindist)
{
	IVP_Real_Object* other = get_other_object(mindist);
	if (other->client_data)
	{
		const IVP_Movement_Type other_state = other->get_movement_state();
		if (cobject->physical->get_movement_state() != IVP_MT_STATIC_PHANTOM ||
			(other_state != IVP_MT_STATIC && other_state != IVP_MT_STATIC_PHANTOM))
		{
			if (--intruders < 0)
			{
				COMMON_ERROR("%s", "Negative intruder count!");
			}
		}
	}
}

void PhySys::PhyCollisionStateManager::phantom_is_going_to_be_deleted_event(IVP_Controller_Phantom*)
{
}

// The game objects intruding the phantom (their roots, or themselves) go
// into the set; the answer is the set's size.
int PhySys::PhyCollisionStateManager::get_intruding_cobjs(bool recurse, CheapSet<CObject*, std::less<CObject*>>& intruders)
{
	IVP_Real_Object* physical = cobject->physical;
	if (physical && physical->get_controller_phantom())
	{
		IVP_U_Set_Active<IVP_Mindist_Base>* mindists = physical->get_controller_phantom()->get_intruding_mindists();
		for (int i = 0; i < mindists->len(); i++)
		{
			if (IVP_Mindist_Base* mindist = static_cast<IVP_Mindist_Base*>(mindists->element_at(i)))
			{
				if (CObject* other = mindist_to_cobject(mindist))
				{
					intruders.insert(recurse ? GetRoot(other) : other);
				}
			}
		}
	}
	return intruders.size();
}

// The mindist's object that is not this one.
IVP_Real_Object* PhySys::PhyCollisionStateManager::get_other_object(IVP_Mindist_Base* mindist)
{
	IVP_Real_Object* objects[2];
	mindist->get_objects(objects);
	return cobject == static_cast<CObject*>(objects[0]->client_data) ? objects[1] : objects[0];
}

CObject* PhySys::PhyCollisionStateManager::mindist_to_cobject(IVP_Mindist_Base* mindist)
{
	return static_cast<CObject*>(get_other_object(mindist)->client_data);
}
