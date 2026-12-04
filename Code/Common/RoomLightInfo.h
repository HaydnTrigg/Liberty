#pragma once

#ifndef ROOMLIGHTINFO_H
#define ROOMLIGHTINFO_H

#include "Common.h"
#include "Csys.h"

/*
 * RoomLightInfo.h
 *
 * A light of a room's set script (a Thorn light entity): where it is, its
 * direction, the Direct3D light and its light group. Plain data; clear puts
 * it at the origin with the identity orientation, pointing along -z.
 * operator= is the implicit one.
 */

struct COMMON_DEC RoomLightInfo
{
	RoomLightInfo();
	~RoomLightInfo();

	void clear();
	void destroy();

	Csys csys;							// the entity's
	Vector dir;							// ThornLightProperties::direction
	unsigned char d3dLight[0x68];		// the light's D3DLIGHT8 (ThornLightProperties::d3d_light)
	unsigned char lightGroup;			// ThornEntity::m_lightGroup
};

#endif // ROOMLIGHTINFO_H
