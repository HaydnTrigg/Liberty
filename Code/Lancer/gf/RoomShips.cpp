#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/RtcSlider.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include "gf/DealerShipObject.h"
#include "gf/LocationMarket.h"
#include "gf/RoomControl.h"
#include "gf/RoomShips.h"
#include "gf/ShipObject.h"
#include "nn/Player.h"

/*
 * gf/RoomShips.cpp
 *
 * The ships of a room: one slot for each ship placement of the room data, the
 * player's ship on the first free player's placement, the hulls of the ship
 * packages the base sells on the free placements for sale; the landing's
 * script played on the player's ship when the player has just landed; and
 * MountInstance, which places a model by its "HpMount" hardpoint.
 */

namespace
{
	// The player has just landed (RoomShips::set_landing).
	bool landing = false;
}

RoomShip::~RoomShip()
{
	delete ship;
	ship = nullptr;
	delete dealer_ship;
	dealer_ship = nullptr;
}

void RoomShip::create_dealer_ship(unsigned int good)
{
	DealerShipDesc desc;
	desc.position = place->csys.pos;
	desc.orientation = place->csys.orient;
	desc.casts_shadow = true;
	desc.floor_height = place->csys.pos.y;
	const GoodInfo* package = GoodList::find_by_id(good);
	desc.ship = Archetype::GetShip(GoodList::find_by_id(package->hullGoodID)->shipGoodID);
	desc.equipment = &package->loadout;
	dealer_ship = new DealerShipObject(room, desc);
}

void RoomShip::create_player_ship()
{
	ShipDesc desc;
	desc.position = place->csys.pos;
	desc.orientation = place->csys.orient;
	desc.casts_shadow = true;
	desc.floor_height = place->csys.pos.y;
	malloc_strcpy(&desc.launch_script, place->launchingScript);
	desc.ship = Archetype::GetShip(Player_GetShipArch());
	desc.equipment = Player_GetEquipment();
	ship = new ShipObject(room, desc);
}

bool RoomShip::play_script()
{
	const char* script = place->landingScript;
	if (script == nullptr || ship == nullptr)
	{
		return false;
	}
	ship->play_landing_script(script);
	return true;
}

void RoomShips::set_landing(bool flag)
{
	landing = flag;
}

bool RoomShips::has_landing_script()
{
	return player != -1 && ships[player].place->landingScript != nullptr;
}

bool RoomShips::play_landing_script()
{
	if (!landing || player == -1)
	{
		return false;
	}
	return ships[player].play_script();
}

void RoomShips::init(RoomObject* room, LocationMarket* market)
{
	create_slots(room);

	player = find_player_slot();
	if (player != -1 && Player_GetShipArch() != 0 && RtcSlider::is_enabled("player_ship"))
	{
		ships[player].create_player_ship();
	}

	std::list<const LocationMarketGood*> goods;
	market->find_goods(goods, GoodInfo::SHIP);
	for (const LocationMarketGood* good : goods)
	{
		const int slot = find_sale_slot();
		if (slot != -1)
		{
			ships[slot].create_dealer_ship(good->info.goodID);
		}
	}
}

void MountInstance(INSTANCE_INDEX instance, const Csys& csys)
{
	const ARCHETYPE_INDEX arch = DALib::Engine->get_instance_archetype(instance);
	HardpointInfo info;
	if (!DALib::Hardpoint->retrieve_hardpoint_info(arch, PartName("HpMount"), info))
	{
		info.point = Vector(0.0f, 0.0f, 0.0f);
		info.orientation.set_identity();
	}
	DALib::Engine->release_archetype(arch);

	const Transform mount(info.orientation, info.point);
	DALib::Engine->set_transform(instance, csys.get_transform() * mount.get_inverse());
	DALib::Engine->update_instance(instance, 0, 0.0f);
}
