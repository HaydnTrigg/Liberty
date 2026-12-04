#pragma once

#ifndef LANCER_GF_ROOMSHIPS_H
#define LANCER_GF_ROOMSHIPS_H

#include <vector>

#include <Common/ShipPlaceInfo.h>
#include <EngBase/IEngine.h>

/*
 * gf/RoomShips.h
 *
 * The ships of a room (gf/RoomShips.cpp; a member of gf/RoomControl's room):
 * one slot for each ship placement of the room data (Common's ShipPlaceInfo:
 * [PlayerShipPlacement] / [ForSaleShipPlacement]), the player's ship
 * (gf/ShipObject) on the first free player's slot and the hulls of the ship
 * packages the base's market sells (gf/DealerShipObject) on the free slots for
 * sale; and the landing's script played on the player's ship when the player
 * has just landed.
 */

class Csys;
class DealerShipObject;
class LocationMarket;
class RoomObject;
class ShipObject;

// One ship placement of the room.
struct RoomShip
{
	// The objects deleted.
	~RoomShip();

	void init(RoomObject* owner, const ShipPlaceInfo* placement)
	{
		room = owner;
		place = placement;
	}

	// The hull of a ship package (GoodList) for sale, with the package's
	// equipment.
	void create_dealer_ship(unsigned int good);

	// The player's ship with the player's equipment.
	void create_player_ship();

	// The placement's landing script played on the slot's ship (false: no
	// script or no ship).
	bool play_script();

	RoomObject* room = nullptr;
	const ShipPlaceInfo* place = nullptr;	// the room data's
	ShipObject* ship = nullptr;			// the player's ship (nullptr: none)
	DealerShipObject* dealer_ship = nullptr;	// a ship for sale (nullptr: none)
};

class RoomShips
{
public:
	// Whether the player has just landed (supt/Support sets it when a base is
	// entered, the room clears it once its scripts started).
	static void set_landing(bool landing);

	// Whether the player's slot has a landing script (supt/Support: the
	// arrival text waits for it).
	bool has_landing_script();

	// The player's slot's landing script played on the player's ship (only
	// after a landing).
	bool play_landing_script();

	// The slots of the room data's placements, the player's ship (when the
	// player has one and the "player_ship" slider is on) and the ship packages
	// of the market made.
	void init(RoomObject* room, LocationMarket* market);

	// A slot for each ship placement of the room data (defined in
	// gf/RoomControl.h: it reads the room's data).
	inline void create_slots(RoomObject* room);

	// The first slot without a ship whose placement is the player's (-1: none).
	int find_player_slot()
	{
		for (int i = 0; i < count; i++)
		{
			if (ships[i].ship == nullptr && ships[i].dealer_ship == nullptr && ships[i].place->player)
			{
				return i;
			}
		}
		return -1;
	}

	// The first slot without a ship whose placement is for sale (-1: none).
	int find_sale_slot()
	{
		for (int i = 0; i < count; i++)
		{
			if (ships[i].ship == nullptr && ships[i].dealer_ship == nullptr && ships[i].place->forSale)
			{
				return i;
			}
		}
		return -1;
	}

	std::vector<RoomShip> ships;
	int count = 0;						// the room data's ship placements
	int player = -1;					// the player's slot (-1: none)
};

// The instance placed so that its "HpMount" hardpoint lies on the frame (its
// root when it has none); the engine's transform set and the instance updated
// (the dealer's ships and the player's).
void MountInstance(INSTANCE_INDEX instance, const Csys& csys);

#endif // LANCER_GF_ROOMSHIPS_H
