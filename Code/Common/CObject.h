#pragma once

#ifndef COBJECT_H
#define COBJECT_H

#include <functional>
#include <list>
#include <vector>

#include <x86math/3dMath.h>

#include "CBase.h"
#include "CheapSet.h"
#include "Common.h"
#include "EngineObject.h"
#include "PhySys.h"

/*
 * CObject.h
 *
 * The base of every object in space (Common.dll): the engine object, the
 * physics and the archetype, reference counted. Objects are made with
 * Alloc() and looked up by id and class with Find() / FindFirst() /
 * FindNext().
 *
 * The class of an object is a set of bits: a class has the bits of all its
 * bases, so an object is of class X when (objectClass & X) == X. The
 * values with _MASK are the bits of the abstract classes. The static cast()
 * of every class tests them (null if the object is not of the class); the
 * CBase overloads cast the object a client or server object stands for.
 *
 * A multi-part object (multipart set) lists the engine instance of each of
 * its parts; a part can be flagged as a shield.
 */

namespace Archetype
{
	struct Root;
}

namespace PhyArch
{
	struct Part;
}

class IVP_Controller;
class IVP_Real_Object;

struct COMMON_DEC CObject : public EngineObject
{
	enum Class
	{
		COBJECT_MASK = 0x0001,
		CSIMPLE_MASK = 0x0003,
		CPROJECTILE_MASK = 0x0007,
		CMUNITION_MASK = 0x0027,		// the bits CBeam and CGuided share
		CEQOBJ_MASK = 0x0103,

		CEQUIPMENT_OBJECT = 0x2001,
		CDYNAMICASTEROID_OBJECT = 0x4001,

		CLOOT_OBJECT = 0x0803,
		CASTEROID_OBJECT = 0x1003,

		CMINE_OBJECT = 0x000F,
		CCOUNTERMEASURE_OBJECT = 0x0017,
		CBEAM_OBJECT = 0x0067,
		CGUIDED_OBJECT = 0x00A7,

		CSOLAR_OBJECT = 0x0303,
		CSHIP_OBJECT = 0x0503,
	};

	// How the physics moves the object ("anim_technique"): an object of its
	// own, a part driven by a golem controller, or a part attached to its
	// root's IVP object.
	enum AnimTechnique
	{
		ANIM_OWN_OBJECT = 0,
		ANIM_GOLEM = 1,
		ANIM_ATTACHED = 2,
	};

	// A part of a multi-part object and its engine instance.
	struct PartInstance
	{
		unsigned int part;
		INSTANCE_INDEX inst;
		bool shield;			// the part is a shield (flag_part_as_shield)
	};

	virtual void open(Archetype::Root* archetype);
	virtual int update(float delta, unsigned int flags);

	// The physics' velocity while the object is in the simulation, else none.
	virtual Vector get_velocity() const
	{
		if (physical != nullptr)
		{
			return PhySys::GetVelocity(this);
		}
		return Vector(0.0f, 0.0f, 0.0f);
	}

	// The physics' angular velocity (in object space) turned into the world.
	virtual Vector get_angular_velocity() const
	{
		if (physical != nullptr)
		{
			return get_orientation() * PhySys::GetAngularVelocityOS(this);
		}
		return Vector(0.0f, 0.0f, 0.0f);
	}

	virtual void disable_controllers();
	virtual void enable_controllers();
	virtual float get_physical_radius_r(Vector& center) const;
	virtual Vector get_center_of_mass() const;
	virtual float get_mass() const;
	virtual bool get_surface_extents(Vector& min, Vector& max) const;
	virtual void unmake_physical();
	virtual void remake_physical(const PhySys::CreateParms& parms, float mass);
	virtual void beam_object(const Vector& position, const Matrix& orientation, bool wake);

	unsigned int AddRef();
	unsigned int Release();

	static CObject* Alloc(Class object_class);
	static int Count(Class object_class);
	static CObject* Find(const unsigned int& id, Class object_class);
	static CObject* Find(INSTANCE_INDEX instance, Class object_class);
	static CObject* FindFirst(Class object_class);
	static CObject* FindNext();
	static void ReleaseAll();

	static CObject* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & COBJECT_MASK) == COBJECT_MASK ? object : nullptr;
	}

	static CObject* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	void add_impulse(const Vector& impulse, const Vector& point)
	{
		if (physical != nullptr)
		{
			PhySys::AddImpulseAtPoint(this, impulse, point);
		}
	}

	void add_impulse(const Vector& impulse)
	{
		if (physical != nullptr)
		{
			PhySys::LinearImpulse(this, impulse, 1.0f);
		}
	}

	// Tells 'base' (on) or no longer (off) when the object goes away.
	void advise(CBase* base, bool on);

	virtual void __stdcall destroy_instance(INSTANCE_INDEX index);

	void enable_collisions_r(bool enable);
	bool flag_part_as_shield(unsigned int part);
	Archetype::Root* get_archetype() const;

	void get_intruder_set_r(CheapSet<CObject*, std::less<CObject*>>& intruders);

	Vector get_moment_of_inertia() const
	{
		if (physical != nullptr)
		{
			return PhySys::GetMomentOfInertia(this);
		}
		return Vector(0.0f, 0.0f, 0.0f);
	}

	float hierarchy_radius() const
	{
		Vector center;
		return hierarchy_radius(center);
	}

	float hierarchy_radius(Vector& center) const
	{
		return get_physical_radius_r(center);
	}

	// The part listed with that engine instance; 0 for none.
	unsigned int inst_to_part(INSTANCE_INDEX inst) const
	{
		for (const PartInstance& it : parts)
		{
			if (it.inst == inst)
			{
				return it.part;
			}
		}
		return 0;
	}

	bool is_shield_part(unsigned int part) const
	{
		for (const PartInstance& it : parts)
		{
			if (it.part == part)
			{
				return it.shield;
			}
		}
		return false;
	}

	// The engine instance of a listed part, -1 for an unlisted one; the
	// object's own instance if it has no parts.
	INSTANCE_INDEX part_to_inst(unsigned int part) const
	{
		if (multipart == 0)
		{
			return index;
		}
		for (const PartInstance& it : parts)
		{
			if (it.part == part)
			{
				return it.inst;
			}
		}
		return -1;
	}

	static void operator delete(void* object, size_t size);
	static void* operator new(size_t size);

	// The update flags.
	static const unsigned int NO_ACTIONS;
	static const unsigned int NO_BEHAVIOR;
	static const unsigned int NO_COUNTERMEASURE_AI;
	static const unsigned int NO_DYNAMICS;
	static const unsigned int NO_SCANNER;
	static const unsigned int UPDATE_DEFAULT;
	static const unsigned int UPDATE_DUMB;

protected:
	CObject(Class object_class = COBJECT_MASK);
	virtual ~CObject();

public:
	Class objectClass;
	unsigned int system;					// the star system
	IVP_Real_Object* physical;				// the object in the physics simulation (null: none)
	const PhyArch::Part* surfaceExtents;	// the physical part of the archetype
	intptr_t multipart;						// 0: the object is its own instance ('index'), no parts
	IVP_Controller* controller;				// the physics controller (a client's ship: a CRemotePhysicsController)
	std::vector<PartInstance> parts;
	unsigned int animTechnique;				// how the physics moves a part (AnimTechnique)
	std::list<void*> phantoms;				// detached by the destructor (PhySys::DetachPhantom)
	PhySys::PhyCollisionStateManager* collisionStateManager;
	Archetype::Root* archetype;

	std::list<CBase*> advised;				// told when the object goes away (advise)
	unsigned int refCount;

private:
	CObject& operator=(const CObject&) = delete;
};

#endif // COBJECT_H
