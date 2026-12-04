#pragma once

#ifndef CATTACHMENTOBJ_H
#define CATTACHMENTOBJ_H

#include "Common.h"

/*
 * CAttachmentObj.h
 *
 * How the model of a CAttachedEquip hangs on its owner: as a physical
 * object of its own (CPhysAttachment) or as a part of the owner's engine
 * instance (CNonPhysAttachment).
 */

class CAttachedEquip;
struct CObject;

class COMMON_DEC CAttachmentObj
{
public:
	virtual ~CAttachmentObj()
	{
	}

	virtual INSTANCE_INDEX GetRootIndex() const = 0;
	virtual CObject* GetPhysicsOwner() const = 0;
	virtual void EnableCollisions(bool on) = 0;
	virtual bool Connect(CAttachedEquip* equipment) = 0;
	virtual CObject* Disconnect(CAttachedEquip* equipment, bool explode) = 0;

	CAttachmentObj()
	{
	}
};

#endif // CATTACHMENTOBJ_H
