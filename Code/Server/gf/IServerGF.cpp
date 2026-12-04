#include <list>

#include <Common/CacheString.h>
#include <Common/Universe.h>

#include "IServer.h"
#include "ServerInternal.h"
#include "Space/SpaceMessages.h"
#include "gf/BaseDB.h"

/*
 * IServerGF.cpp
 *
 * The base part of IServerImpl: what a player's client asks for while docked
 * (ship, equipment, cargo, money - in multiplayer only while the server
 * knows the player is in a base: BaseEnter accepted it), docking and
 * undocking, the rooms of the base, and the market requests the controllers
 * handle. A base exit or a room exit that does not fit what the server knows
 * disconnects the client.
 */

namespace
{
	// CONTROLLER_MSG_GF_GOOD_BUY / _SELL / _VAPORIZED.
	template <class Info>
	struct GoodMessage
	{
		Info info;
		unsigned int client;
	};

	void SendPlaceMessage(ControllerMessage message, unsigned int place, unsigned int client)
	{
		const ControllerArgs data = { place, client };
		SendControllerMessage(message, &data);
	}

	template <class Info>
	void SendGoodMessage(ControllerMessage message, const Info& info, unsigned int client)
	{
		const GoodMessage<Info> data = { info, client };
		SendControllerMessage(message, &data);
	}

	// Whether a client may change its ship and cargo: always in single
	// player, in multiplayer while it is in a base.
	bool MayOutfit(unsigned int client)
	{
		return SinglePlayer() || Players[client].enteredBase != 0;
	}
}

void IServerImpl::ReqShipArch(unsigned int arch_id, unsigned int client)
{
	if (MayOutfit(client))
	{
		Players[client].set_ship_archetype(arch_id);
	}
}

void IServerImpl::ReqHullStatus(float status, unsigned int client)
{
	if (!Players.is_valid(client) || !MayOutfit(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	if ((player.base & 0x3FFFFFFF) != 0)
	{
		player.set_hull_status(status < 0.0f ? 0.0f : status, true);
	}
}

void IServerImpl::ReqCollisionGroups(const std::list<CollisionGroupDesc>& groups, unsigned int client)
{
	if (MayOutfit(client))
	{
		Players[client].set_collision_groups(groups);
	}
}

void IServerImpl::ReqEquipment(const EquipDescList& equipment, unsigned int client)
{
	if (MayOutfit(client))
	{
		Players[client].set_equipment(equipment);
	}
}

// The cargo comes with the equipment (ReqEquipment); a request of its own
// does nothing.
void IServerImpl::ReqCargo(const EquipDescList&, unsigned int)
{
}

void IServerImpl::ReqAddItem(unsigned int good_id, const char* hardpoint, int count, float status, bool mounted,
	unsigned int client)
{
	if (MayOutfit(client))
	{
		Players[client].add_item(good_id, CacheString(hardpoint), count, status, mounted, false, true);
	}
}

void IServerImpl::ReqRemoveItem(unsigned short slot_id, int count, unsigned int client)
{
	if (MayOutfit(client))
	{
		Players[client].remove_item(slot_id, count, false);
	}
}

void IServerImpl::ReqModifyItem(unsigned short slot_id, const char* hardpoint, int count, float status, bool mounted,
	unsigned int client)
{
	if (MayOutfit(client))
	{
		Players[client].modify_item(slot_id, CacheString(hardpoint), count, status, mounted, false);
	}
}

void IServerImpl::ReqSetCash(int cash, unsigned int client)
{
	if (MayOutfit(client))
	{
		Players[client].set_money(cash);
	}
}

void IServerImpl::ReqChangeCash(int delta, unsigned int client)
{
	if (MayOutfit(client))
	{
		Players[client].adjust_cash(delta, false);
	}
}

void IServerImpl::BaseEnter(unsigned int base_id, unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	if ((player.enteredBase & 0x3FFFFFFF) != 0)
	{
		return;
	}

	Universe::IBase* base = Universe::get_base(base_id);
	if (base == nullptr)
	{
		return;
	}

	// A base in another system than the last one: the player changes
	// systems on the way.
	const unsigned int lastBase = player.unknown410;
	if (lastBase != 0 && base_id != 0 && lastBase != base_id)
	{
		const unsigned int lastSystem = player.system;
		const unsigned int system = base->get_system();

		const SystemExitMessage exit = { lastSystem, system, client };
		SendControllerMessage(CONTROLLER_MSG_SYSTEM_EXIT, &exit);

		player.system = system;

		SystemEnterMessage enter;
		enter.system = system;
		enter.fromSystem = lastSystem;
		enter.client = client;
		SendControllerMessage(CONTROLLER_MSG_SYSTEM_ENTER, &enter);
	}

	player.base = base_id;
	player.unknown3F0 = base_id;
	player.enteredBase = base_id;
	BaseDB::get()->enter_base(client, base_id);
	SendPlaceMessage(CONTROLLER_MSG_BASE_ENTER, base_id, client);

	// What the player owns now is what it may own (the checks against
	// cheating compare with it).
	if (!SinglePlayer())
	{
		player.update_worth();
		player.store_landing_equipment();
	}
}

void IServerImpl::BaseExit(unsigned int base_id, unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	const unsigned int base = player.enteredBase;
	if ((base & 0x3FFFFFFF) == 0 || base_id != base)
	{
		player.send_null_packet();
		return;
	}

	if ((player.location & 0x3FFFFFFF) != 0)
	{
		Server.LocationInfoRequest(player.location, client, false);
		Server.LocationExit(player.location, client);
	}

	SendPlaceMessage(CONTROLLER_MSG_BASE_EXIT, base_id, client);
	BaseDB::get()->exit_base(client, base_id);
	player.save();
	player.unknown410 = player.base;
	player.base = 0;
	player.enteredBase = 0;
}

void IServerImpl::LocationEnter(unsigned int location_id, unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	if ((player.location & 0x3FFFFFFF) != 0 || (player.base & 0x3FFFFFFF) == 0)
	{
		return;
	}

	if (BaseDB::get()->get_room(location_id) != nullptr)
	{
		player.location = location_id;
		BaseDB::get()->enter_location(client, location_id);
		SendPlaceMessage(CONTROLLER_MSG_LOCATION_ENTER, location_id, client);
	}
}

void IServerImpl::LocationExit(unsigned int location_id, unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	if ((player.base & 0x3FFFFFFF) == 0 || (player.location & 0x3FFFFFFF) == 0 || player.location != location_id)
	{
		player.send_null_packet();
		return;
	}

	SendPlaceMessage(CONTROLLER_MSG_LOCATION_EXIT, location_id, client);
	BaseDB::get()->exit_location(client, location_id);
	player.location = 0;
}

void IServerImpl::BaseInfoRequest(unsigned int base_id, unsigned int client, bool enter)
{
	// A client is told about the base it is in only.
	if (Players.is_valid(client) && (!enter || base_id == Players[client].base))
	{
		BaseDB::get()->base_info_request(client, base_id, enter);
	}
}

void IServerImpl::LocationInfoRequest(unsigned int location_id, unsigned int client, bool enter)
{
	if (Players.is_valid(client) && (!enter || location_id == Players[client].location))
	{
		BaseDB::get()->location_info_request(client, location_id, enter);
	}
}

void IServerImpl::GFGoodBuy(const SGFGoodBuyInfo& info, unsigned int client)
{
	SendGoodMessage(CONTROLLER_MSG_GF_GOOD_BUY, info, client);
}

void IServerImpl::GFGoodSell(const SGFGoodSellInfo& info, unsigned int client)
{
	SendGoodMessage(CONTROLLER_MSG_GF_GOOD_SELL, info, client);
}

void IServerImpl::GFGoodVaporized(const SGFGoodVaporizedInfo& info, unsigned int client)
{
	SendGoodMessage(CONTROLLER_MSG_GF_GOOD_VAPORIZED, info, client);
}
