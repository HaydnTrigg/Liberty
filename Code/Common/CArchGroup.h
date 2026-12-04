#pragma once

#ifndef CARCHGROUP_H
#define CARCHGROUP_H

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "Common.h"
#include "DamageEntry.h"

/*
 * CArchGroup.h
 *
 * A collision group of a CEqObj: a breakable part of the object with hit
 * points of its own, its archetype (Archetype::CollisionGroup) and its fate
 * once it is destroyed. A group is alive (state 1), dead (2, Kill) or
 * destroyed (3); a destroyed group may leave a debris object.
 */

struct CEqObj;
struct CObject;
struct CacheString;
struct CollisionGroupDesc;
struct ID_String;

class CArchGroup
{
	friend class CArchGroupManager;

public:
	COMMON_DEC CArchGroup(const Archetype::CollisionGroup& group, CEqObj* const owner);
	COMMON_DEC ~CArchGroup();

	COMMON_DEC const ID_String& DebrisTypeName() const;
	COMMON_DEC bool DestroysParent() const;
	COMMON_DEC float ExplosionGroupImpulse() const;
	COMMON_DEC float ExplosionParentImpulse() const;
	COMMON_DEC float ExplosionResistance() const;
	COMMON_DEC const ID_String& ExplosionTypeName() const;
	COMMON_DEC const Archetype::FuseIgnitionList& FuseIgnitions() const;
	COMMON_DEC bool GetCenterOfMass(Vector& center) const;
	COMMON_DEC void GetCollisionGroupDesc(CollisionGroupDesc& desc) const;
	COMMON_DEC unsigned int GetCollisionGroupType() const;
	COMMON_DEC DamageEntry::SubObjFate GetFate() const;
	COMMON_DEC float GetHitPoints() const;

	COMMON_DEC unsigned short GetID() const
	{
		return group->id;
	}

	COMMON_DEC float GetMaxHitPoints() const;
	COMMON_DEC bool GetRadius(float& radius) const;
	COMMON_DEC float GetRelativeHealth() const;
	COMMON_DEC INSTANCE_INDEX GetRootIndex() const;
	COMMON_DEC bool GetVelocity(Vector& velocity) const;
	COMMON_DEC const Archetype::DamageObjInfoList& GroupDamageObjs() const;
	COMMON_DEC int InstDepthInGroup(INSTANCE_INDEX instance) const;

	COMMON_DEC bool IsDead() const
	{
		return state == 2 || state == 3;
	}

	COMMON_DEC bool IsDestroyed() const
	{
		return state == 3;
	}

	COMMON_DEC bool IsInstInGroup(INSTANCE_INDEX instance) const;
	COMMON_DEC bool IsRootHealthProxy() const;
	COMMON_DEC void Kill(DamageEntry::SubObjFate fate);
	COMMON_DEC float LinkedEquipmentDamage() const;
	COMMON_DEC unsigned int LinkedEquipmentType() const;
	COMMON_DEC const CacheString& Name() const;
	COMMON_DEC const Archetype::DamageObjInfoList& ParentDamageObjs() const;
	COMMON_DEC CObject* RetreiveDestroyedObj();
	COMMON_DEC bool Separable() const;
	COMMON_DEC void SetHitPoints(float hit_points);
	COMMON_DEC void SetRelativeHealth(float health);

protected:
	COMMON_DEC void AttachDamageObjs(CObject* object, const Archetype::DamageObjInfoList& objects) const;
	COMMON_DEC void Destroy();
	COMMON_DEC void FreeDamageObjs();
	COMMON_DEC void GetBoundingSphere(float& radius, Vector& center) const;
	COMMON_DEC void LoadDamageObjs();

public:
	CEqObj* owner;
	const Archetype::CollisionGroup* group;	// the archetype's description
	INSTANCE_INDEX rootIndex;							// the engine instance of the group's root
	float hitPoints;
	int unknown10;							// 1 at construction
	int state;								// 1 alive, 2 dead, 3 destroyed
	DamageEntry::SubObjFate fate;			// Kill
	CObject* destroyedObj;					// RetreiveDestroyedObj
	mutable bool sphereCached;				// the bounding sphere is computed (GetRadius)
	mutable float sphereRadius;
	mutable Vector sphereCenter;
};

#endif // CARCHGROUP_H
