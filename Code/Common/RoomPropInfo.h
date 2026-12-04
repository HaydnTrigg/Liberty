#pragma once

#ifndef ROOMPROPINFO_H
#define ROOMPROPINFO_H

#include "Common.h"
#include "Csys.h"

/*
 * RoomPropInfo.h
 *
 * A prop of a room's set script: its name and archetype, where it is and how
 * it is drawn. The strings are malloc'ed (destroy frees them); it is not
 * copyable.
 */

struct COMMON_DEC RoomPropInfo
{
	RoomPropInfo();
	~RoomPropInfo();
	RoomPropInfo(const RoomPropInfo&) = delete;
	RoomPropInfo& operator=(const RoomPropInfo&) = delete;

	void clear();
	void destroy();

	char* templateName;					// the entity's template (the archetype)
	char* name;							// the entity's label
	int category;						// a PetalInterfaceDatabase category (-1 when cleared)
	Csys csys;							// identity when cleared
	bool thornFlag2;					// ThornEntity::m_thornFlags & 2 (true when cleared)
	bool thornFlag4;					// ThornEntity::m_thornFlags & 4 (true)
	bool fog;							// not "nofog" (true)
	bool hardpoint;						// "hardpoint", or category 0
	unsigned char lightGroup;			// ThornEntity::m_lightGroup
	signed char sortGroup;				// ThornEntity::m_sortGroup
	unsigned int renderType;			// ThornGetRenderType
	char* loadout;						// "loadout"
	unsigned int priority;				// the id of the "priority" performance slider setting
	bool runningLights;					// "running_lights"
};

#endif // ROOMPROPINFO_H
