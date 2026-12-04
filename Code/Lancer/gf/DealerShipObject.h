#pragma once

#ifndef LANCER_GF_DEALERSHIPOBJECT_H
#define LANCER_GF_DEALERSHIPOBJECT_H

#include <x86math/3dMath.h>

#include "nn/InfocardMap.h"
#include "supt/SupportObject.h"

/*
 * gf/DealerShipObject.h
 *
 * The ships of the ship dealer's room (gf/ObjectDealerShip.cpp): the model of
 * a ship for sale with its equipment, placed by its "HpMount" hardpoint on a
 * frame of the room. The room's ships (gf/RoomShips) make one for each ship
 * package the base sells.
 */

class EquipDescList;
class RoomObject;

namespace Archetype
{
	struct Ship;
}

// What a dealer's ship is made from.
struct DealerShipDesc
{
	// No ship, the identity.
	DealerShipDesc();

	Archetype::Ship* ship;				// the package's hull
	Vector position;					// where the model's mount goes
	Matrix orientation;
	bool casts_shadow;					// the room draws its shadow
	float floor_height;					// the y of the frame's position
	const EquipDescList* equipment;		// mounted on the model (the package's addons)
};

class DealerShipObject : public SupportObject
{
public:
	DealerShipObject(RoomObject* room, const DealerShipDesc& desc);
	~DealerShipObject() override;

	bool is_ambient_lit() override
	{
		return false;
	}

	// The instance updated.
	void update(double dt) override;

	INSTANCE_INDEX get_instance() override
	{
		return instance;
	}

	// Drawn by the room.
	void draw(ICamera* camera) override;

	// The model loaded with its equipment and placed.
	void init(const DealerShipDesc& desc);

	INSTANCE_INDEX instance = -1;
	bool casts_shadow;					// the description's
	ShipEquipmentModels equipment;
};

#endif // LANCER_GF_DEALERSHIPOBJECT_H
