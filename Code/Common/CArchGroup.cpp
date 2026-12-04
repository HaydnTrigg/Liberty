#include <stdlib.h>
#include <string.h>

#include <algorithm>
#include <vector>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include "CArchGroup.h"
#include "CEqObj.h"
#include "CObject.h"
#include "CollisionGroupDesc.h"
#include "Common.h"
#include "Geometry.h"
#include "Hierarchy.h"
#include "PhySys.h"
#include "PhySysInternal.h"

/*
 * CArchGroup.cpp
 *
 * The collision groups of an object: hit points, the bounding sphere, and
 * what happens to the group's part when the group is destroyed (it breaks
 * off as debris, or is removed). The damage objects of a group's archetype
 * (the burning wreckage shown on the owner and on the debris) are loaded
 * while the group lives.
 */

namespace
{
	// The group's states.
	const int STATE_ALIVE = 1;
	const int STATE_DEAD = 2;
	const int STATE_DESTROYED = 3;

	// Loads (or releases) the archetypes of a list of damage objects.
	void LoadDamageObjArchetypes(const Archetype::DamageObjInfoList& list, bool load)
	{
		for (const Archetype::DamageObjInfo& info : list)
		{
			Archetype::Root* archetype = Archetype::GetSimple(info.dmgObj.get_id());
			if (archetype == nullptr)
			{
				continue;
			}
			if (load)
			{
				archetype->load();
			}
			else
			{
				archetype->Release();
			}
		}
	}
}

// The group's root instance is the owner's part of the group's name; the
// group starts at its archetype's hit points.
CArchGroup::CArchGroup(const Archetype::CollisionGroup& desc, CEqObj* const eqObj) : owner(eqObj), group(&desc),
	rootIndex(-1), hitPoints(0.0f), unknown10(1), state(STATE_ALIVE), fate(DamageEntry::SOF_ALIVE),
	destroyedObj(nullptr), sphereCached(false), sphereRadius(0.0f), sphereCenter(0.0f, 0.0f, 0.0f)
{
	rootIndex = FindChild(owner->get_index(), group->obj.get_string());
	hitPoints = static_cast<float>(group->hitPts);
	LoadDamageObjs();
}

CArchGroup::~CArchGroup()
{
	if (destroyedObj != nullptr)
	{
		destroyedObj->Release();
	}
	FreeDamageObjs();
}

float CArchGroup::GetMaxHitPoints() const
{
	return static_cast<float>(group->hitPts);
}

// The owner hears of damage the group survives.
void CArchGroup::SetHitPoints(float hit_points)
{
	const float old = hitPoints;
	hitPoints = hit_points;
	if (hit_points > 0.0f && hit_points < old)
	{
		owner->notify(INotify::ARCH_GROUP_DAMAGED, this);
	}
}

float CArchGroup::GetHitPoints() const
{
	return hitPoints;
}

float CArchGroup::GetRelativeHealth() const
{
	return GetHitPoints() / group->hitPts;
}

void CArchGroup::SetRelativeHealth(float health)
{
	hitPoints = group->hitPts * health;
}

void CArchGroup::GetCollisionGroupDesc(CollisionGroupDesc& desc) const
{
	desc.id = group->id;
	desc.health = GetRelativeHealth();
}

DamageEntry::SubObjFate CArchGroup::GetFate() const
{
	return fate;
}

// -1 once destroyed.
INSTANCE_INDEX CArchGroup::GetRootIndex() const
{
	if (state != STATE_DESTROYED)
	{
		return rootIndex;
	}
	return -1;
}

bool CArchGroup::IsInstInGroup(INSTANCE_INDEX instance) const
{
	if (state != STATE_DESTROYED)
	{
		return IsDescendant(rootIndex, instance);
	}
	return false;
}

// -1 once destroyed.
int CArchGroup::InstDepthInGroup(INSTANCE_INDEX instance) const
{
	if (state != STATE_DESTROYED)
	{
		return Hierarchy::GetDepth(rootIndex, instance);
	}
	return -1;
}

void CArchGroup::Kill(DamageEntry::SubObjFate how)
{
	state = STATE_DEAD;
	fate = how;
}

// The debris the group left; the caller takes it over.
CObject* CArchGroup::RetreiveDestroyedObj()
{
	CObject* const object = destroyedObj;
	destroyedObj = nullptr;
	return object;
}

// The velocity of the root instance's object; false once destroyed or
// without a root.
bool CArchGroup::GetVelocity(Vector& velocity) const
{
	velocity.zero();
	if (state == STATE_DESTROYED || rootIndex == -1)
	{
		return false;
	}
	velocity = PhySys::GetVelocity(reinterpret_cast<CObject*>(DALib::Engine->get_user_data(rootIndex)));
	return true;
}

// The center of the group's bounding sphere in the world; false once
// destroyed or without a root.
bool CArchGroup::GetCenterOfMass(Vector& center) const
{
	center.zero();

	const INSTANCE_INDEX root = GetRootIndex();
	if (root == -1)
	{
		return false;
	}
	if (!sphereCached)
	{
		sphereCached = true;
		GetBoundingSphere(sphereRadius, sphereCenter);
	}
	center = DALib::Engine->get_transform(root).rotate_translate(sphereCenter);
	return true;
}

// The radius of the group's bounding sphere; false once destroyed or without
// a root.
bool CArchGroup::GetRadius(float& radius) const
{
	radius = 0.0f;
	if (state == STATE_DESTROYED || rootIndex == -1)
	{
		return false;
	}
	if (!sphereCached)
	{
		sphereCached = true;
		GetBoundingSphere(sphereRadius, sphereCenter);
	}
	radius = sphereRadius;
	return true;
}

// The group is destroyed. A separable group leaves its owner: the parent's
// damage objects go onto the owner. As debris, the group's part becomes an
// object of its own (the group's mass and rotation inertia, no damping, the
// owner's id in base 24 as its collision group) with the group's damage
// objects, and both get the explosion's impulses. A part that disappears or
// becomes loot is removed.
void CArchGroup::Destroy()
{
	if (group->separable && rootIndex != -1)
	{
		AttachDamageObjs(owner, group->parentDmgObjs);

		if (fate == DamageEntry::SOF_DEBRIS)
		{
			Vector parentImpulse;
			Vector groupImpulse;
			Vector point;
			ComputeExplosiveImpulses(rootIndex, parentImpulse, groupImpulse, point);
			parentImpulse *= group->parentImpulse;
			groupImpulse *= group->childImpulse;

			PhySys::DetachParms parms;
			parms.mass = group->mass;
			if (group->hasRotationInertia)
			{
				parms.inertia = group->rotationInertia;
				parms.hasInertia = true;
			}
			parms.linearDamping = 0.0f;
			parms.angularDamping = Vector(0.0f, 0.0f, 0.0f);
			_itoa(owner->id, parms.collisionGroup, 24);

			destroyedObj = PhySys::DetachPart(rootIndex, parms);
			if (destroyedObj != nullptr)
			{
				AttachDamageObjs(destroyedObj, group->groupDmgObjs);
				if (destroyedObj->physical)
				{
					PhySys::AddImpulseAtPoint(destroyedObj, groupImpulse, point);
				}
				if (owner->physical)
				{
					PhySys::AddImpulseAtPoint(owner, parentImpulse, point);
				}
				owner->notify(INotify::ARCH_GROUP_DETACHED, this);
			}
		}
		else if (fate == DamageEntry::SOF_DISAPPEAR || fate == DamageEntry::SOF_LOOT || fate == DamageEntry::SOF_LOOT_SILENT)
		{
			owner->notify(INotify::ARCH_GROUP_VANISHED, this);
			PhySys::DestroyPart(rootIndex);
		}
		rootIndex = -1;
	}
	state = STATE_DESTROYED;
}

//-----------------------------------------------------------------------------
// The values of the group's archetype
//-----------------------------------------------------------------------------

const CacheString& CArchGroup::Name() const
{
	return group->obj;
}

unsigned int CArchGroup::GetCollisionGroupType() const
{
	return group->type;
}

bool CArchGroup::Separable() const
{
	return group->separable;
}

bool CArchGroup::DestroysParent() const
{
	return group->destroyParent;
}

bool CArchGroup::IsRootHealthProxy() const
{
	return group->rootHealthProxy;
}

const ID_String& CArchGroup::ExplosionTypeName() const
{
	return group->separationExplosion;
}

const ID_String& CArchGroup::DebrisTypeName() const
{
	return group->debrisType;
}

float CArchGroup::ExplosionParentImpulse() const
{
	return group->parentImpulse;
}

float CArchGroup::ExplosionGroupImpulse() const
{
	return group->childImpulse;
}

const Archetype::DamageObjInfoList& CArchGroup::ParentDamageObjs() const
{
	return group->parentDmgObjs;
}

const Archetype::DamageObjInfoList& CArchGroup::GroupDamageObjs() const
{
	return group->groupDmgObjs;
}

const Archetype::FuseIgnitionList& CArchGroup::FuseIgnitions() const
{
	return group->fuses;
}

unsigned int CArchGroup::LinkedEquipmentType() const
{
	return group->linkedEquipType;
}

float CArchGroup::LinkedEquipmentDamage() const
{
	return group->linkedEquipDamage;
}

float CArchGroup::ExplosionResistance() const
{
	return group->explosionResistance;
}

//-----------------------------------------------------------------------------
// Helpers
//-----------------------------------------------------------------------------

// The sphere around the group's root instance and the instances below it
// that belong to the group, in the root's frame. The center is the middle of
// the box around the instances' spheres (in the world); the radius is the
// larger of half the box's longest side and the farthest reach of a sphere
// from the center.
void CArchGroup::GetBoundingSphere(float& radius, Vector& center) const
{
	const INSTANCE_INDEX root = GetRootIndex();

	float rootRadius;
	Vector rootCenter;
	DALib::Engine->get_instance_bounding_sphere(root, EN_DONT_RECURSE, &rootRadius, &rootCenter);
	const Transform rootTransform = DALib::Engine->get_transform(root);
	rootCenter = rootTransform.rotate_translate(rootCenter);

	float minX = rootCenter.x - rootRadius;
	float maxX = rootCenter.x + rootRadius;
	float minY = rootCenter.y - rootRadius;
	float maxY = rootCenter.y + rootRadius;
	float minZ = rootCenter.z - rootRadius;
	float maxZ = rootCenter.z + rootRadius;

	std::vector<Geometry::Sphere> spheres;
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(root, 0, INVALID_INSTANCE_INDEX); child != INVALID_INSTANCE_INDEX;
		child = DALib::Engine->get_instance_child_next(root, 0, child))
	{
		if (owner->inst_to_subobj_id(child) != group->id)
		{
			continue;
		}

		float childRadius = 0.0f;
		Vector childCenter;
		DALib::Engine->get_instance_bounding_sphere(child, EN_DONT_RECURSE, &childRadius, &childCenter);

		Geometry::Sphere sphere;
		sphere.center = DALib::Engine->get_transform(child).rotate_translate(childCenter);
		sphere.radius = childRadius;
		spheres.push_back(sphere);

		minX = (std::min)(minX, sphere.center.x - sphere.radius);
		maxX = (std::max)(maxX, sphere.center.x + sphere.radius);
		minY = (std::min)(minY, sphere.center.y - sphere.radius);
		maxY = (std::max)(maxY, sphere.center.y + sphere.radius);
		minZ = (std::min)(minZ, sphere.center.z - sphere.radius);
		maxZ = (std::max)(maxZ, sphere.center.z + sphere.radius);
	}

	center = Vector(maxX + minX, maxY + minY, maxZ + minZ) * 0.5f;
	radius = (std::max)((std::max)(maxX - minX, maxY - minY), maxZ - minZ) * 0.5f;

	float reach = (center - rootCenter).magnitude() + rootRadius;
	if (reach > radius)
	{
		radius = reach;
	}
	for (const Geometry::Sphere& sphere : spheres)
	{
		reach = (sphere.center - center).magnitude() + sphere.radius;
		if (reach > radius)
		{
			radius = reach;
		}
	}
	center = rootTransform.inverse_rotate_translate(center);
}

// Mounts every damage object of the list whose hardpoint the object has and
// that is not mounted yet: an object of the damage object's archetype,
// connected at its DpConnect hardpoint and made physical as a part of the
// object (in the object's collision group).
void CArchGroup::AttachDamageObjs(CObject* object, const Archetype::DamageObjInfoList& list) const
{
	for (const Archetype::DamageObjInfo& info : list)
	{
		INSTANCE_INDEX parent;
		HardpointInfo hardpoint;
		if (!FindHardpoint_PS(object->get_index(), info.dmgHp.get_string(), parent, hardpoint) ||
			owner->is_damaged_obj_attached(info.dmgHp))
		{
			continue;
		}

		Archetype::Root* archetype = Archetype::GetSimpleByName(info.dmgObj);
		if (archetype == nullptr)
		{
			continue;
		}

		owner->attaching_damaged_obj(info.dmgHp);
		archetype->load();
		if (archetype->cliObj != nullptr)
		{
			archetype->cliObj->load(0);
		}

		CObject* damageObj = CObject::Alloc(CObject::COBJECT_MASK);
		archetype->create_instance(damageObj);
		damageObj->open(archetype);
		if (DALib::Hardpoint->connect(parent, info.dmgHp.get_string(), damageObj->get_index(), "DpConnect") == 0)
		{
			DALib::Engine->update_instance(damageObj->get_index(), 0, 0.0f);

			PhySys::CreateParms parms;
			parms.unmoveable = false;
			parms.mass = archetype->mass;
			parms.collisionState = true;
			parms.system = owner->system;
			strcpy(parms.collisionGroup, PhySys::GetCollisionGroup(object));
			PhySys::BuildIVP_Real(damageObj, parms);
			PhySys::Attach(object, damageObj);
		}
		archetype->Release();
	}
}

// Loads the archetypes of the group's damage objects.
void CArchGroup::LoadDamageObjs()
{
	LoadDamageObjArchetypes(group->parentDmgObjs, true);
	LoadDamageObjArchetypes(group->groupDmgObjs, true);
}

// Releases them.
void CArchGroup::FreeDamageObjs()
{
	LoadDamageObjArchetypes(group->parentDmgObjs, false);
	LoadDamageObjArchetypes(group->groupDmgObjs, false);
}
