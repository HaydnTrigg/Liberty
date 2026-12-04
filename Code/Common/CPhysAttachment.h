#pragma once

#ifndef CPHYSATTACHMENT_H
#define CPHYSATTACHMENT_H

#include "CAttachmentObj.h"
#include "Common.h"

/*
 * CPhysAttachment.h
 *
 * Attached equipment with a physical object of its own, joined to its
 * owner's (the destructor releases it).
 */

class COMMON_DEC CPhysAttachment : public CAttachmentObj
{
public:
	CPhysAttachment();
	virtual ~CPhysAttachment();

	virtual bool Connect(CAttachedEquip* equipment);
	virtual CObject* Disconnect(CAttachedEquip* equipment, bool explode);
	virtual void EnableCollisions(bool on);
	virtual CObject* GetPhysicsOwner() const;
	virtual INSTANCE_INDEX GetRootIndex() const;

	CObject* object;						// the equipment's physical object
};

#endif // CPHYSATTACHMENT_H
