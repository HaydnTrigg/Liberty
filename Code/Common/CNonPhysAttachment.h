#pragma once

#ifndef CNONPHYSATTACHMENT_H
#define CNONPHYSATTACHMENT_H

#include "CAttachmentObj.h"
#include "Common.h"

/*
 * CNonPhysAttachment.h
 *
 * Attached equipment whose model is a part of its owner's engine instance
 * (no physical object of its own).
 */

class COMMON_DEC CNonPhysAttachment : public CAttachmentObj
{
public:
	CNonPhysAttachment();

	virtual ~CNonPhysAttachment()
	{
	}

	virtual bool Connect(CAttachedEquip* equipment);
	virtual CObject* Disconnect(CAttachedEquip* equipment, bool explode);
	virtual void EnableCollisions(bool on);
	virtual CObject* GetPhysicsOwner() const;
	virtual INSTANCE_INDEX GetRootIndex() const;

	INSTANCE_INDEX instance;							// the engine instance (-1: none)
	unsigned int part;						// its part id in the owner's part list (the hardpoint's CRC)
	bool listed;							// it is in the owner's part list (collisions on)
	bool shield;							// the part's shield flag, kept while it is off the list (the constructor leaves it)
};

#endif // CNONPHYSATTACHMENT_H
