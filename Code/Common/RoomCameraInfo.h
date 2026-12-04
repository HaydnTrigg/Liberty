#pragma once

#ifndef ROOMCAMERAINFO_H
#define ROOMCAMERAINFO_H

#include <string>

#include "Common.h"
#include "Csys.h"

/*
 * RoomCameraInfo.h
 *
 * A camera of a room: its name, where it is and its projection.
 */

struct COMMON_DEC RoomCameraInfo
{
	RoomCameraInfo();

	void clear();

	std::string name;
	Csys csys;							// identity when cleared
	float fov;							// the horizontal field of view (35 when cleared)
	float znear;						// 0.25
	float zfar;							// 1000000
};

#endif // ROOMCAMERAINFO_H
