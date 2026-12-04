#pragma once

#ifndef FLASHLIGHTSETINFO_H
#define FLASHLIGHTSETINFO_H

#include <x86math/3dMath.h>

#include "Common.h"
#include "Csys.h"

/*
 * FlashLightSetInfo.h
 *
 * A set of flashing lights of a room ([FlashLightSet], [FlashLightLine]): a
 * colour, the timing, up to 64 pairs of hardpoint names with a Csys each,
 * and the places of the lights fixup found on the room's engine instance
 * (unfixup forgets them). The names are malloc'ed; it is not copyable (it
 * frees them).
 */

class HardpointSummary;
class RoomData;

struct COMMON_DEC FlashLightSetInfo
{
	FlashLightSetInfo();
	~FlashLightSetInfo();
	FlashLightSetInfo(const FlashLightSetInfo&) = delete;
	FlashLightSetInfo& operator=(const FlashLightSetInfo&) = delete;

	void clear();
	void destroy();
	void fixup(INSTANCE_INDEX instance, const HardpointSummary* hardpoints, const RoomData* room);
	void unfixup();

private:
	void add_light_csys(const Csys& csys);

public:
	Vector color;						// (1, 1, 1) when cleared
	float scale;						// 2
	float gap;							// 0.1
	float blink;						// 0.2
	float endPause;						// 1
	int kind;							// how fixup places the lights: 1 at the points, 2 on the line between the first two
	char* hardpoints[64];				// the points: a hardpoint of the room's object ...
	char* setpoints[64];				// ... or a setpoint of the room
	Csys points[64];					// where fixup found them
	int pointCount;
	int lineLights;						// the number of lights on the line (numlights)
	int lightCount;
	Csys lightCsys[64];
};

#endif // FLASHLIGHTSETINFO_H
