#include <string.h>

#include <list>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <x86math/Transform.h>

#include "CObject.h"
#include "Common.h"
#include "Hierarchy.h"

/*
 * Hierarchy.cpp
 *
 * The engine's instance trees: roots and depths, parts by name, and the
 * hardpoints of an instance and the instances below it.
 */

namespace
{
	// A part of a compound archetype as JointEnumCallback collects them.
	struct ArchetypeJoint
	{
		ARCHETYPE_INDEX parent;
		ARCHETYPE_INDEX child;
		JointInfo joint;						// zeroed when the engine gives none
	};

	// The instance of the tree below 'instance' (itself first, then its
	// children depth first) whose archetype has the hardpoint, and the
	// hardpoint in that instance's frame.
	bool FindHardpointBelow(INSTANCE_INDEX instance, const char* name, INSTANCE_INDEX& found, HardpointInfo& info)
	{
		const ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(instance);
		if (archetype == INVALID_ARCHETYPE_INDEX)
		{
			return false;
		}
		const bool result = DALib::Hardpoint->retrieve_hardpoint_info(archetype, PartName(name), info);
		DALib::Engine->release_archetype(archetype);
		if (result)
		{
			found = instance;
			return true;
		}

		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
		{
			if (FindHardpointBelow(child, name, found, info))
			{
				return true;
			}
		}
		return false;
	}

	// IHardpoint::enumerate_hardpoints' callback of NumHardpoints.
	void CountHardpoint(const char*, void* count)
	{
		++*static_cast<int*>(count);
	}

	// Adds the hardpoints of an instance's archetype to 'count'.
	void CountHardpoints(INSTANCE_INDEX instance, int& count)
	{
		const ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(instance);
		// (As shipped, the archetype is released before it is used: the
		// instance holds it.)
		DALib::Engine->release_archetype(archetype);
		DALib::Hardpoint->enumerate_hardpoints(CountHardpoint, archetype, &count);
	}
}

// The object of the root of an object's instance tree (the object itself
// when it has no instance).
CObject* GetRoot(const CObject* object)
{
	const INSTANCE_INDEX instance = object->get_index();
	if (instance == INVALID_INSTANCE_INDEX)
	{
		return const_cast<CObject*>(object);
	}
	return reinterpret_cast<CObject*>(DALib::Engine->get_user_data(GetRoot(instance)));
}

// The root instance of an instance's tree.
INSTANCE_INDEX GetRoot(INSTANCE_INDEX instance)
{
	for (;;)
	{
		const INSTANCE_INDEX parent = DALib::Engine->get_instance_parent(instance);
		if (parent == INVALID_INSTANCE_INDEX)
		{
			return instance;
		}
		instance = parent;
	}
}

// How many levels below 'ancestor' the instance is (-1: not in its tree).
int Hierarchy::GetDepth(INSTANCE_INDEX ancestor, INSTANCE_INDEX instance)
{
	int depth = 0;
	while (instance != INVALID_INSTANCE_INDEX)
	{
		if (instance == ancestor)
		{
			return depth;
		}
		depth++;
		instance = DALib::Engine->get_instance_parent(instance);
	}
	return -1;
}

bool IsDescendant(INSTANCE_INDEX ancestor, INSTANCE_INDEX instance)
{
	return Hierarchy::GetDepth(ancestor, instance) != -1;
}

// The descendant of an instance whose part has this name (in any case),
// depth first.
INSTANCE_INDEX FindChild(INSTANCE_INDEX parent, const char* name)
{
	INSTANCE_INDEX found = INVALID_INSTANCE_INDEX;
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(parent, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
		child != INVALID_INSTANCE_INDEX && found == INVALID_INSTANCE_INDEX;
		child = DALib::Engine->get_instance_child_next(parent, EN_DONT_RECURSE, child))
	{
		const char* partName = DALib::Engine->get_instance_part_name(child).name;
		if (partName == nullptr)
		{
			partName = "";
		}
		if (_stricmp(partName, name) == 0)
		{
			return child;
		}
		found = FindChild(child, name);
	}
	return found;
}

// IEngine::enumerate_archetype_parts' callback: appends the part to the
// std::list<ArchetypeJoint> given as 'context'.
bool JointEnumCallback(ARCHETYPE_INDEX parent, ARCHETYPE_INDEX child, const JointInfo* joint, void* context)
{
	ArchetypeJoint record;
	record.parent = parent;
	record.child = child;
	if (joint != nullptr)
	{
		record.joint = *joint;
	}
	else
	{
		memset(&record.joint, 0, sizeof(record.joint));
	}
	static_cast<std::list<ArchetypeJoint>*>(context)->push_back(record);
	return true;
}

bool FindHardpoint(INSTANCE_INDEX instance, const char* name, INSTANCE_INDEX& found)
{
	HardpointInfo info;
	return FindHardpointBelow(instance, name, found, info);
}

// The hardpoint in the frame of 'instance' (parent space).
bool FindHardpoint_PS(INSTANCE_INDEX instance, const char* name, INSTANCE_INDEX& found, HardpointInfo& info)
{
	if (!FindHardpointBelow(instance, name, found, info))
	{
		return false;
	}
	if (instance != found)
	{
		HardpointToWorld(found, info);
		HardpointToObject(instance, info);
	}
	return true;
}

// The hardpoint in the frame of the instance that has it (object space).
bool FindHardpoint_OS(INSTANCE_INDEX instance, const char* name, INSTANCE_INDEX& found, HardpointInfo& info)
{
	return FindHardpointBelow(instance, name, found, info);
}

// A hardpoint of the instance into world space.
void HardpointToWorld(INSTANCE_INDEX instance, HardpointInfo& info)
{
	const Transform world = DALib::Engine->get_transform(instance) * Transform(info.orientation, info.point);
	info.point = world.translation;
	info.orientation = world;
}

// A hardpoint in world space into the instance's frame.
void HardpointToObject(INSTANCE_INDEX instance, HardpointInfo& info)
{
	const Transform local = DALib::Engine->get_transform(instance).get_inverse() * Transform(info.orientation, info.point);
	info.point = local.translation;
	info.orientation = local;
}

// The hardpoint of an archetype; of a compound archetype, of the first of
// its parts that has it.
bool HardpointPositionA(ARCHETYPE_INDEX archetype, const char* name, Vector* position, Matrix* orientation)
{
	if (DALib::Engine->is_archetype_compound(archetype))
	{
		std::list<ArchetypeJoint> joints;
		DALib::Engine->enumerate_archetype_parts(archetype, JointEnumCallback, &joints);
		for (const ArchetypeJoint& joint : joints)
		{
			if (HardpointPositionA(joint.child, name, position, orientation))
			{
				return true;
			}
		}
		return false;
	}

	HardpointInfo info;
	if (!DALib::Hardpoint->retrieve_hardpoint_info(archetype, PartName(name), info))
	{
		return false;
	}
	if (position != nullptr)
	{
		*position = info.point;
	}
	if (orientation != nullptr)
	{
		*orientation = info.orientation;
	}
	return true;
}

// The world position and orientation of a hardpoint of an instance (or of
// an instance below it).
bool HardpointPosition(INSTANCE_INDEX instance, const char* name, Vector* position, Matrix* orientation)
{
	INSTANCE_INDEX found;
	HardpointInfo info;
	if (!FindHardpointBelow(instance, name, found, info))
	{
		return false;
	}

	const Vector foundPosition = DALib::Engine->get_position(found);
	const Matrix foundOrientation = DALib::Engine->get_orientation(found);
	if (position != nullptr)
	{
		*position = foundOrientation * info.point + foundPosition;
	}
	if (orientation != nullptr)
	{
		*orientation = foundOrientation * info.orientation;
	}
	return true;
}

// The hardpoints of an instance's archetype (with 'recurse', and of all its
// descendants').
int NumHardpoints(INSTANCE_INDEX instance, bool recurse)
{
	int count = 0;
	CountHardpoints(instance, count);
	if (recurse)
	{
		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, 0, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, 0, child))
		{
			CountHardpoints(child, count);
		}
	}
	return count;
}
