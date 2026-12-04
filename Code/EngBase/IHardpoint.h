#pragma once

#ifndef _IHARDPOINT_H_
#define _IHARDPOINT_H_

#include <DACOM.h>

#include <x86math/3dMath.h>		// Vector, Matrix

#include "IEngine.h"			// ARCHETYPE_INDEX, INSTANCE_INDEX, PartName, JointType

/*
 * IHardpoint.h
 *
 * The hardpoints of archetypes: named places where one object can be joined
 * to another. The Hardpoint component of engbase.dll implements the
 * interface; it is queried off of the engine.
 *
 * Conquest's <IHardPoint.h>. Against the Conquest interface hardpoints are
 * named by PartName (the name together with its CRC), the spring constants
 * are gone from HardpointInfo (it is 0x48 bytes) and get_hardpoint_name is
 * new.
 */

struct HardpointInfo
{
	JointType type;

	Vector point;
	Matrix orientation;

	//information related to different joint types
	Vector axis;	// Unit axis of rotation or translation in 'orientation.'
	float min0;
	float max0;		//minimum and maximum values, in radians if appropriate
};

typedef void (__cdecl * HARDPOINT_ENUM_CALLBACK)(const char* hardpoint_name, void* misc);

#define IID_IHardpoint DACOM_MAKE_IID("IHardpoint")
DACOM_INTERFACE(IHardpoint, IID_IHardpoint);

struct DACOM_NO_VTABLE IHardpoint : public IDAComponent
{
	DEFMETHOD_(bool, retrieve_hardpoint_info)(ARCHETYPE_INDEX arch,
												const PartName & name,
												HardpointInfo& result) const = 0;

	// if the hard point already exists it's values will get updated
	// if not a new hard point will be created
	DEFMETHOD_(bool, set_hardpoint_info)(ARCHETYPE_INDEX arch,
											const PartName & name,
											const HardpointInfo& hp) = 0;

	DEFMETHOD_(void, enumerate_hardpoints)(HARDPOINT_ENUM_CALLBACK,
											ARCHETYPE_INDEX arch,
											void* misc=0) const = 0;

	//child's hardpoint connection type determines connection type.
	//returns 0 on success otherwise:
	//-2: no implementation of connection API found.
	//-1: no IEngine provider found.
	//1: parent hardpoint name not found for instance archetype
	//2: child hardpoint name not found for instance archetype
	//3: call to IEngine::connect failed.
	DEFMETHOD_(int, connect)(INSTANCE_INDEX parent,
								const PartName & parent_hardpoint,
								INSTANCE_INDEX child,
								const PartName & child_hardpoint) = 0;

	// the name of the hardpoint of the archetype that has this CRC; NULL if
	// there is none. The name is in lower case and belongs to the component.
	// (Not in Conquest; the original name of this method is not known.)
	DEFMETHOD_(const char*, get_hardpoint_name)(ARCHETYPE_INDEX arch,
												const U32 & crc) const = 0;
};

#endif // _IHARDPOINT_H_
