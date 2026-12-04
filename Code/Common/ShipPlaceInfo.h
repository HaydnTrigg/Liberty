#pragma once

#ifndef SHIPPLACEINFO_H
#define SHIPPLACEINFO_H

#include "Common.h"
#include "Csys.h"

/*
 * ShipPlaceInfo.h
 *
 * Where a ship is placed in a room ([PlayerShipPlacement],
 * [ForSaleShipPlacement]): a name, the place and two more names. The strings
 * are malloc'ed (destroy frees them); it is not copyable.
 */

class ShipPlaceInfo
{
public:
	COMMON_DEC ShipPlaceInfo();
	COMMON_DEC ~ShipPlaceInfo();
	ShipPlaceInfo(const ShipPlaceInfo&) = delete;
	ShipPlaceInfo& operator=(const ShipPlaceInfo&) = delete;

	COMMON_DEC void clear();
	COMMON_DEC void destroy();

	char* name;							// the setpoint's
	Csys csys;							// identity when cleared
	bool player;						// [PlayerShipPlacement]
	bool forSale;						// [ForSaleShipPlacement]
	char* landingScript;
	char* launchingScript;
};

#endif // SHIPPLACEINFO_H
