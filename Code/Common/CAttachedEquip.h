#pragma once

#ifndef CATTACHEDEQUIP_H
#define CATTACHEDEQUIP_H

#include <x86math/3dMath.h>

#include "CExternalEquip.h"
#include "Common.h"
#include "DamageEntry.h"

/*
 * CAttachedEquip.h
 *
 * Equipment with a model of its own attached to its owner (guns, shields,
 * cargo pods, thrusters ...): it has hit points and can be shot off.
 * Connect makes the attachment (a CPhysAttachment or a CNonPhysAttachment);
 * a destroyed piece may leave a debris object. GetRadius caches the
 * bounding sphere.
 */

class CAttachmentObj;
struct CObject;

namespace Archetype
{
	struct AttachedEquipment;
}

class COMMON_DEC CAttachedEquip : public CExternalEquip
{
public:
	virtual int GetToughness() const;
	virtual bool GetRadius(float& radius) const;
	virtual bool IsInstOnEquip(INSTANCE_INDEX instance) const;
	virtual INSTANCE_INDEX GetRootIndex() const;
	virtual void SetFate(DamageEntry::SubObjFate fate);

protected:
	virtual void ComputeBoundingSphere(float& radius, Vector& center) const;

public:
	CAttachedEquip(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype, bool temporary);
	virtual ~CAttachedEquip();

	const Archetype::AttachedEquipment* AttachedEquipArch() const;
	virtual bool Connect(const char* hardpoint);
	virtual bool GetCenterOfMass(Vector& center) const;
	virtual float GetHitPoints() const;
	CObject* GetPhysicsOwner() const;
	virtual bool GetVelocity(Vector& velocity) const;
	virtual bool IsConnected() const;
	CObject* RetrieveDebrisObject();
	virtual void SetHitPoints(float hit_pts);
	virtual bool Update(float delta, unsigned int flags);

	static CAttachedEquip* cast(CEquip* equip);
	static const CAttachedEquip* cast(const CEquip* equip);

protected:
	virtual void Disconnect();

	CAttachmentObj* attachment;
	CObject* debris_object;					// RetrieveDebrisObject
	float hit_points;
	DamageEntry::SubObjFate fate;			// SetFate (1 at construction)
	mutable bool sphere_cached;				// the bounding sphere is computed (GetRadius)
	mutable float sphere_radius;
	mutable Vector sphere_centre;
};

#endif // CATTACHEDEQUIP_H
