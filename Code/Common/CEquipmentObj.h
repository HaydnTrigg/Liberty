#pragma once

#ifndef CEQUIPMENTOBJ_H
#define CEQUIPMENTOBJ_H

#include "CBase.h"
#include "CObject.h"
#include "Common.h"

/*
 * CEquipmentObj.h
 *
 * The physical object of a piece of attached equipment (CPhysAttachment).
 * The destructor is implicit.
 */

class COMMON_DEC CEquipmentObj : public CObject
{
public:
	CEquipmentObj(CObject::Class object_class = CEQUIPMENT_OBJECT);

	static CEquipmentObj* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CEQUIPMENT_OBJECT) == CEQUIPMENT_OBJECT ? static_cast<CEquipmentObj*>(object) : nullptr;
	}

	static CEquipmentObj* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}
};

#endif // CEQUIPMENTOBJ_H
