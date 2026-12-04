#include <stdlib.h>

#include <list>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "AllocLite.h"
#include "Archetype.h"
#include "CAsteroid.h"
#include "CBeam.h"
#include "CCounterMeasure.h"
#include "CDynamicAsteroid.h"
#include "CEquipmentObj.h"
#include "CGuided.h"
#include "CLoot.h"
#include "CMine.h"
#include "CObject.h"
#include "CShip.h"
#include "CSolar.h"
#include "Heap.h"
#include "PhyArch.h"
#include "PhySys.h"

/*
 * CObject.cpp
 *
 * The base of the objects in space: the class lists that Alloc fills and
 * Find / FindFirst / FindNext / Count search, the block heaps that serve
 * operator new for the common object sizes, and the physics members that
 * work on the object and everything attached below it.
 */

const unsigned int CObject::UPDATE_DEFAULT = 0;
const unsigned int CObject::NO_DYNAMICS = 1;
const unsigned int CObject::NO_SCANNER = 4;
const unsigned int CObject::NO_BEHAVIOR = 8;
const unsigned int CObject::NO_ACTIONS = 0x10;
const unsigned int CObject::NO_COUNTERMEASURE_AI = 0x20;
const unsigned int CObject::UPDATE_DUMB = 0x3D;

namespace
{
	// The heaps of the space objects, one per size operator new serves (no
	// limit on the blocks kept). CLoot shares the CGuided heap and
	// CCounterMeasure the CMine heap: they have the same sizes.
	Heap object_heap(sizeof(CObject), -1);
	Heap beam_heap(sizeof(CBeam), -1);
	Heap guided_heap(sizeof(CGuided), -1);
	Heap mine_heap(sizeof(CMine), -1);
	Heap solar_heap(sizeof(CSolar), -1);
	Heap ship_heap(sizeof(CShip), -1);

	// The objects of each class: Alloc puts them in, the destructor takes
	// them out.
	typedef std::list<CObject*, AllocLite<CObject*>> CObjectList;

	CObjectList object_list;
	CObjectList ship_list;
	CObjectList beam_list;
	CObjectList guided_list;
	CObjectList loot_list;
	CObjectList mine_list;
	CObjectList countermeasure_list;
	CObjectList solar_list;
	CObjectList asteroid_list;
	CObjectList dynamic_asteroid_list;
	CObjectList equipment_list;

	// Where FindFirst / FindNext are.
	CObjectList* find_list = nullptr;
	CObjectList::iterator find_iter;

	// The list of a class; null for a class Alloc does not make.
	CObjectList* get_list(CObject::Class object_class)
	{
		switch (object_class)
		{
		case CObject::COBJECT_MASK:
			return &object_list;
		case CObject::CBEAM_OBJECT:
			return &beam_list;
		case CObject::CGUIDED_OBJECT:
			return &guided_list;
		case CObject::CMINE_OBJECT:
			return &mine_list;
		case CObject::CCOUNTERMEASURE_OBJECT:
			return &countermeasure_list;
		case CObject::CSHIP_OBJECT:
			return &ship_list;
		case CObject::CSOLAR_OBJECT:
			return &solar_list;
		case CObject::CLOOT_OBJECT:
			return &loot_list;
		case CObject::CASTEROID_OBJECT:
			return &asteroid_list;
		case CObject::CDYNAMICASTEROID_OBJECT:
			return &dynamic_asteroid_list;
		case CObject::CEQUIPMENT_OBJECT:
			return &equipment_list;
		default:
			return nullptr;
		}
	}

	// The objects of the engine instances below 'index': those of other
	// objects go into the set and are searched further down, the object's
	// own parts are only searched.
	void collect_attached(CObject* object, INSTANCE_INDEX index, CheapSet<CObject*, std::less<CObject*>>& set)
	{
		INSTANCE_INDEX child = INVALID_INSTANCE_INDEX;
		while ((child = DALib::Engine->get_instance_child_next(index, EN_DONT_RECURSE, child)) != INVALID_INSTANCE_INDEX)
		{
			CObject* const child_object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(child));
			if (child_object != object)
			{
				set.insert(child_object);
				collect_attached(child_object, child_object->index, set);
			}
			else
			{
				collect_attached(object, child, set);
			}
		}
	}
}

CObject::CObject(Class object_class) : objectClass(object_class), system(0), physical(nullptr), surfaceExtents(nullptr),
	multipart(0), controller(nullptr), animTechnique(ANIM_OWN_OBJECT), collisionStateManager(nullptr), archetype(nullptr), refCount(0)
{
}

// Out of its class's list; the engine instance, the phantoms, the physics
// and the archetype are let go.
CObject::~CObject()
{
	CObjectList* const list = get_list(objectClass);
	if (list != nullptr)
	{
		for (CObjectList::iterator it = list->begin(); it != list->end(); ++it)
		{
			if (*it == this)
			{
				list->erase(it);
				break;
			}
		}
	}

	if (index != -1)
	{
		DALib::Engine->destroy_instance(index);
	}

	for (std::list<CBase*>::iterator base = advised.begin(); base != advised.end(); ++base)
	{
		(*base)->notify_of_destruction(this);
	}

	// DetachPhantom takes the phantom off the list.
	while (!phantoms.empty())
	{
		PhySys::DetachPhantom(phantoms.front());
	}

	PhySys::DeactivatePhysics(this);

	if (archetype != nullptr)
	{
		archetype->Release();
		archetype = nullptr;
	}
}

void* CObject::operator new(size_t size)
{
	switch (size)
	{
	case sizeof(CObject):
		return object_heap.Malloc();
	case sizeof(CBeam):
		return beam_heap.Malloc();
	case sizeof(CGuided):
		return guided_heap.Malloc();
	case sizeof(CMine):
		return mine_heap.Malloc();
	case sizeof(CSolar):
		return solar_heap.Malloc();
	case sizeof(CShip):
		return ship_heap.Malloc();
	}
	return malloc(size);
}

void CObject::operator delete(void* object, size_t size)
{
	switch (size)
	{
	case sizeof(CObject):
		object_heap.Free(object);
		return;
	case sizeof(CBeam):
		beam_heap.Free(object);
		return;
	case sizeof(CGuided):
		guided_heap.Free(object);
		return;
	case sizeof(CMine):
		mine_heap.Free(object);
		return;
	case sizeof(CSolar):
		solar_heap.Free(object);
		return;
	case sizeof(CShip):
		ship_heap.Free(object);
		return;
	}
	free(object);
}

// A new object of the class, AddRef'd and listed; null for a class Alloc
// does not make.
CObject* CObject::Alloc(Class object_class)
{
	CObject* object = nullptr;
	switch (object_class)
	{
	case COBJECT_MASK:
		object = new CObject(COBJECT_MASK);
		break;
	case CBEAM_OBJECT:
		object = new CBeam(CBEAM_OBJECT);
		break;
	case CGUIDED_OBJECT:
		object = new CGuided(CGUIDED_OBJECT);
		break;
	case CMINE_OBJECT:
		object = new CMine(CMINE_OBJECT);
		break;
	case CCOUNTERMEASURE_OBJECT:
		object = new CCounterMeasure(CCOUNTERMEASURE_OBJECT);
		break;
	case CSHIP_OBJECT:
		object = new CShip;
		break;
	case CSOLAR_OBJECT:
		object = new CSolar(CSOLAR_OBJECT);
		break;
	case CLOOT_OBJECT:
		object = new CLoot(CLOOT_OBJECT);
		break;
	case CASTEROID_OBJECT:
		object = new CAsteroid;
		break;
	case CDYNAMICASTEROID_OBJECT:
		object = new CDynamicAsteroid;
		break;
	case CEQUIPMENT_OBJECT:
		object = new CEquipmentObj(CEQUIPMENT_OBJECT);
		break;
	default:
		return nullptr;
	}
	object->refCount++;
	get_list(object_class)->push_back(object);
	return object;
}

// -1 for a class without a list.
int CObject::Count(Class object_class)
{
	const CObjectList* const list = get_list(object_class);
	if (list == nullptr)
	{
		return -1;
	}
	return static_cast<int>(list->size());
}

// By engine instance; the object found is AddRef'd.
CObject* CObject::Find(INSTANCE_INDEX instance, Class object_class)
{
	if (instance == -1)
	{
		return nullptr;
	}
	CObjectList* const list = get_list(object_class);
	if (list == nullptr)
	{
		return nullptr;
	}
	for (CObject* object : *list)
	{
		if (object->get_index() == instance)
		{
			object->AddRef();
			return object;
		}
	}
	return nullptr;
}

// By CSimple's id; the object found is AddRef'd. Null for a class that is not
// a CSimple.
CObject* CObject::Find(const unsigned int& id, Class object_class)
{
	CObjectList* const list = get_list(object_class);
	if (list == nullptr || (object_class & CSIMPLE_MASK) != CSIMPLE_MASK)
	{
		return nullptr;
	}
	for (CObject* object : *list)
	{
		if (static_cast<CSimple*>(object)->get_id() == id)
		{
			object->AddRef();
			return object;
		}
	}
	return nullptr;
}

// The objects of a class one by one (not AddRef'd).
CObject* CObject::FindFirst(Class object_class)
{
	find_list = get_list(object_class);
	if (find_list != nullptr)
	{
		find_iter = find_list->begin();
		if (find_iter != find_list->end())
		{
			return *find_iter++;
		}
	}
	return nullptr;
}

CObject* CObject::FindNext()
{
	if (find_list != nullptr && find_iter != find_list->end())
	{
		return *find_iter++;
	}
	return nullptr;
}

// Gives the kept blocks back: the list nodes' and the heaps'.
void CObject::ReleaseAll()
{
	AllocLite<CObject*>::shrink();
	object_heap.Shrink();
	beam_heap.Shrink();
	guided_heap.Shrink();
	solar_heap.Shrink();
	ship_heap.Shrink();
	mine_heap.Shrink();
}

unsigned int CObject::AddRef()
{
	return ++refCount;
}

// Deletes the object when the count reaches 0.
unsigned int CObject::Release()
{
	const unsigned int count = --refCount;
	if (count == 0)
	{
		delete this;
	}
	return count;
}

// The engine instance is gone; an object only the engine held goes with it.
void __stdcall CObject::destroy_instance(INSTANCE_INDEX)
{
	index = -1;
	if (refCount == 1)
	{
		refCount = 0;
		delete this;
	}
}

void CObject::advise(CBase* base, bool on)
{
	if (on)
	{
		advised.push_back(base);
	}
	else
	{
		advised.remove(base);
	}
}

void CObject::open(Archetype::Root* root)
{
	root->load();
	archetype = root;
}

int CObject::update(float delta, unsigned int)
{
	if (physical != nullptr && collisionStateManager != nullptr)
	{
		collisionStateManager->update(delta);
	}
	return 0;
}

Archetype::Root* CObject::get_archetype() const
{
	return archetype;
}

void CObject::disable_controllers()
{
}

void CObject::enable_controllers()
{
}

// The physical part's extents; false without one.
bool CObject::get_surface_extents(Vector& min, Vector& max) const
{
	if (surfaceExtents != nullptr)
	{
		min = surfaceExtents->extentsMin;
		max = surfaceExtents->extentsMax;
		return true;
	}
	return false;
}

// False when the part is not listed.
bool CObject::flag_part_as_shield(unsigned int part)
{
	for (PartInstance& it : parts)
	{
		if (it.part == part)
		{
			it.shield = true;
			return true;
		}
	}
	return false;
}

void CObject::remake_physical(const PhySys::CreateParms& parms, float mass)
{
	PhySys::ReMakePhysicalR(this, parms, mass);
	enable_controllers();
}

void CObject::unmake_physical()
{
	disable_controllers();
	PhySys::UnMakePhysicalR(this);
}

// The collisions of the object and of every object attached below it that is
// in the simulation.
void CObject::enable_collisions_r(bool enable)
{
	CheapSet<CObject*, std::less<CObject*>> set;
	set.insert(this);
	collect_attached(this, get_index(), set);

	for (CObject* object : set)
	{
		if (object->physical != nullptr)
		{
			PhySys::SetCollisionState(object, enable);
		}
	}
}

// What intrudes into the object or into anything attached below it that
// collides.
void CObject::get_intruder_set_r(CheapSet<CObject*, std::less<CObject*>>& intruders)
{
	CheapSet<CObject*, std::less<CObject*>> set;
	set.insert(this);
	collect_attached(this, get_index(), set);

	for (CObject* object : set)
	{
		if (PhySys::GetCollisionState(object))
		{
			object->collisionStateManager->get_intruding_cobjs(true, intruders);
		}
	}
}

// The physics' radius while physical, else the engine's bounding sphere with
// its center moved into the world.
float CObject::get_physical_radius_r(Vector& center) const
{
	if (physical != nullptr)
	{
		return PhySys::GetRadiusR(this, false, center);
	}
	float radius = 0.0f;
	DALib::Engine->get_instance_bounding_sphere(index, 0, &radius, &center);
	center = transform * center;
	return radius;
}

Vector CObject::get_center_of_mass() const
{
	if (physical != nullptr)
	{
		return PhySys::GetCenterOfMass(this);
	}
	return get_position();
}

float CObject::get_mass() const
{
	if (physical != nullptr)
	{
		return PhySys::GetMass(this);
	}
	return archetype->mass;
}

void CObject::beam_object(const Vector& position, const Matrix& orientation, bool wake)
{
	PhySys::BeamR(this, position, orientation, wake);
}
