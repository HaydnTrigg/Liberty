#include <list>


#include <Common/Archetype.h>
#include <Common/CFLIDMaker.h>
#include <Common/CPlayerTradeOffer.h>
#include <Common/CShip.h>
#include <Common/CSolar.h>
#include <Common/IBehaviorManager.h>
#include <Common/PhySys.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>

#include "IServer.h"
#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/EqObj.h"
#include "Space/Ship.h"
#include "Space/Solar.h"
#include "Space/SpaceDefs.h"
#include "Space/SpaceMessages.h"

/*
 * IServerS.cpp
 *
 * What a player's client asks for in space (the space part of
 * IServerImpl): the objects are looked up by id and the requests handed to
 * the object (its IObjAffect side) or to the star system it is in. The
 * multiplayer server checks the requests that could cheat (a ship that is
 * not the player's, a launch without the ship the server handed out). And
 * the trade between players.
 */

namespace
{
	// The throttle a launched player's ship starts with.
	const float LAUNCH_THROTTLE = 0.2f;

	// The trade results (IClient::PlayerTradeTarget).
	const int TRADE_STOPPED = 0;
	const int TRADE_DONE = 1;
	const int TRADE_REFUSED = 2;
	const int TRADE_MISSING = 3;
	const int TRADE_ENDED = 4;
	const int TRADE_NO_ROOM = 5;
	const int TRADE_BUSY = 6;

	// The object of a ship id that is alive (null: none).
	GameObject* LiveShip(unsigned int id)
	{
		GameObject* object = FindGameObject(id);
		return object != nullptr && !object->is_dead() ? object : nullptr;
	}

	// Whether the player still has every item of an offer (each taken from a
	// copy of the player's items).
	bool HasOffered(PlayerData& player, CPlayerTradeOffer* offer)
	{
		EquipDescList items = player.get_equip_desc_list();
		for (const EquipDesc& item : offer->GetList().equip)
		{
			const EquipDesc* cargo = items.find_matching_cargo(item.get_arch_id(), item.get_count(), item.get_status());
			if (cargo == nullptr)
			{
				return false;
			}
			items.remove_equipment_item(cargo->get_id(), item.get_count());
		}
		return true;
	}

	// The items of an offer go from one player to the other.
	void HandOver(PlayerData& from, PlayerData& to, CPlayerTradeOffer* offer)
	{
		for (const EquipDesc& item : offer->GetList().equip)
		{
			from.remove_cargo(item.get_arch_id(), item.get_count(), item.get_status(), true);
			to.add_cargo(item.get_arch_id(), item.get_count(), item.get_status(), false, true);
		}
	}
}

//-----------------------------------------------------------------------------
// Jumping, launching and docking
//-----------------------------------------------------------------------------

void IServerImpl::SystemSwitchOutComplete(unsigned int ship, unsigned int client)
{
	// The player's ship went through a jump gate or hole (in space, flying its
	// own ship): it comes out of the gate the first one leads to, in the
	// other system.
	if (!Players.is_valid(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	GameObject* object;
	StarSystem* system;
	if ((player.base & ID_MASK) != 0 || (player.ship & ID_MASK) == 0 || !FindObject(ship, object, system) ||
		system == nullptr || object->csimple()->GetOwnerPlayer() != client)
	{
		return;
	}

	Ship* jumping = static_cast<Ship*>(object);
	GameObject* gate = system->find(jumping->jumpGate, OBJ_GATES);
	CSolar* solar = gate != nullptr ? CObjectCast<CSolar>(gate) : nullptr;
	if (solar == nullptr)
	{
		return;
	}

	const unsigned int toSystem = solar->jumpSystem;
	ID_String arrival;
	arrival.id = solar->jumpObject;

	StarSystem* destination = FindStarSystem(toSystem);
	if (destination == nullptr)
	{
		SERVER_ERROR("%s", "FATAL: Couldn't find gate destination system!");
		return;
	}

	ShipJumpedMessage jumped;
	jumped.system = system->get_id();
	jumped.ship = ship;
	jumped.gate = jumping->jumpGate;
	SendControllerMessage(CONTROLLER_MSG_SHIP_JUMPED, &jumped);

	PhySys::CreateParms parms;
	system->remove_ship(object, &parms);
	system->leave(client, toSystem);
	destination->enter(client);

	GameObject* arrivalObject = destination->find_solar(arrival.id);
	Vector position;
	Matrix orientation;
	if (arrivalObject != nullptr)
	{
		static_cast<Solar*>(arrivalObject)->get_arrival_point(object, position, orientation);
	}
	else
	{
		SERVER_ERROR("Couldn't find arrival gate %s.", arrival.get_string());
		position.zero();
		orientation.set_identity();
	}

	destination->add_ship(object, &parms, position, orientation);
	destination->jump_in(object, arrivalObject, position, orientation);
	player.system = toSystem;

	// (The original took the id of a missing arrival gate.)
	SystemEnterMessage enter;
	enter.system = destination->get_id();
	enter.client = client;
	enter.fromSystem = system->get_id();
	enter.gate = arrivalObject != nullptr ? arrivalObject->get_id() : 0;
	enter.position = position;
	SendControllerMessage(CONTROLLER_MSG_SYSTEM_ENTER, &enter);

	player.save();
}

void IServerImpl::RequestCreateShip(unsigned int client)
{
	// The id of the ship the player launches with: the one handed out before,
	// or a new one.
	if (!Players.is_valid(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	if ((player.createdShip & ID_MASK) != 0)
	{
		pClient->Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(client, true, player.createdShip);
		return;
	}

	unsigned int id = 0;
	bool valid = false;
	CFLIDMaker* ids = CFLIDMaker::GetInstance();
	if (ids != nullptr)
	{
		id = ids->AllocateObjectID();
		valid = (id & ID_MASK) != 0;
	}

	// (The original stored an undefined id when there was no id maker.)
	player.createdShip = id;
	pClient->Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(client, valid, id);
}

void IServerImpl::LaunchComplete(unsigned int base_id, unsigned int ship)
{
	GameObject* object = FindGameObject(ship);
	if (object != nullptr)
	{
		object->instant_dock(base_id);
	}
}

void IServerImpl::JumpInComplete(unsigned int system_id, unsigned int ship)
{
	GameObject* object = FindGameObject(ship);
	if (object != nullptr)
	{
		object->send_message(system_id);
	}
}

void IServerImpl::PlayerLaunch(unsigned int ship, unsigned int client)
{
	// A player launches (from a base, or into the game) with the ship id
	// RequestCreateShip handed out.
	if (!Players.is_valid(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	if ((player.ship & ID_MASK) != 0 || (player.createdShip & ID_MASK) == 0 || ship != player.createdShip)
	{
		return;
	}

	StarSystem* system = FindStarSystem(player.system);
	if (system == nullptr)
	{
		return;
	}

	player.prepare_launch();
	system->enter(client);

	PlayerLaunchMessage launchMessage;
	launchMessage.client = client;
	launchMessage.base = player.unknown410;
	SendControllerMessage(CONTROLLER_MSG_PLAYER_LAUNCH, &launchMessage);

	NewShipInfo create;
	create.info.archID = player.get_ship_archetype();
	create.info.groupID = Players.GetGroupID(client);

	Archetype::Ship* archetype = Archetype::GetShip(create.info.archID);
	archetype->load();

	// Where the ship comes out: its mount point at the launch position.
	Vector mount;
	HardpointPositionA(archetype->engineIndex, "HpMount", &mount, nullptr);

	unsigned int dockObject = 0;
	int dockIndex = -1;
	GetLaunchPosition(client, dockObject, dockIndex, create.info.pos, create.info.orientation);
	mount = Matrix(create.info.orientation) * mount;
	create.info.pos -= mount;

	FLPACKET_LAUNCH launch;
	launch.unknown00 = ship;
	launch.unknown04 = dockObject;
	launch.unknown08 = dockIndex;
	launch.unknown0C = create.info.orientation;
	launch.unknown1C = create.info.pos;
	pClient->Send_FLPACKET_SERVER_LAUNCH(client, launch);

	// A multiplayer client learns the group and the affiliation of its ship.
	if (!SinglePlayer())
	{
		pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_6(client, ship, create.info.groupID);

		unsigned int affiliation = static_cast<unsigned int>(-1);
		const int reputation = player.reputation;
		Reputation::Vibe::GetAffiliation(reputation, affiliation, false);
		pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_2(client, ship, affiliation);
	}

	create.info.velocity = Vector(0.0f, 0.0f, 0.0f);
	create.info.id = ship;
	create.info.ownerPlayer = client;
	create.info.angularVelocity = Vector(0.0f, 0.0f, 0.0f);
	create.info.vibe = player.reputation;
	create.info.costume = player.commCostume;
	create.info.voiceID = CreateID(player.voice.data);
	create.info.hitPts = static_cast<int>(player.get_relative_health() * archetype->hitPoints);
	create.info.equipment = EquipDescVector(player.get_equip_desc_list());
	create.info.collisionGroups = player.get_collision_groups();

	unsigned int rank;
	Reputation::Vibe::GetRank(create.info.vibe, rank);
	create.info.rank = rank;
	create.info.throttle = LAUNCH_THROTTLE;

	Ship* newShip = system->create_ship(create);
	archetype->Release();

	// From a dock the ship is invulnerable until the client reports the
	// launch complete.
	if (dockObject != 0)
	{
		newShip->set_launch_invulnerable();
	}

	if (SinglePlayer())
	{
		newShip->cobj->beam_object(create.info.pos, Matrix(create.info.orientation), false);
	}

	player.ship = create.info.id;

	PlayerLaunchedMessage launched;
	launched.client = client;
	launched.system = system->get_id();
	launched.dockObject = dockObject;
	launched.dockIndex = dockIndex;
	SendControllerMessage(CONTROLLER_MSG_PLAYER_LAUNCHED, &launched);
}

void IServerImpl::Dock(const unsigned int& base, const unsigned int& client)
{
	// The player's ship lands on a base (in another system: the player moves
	// there at once).
	GameObject* object;
	StarSystem* system;
	if (!FindObject(Players[client].ship, object, system))
	{
		return;
	}

	Universe::IBase* ibase = Universe::get_base(base);
	if (ibase == nullptr)
	{
		return;
	}

	system->queue_dock(object, nullptr, base, true);
	if (ibase->get_system() == Players[client].system)
	{
		return;
	}

	system->update(0.2f);
	Players[client].flush_visits();

	SystemExitMessage exit;
	exit.system = system->get_id();
	exit.client = client;
	exit.toSystem = ibase->get_system();
	SendControllerMessage(CONTROLLER_MSG_SYSTEM_EXIT, &exit);

	Players[client].system = exit.toSystem;

	SystemEnterMessage enter;
	enter.system = exit.toSystem;
	enter.client = client;
	enter.fromSystem = system->get_id();
	enter.gate = 0;
	SendControllerMessage(CONTROLLER_MSG_SYSTEM_ENTER, &enter);
}

//-----------------------------------------------------------------------------
// The ship
//-----------------------------------------------------------------------------

void IServerImpl::SPObjUpdate(const SSPObjUpdateInfo& info, unsigned int client)
{
	// A multiplayer client's position of its ship (one too far out is
	// destroyed: PlayerData::check_position).
	if (SinglePlayer())
	{
		return;
	}

	StarSystem* system = FindObjectSystem(info.objID);
	if (system != nullptr && (!Players.is_valid(client) || Players[client].check_position(info.pos, info.timestamp)))
	{
		system->update_object(info, client);
	}
}

void IServerImpl::SPMunitionCollision(const SSPMunitionCollisionInfo& info, unsigned int client)
{
	// Only from a player in space whose ship is alive.
	if (!Players.is_valid(client))
	{
		return;
	}

	PlayerData& player = Players[client];
	if ((player.ship & ID_MASK) == 0 || player.get_relative_health() <= 0.0001)
	{
		return;
	}

	StarSystem* system = FindObjectSystem(info.unknown08);
	if (system != nullptr)
	{
		system->munition_collision(info);
	}
}

void IServerImpl::SPObjCollision(const SSPObjCollisionInfo& info, unsigned int)
{
	GameObject* object;
	StarSystem* system;
	if (FindObject(info.unknown08, object, system) && system != nullptr)
	{
		system->object_collision(info, object);
	}
}

void IServerImpl::SPBadLandsObjCollision(const SSPBadLandsObjCollisionInfo& info, unsigned int)
{
	StarSystem* system = FindObjectSystem(info.unknown04);
	if (system != nullptr)
	{
		system->badlands_collision(info);
	}
}

void IServerImpl::MineAsteroid(unsigned int system_id, const Vector& pos, unsigned int crate_id, unsigned int loot_id, unsigned int count,
	unsigned int)
{
	// (The original did not look whether the system exists.)
	StarSystem* system = FindStarSystem(system_id);
	if (system != nullptr)
	{
		system->spawn_loot(pos, crate_id, loot_id, count);
	}
}

void IServerImpl::Hail(unsigned int arg1, unsigned int arg2, unsigned int arg3)
{
	GameObject* object;
	StarSystem* system;
	if (FindObject(arg1, object, system))
	{
		HailMessage message = { arg1, arg2, arg3 };
		SendControllerMessage(CONTROLLER_MSG_HAIL, &message);
	}
}

void IServerImpl::CommComplete(unsigned int target, unsigned int source, unsigned int voiceLineHash, CommResult result)
{
	// The system of the second object, or of the first (0: neither is found;
	// the original left it undefined then).
	CommCompleteMessage message = {};
	StarSystem* system = FindObjectSystem(source);
	if (system == nullptr)
	{
		system = FindObjectSystem(target);
	}
	if (system != nullptr)
	{
		message.system = system->get_id();
	}

	message.arg2 = source;
	message.arg1 = target;
	message.arg3 = voiceLineHash;
	message.result = result;
	SendControllerMessage(CONTROLLER_MSG_COMM_COMPLETE, &message);
}

void IServerImpl::RequestEvent(int type, unsigned int ship, unsigned int target, unsigned int param, unsigned long unknown, unsigned int)
{
	GameObject* object = FindGameObject(ship);
	if (object != nullptr)
	{
		object->request_event(type, target, param, unknown, nullptr);
	}
}

void IServerImpl::RequestCancel(int type, unsigned int ship, unsigned int target, unsigned long unknown, unsigned int)
{
	GameObject* object = FindGameObject(ship);
	if (object != nullptr)
	{
		object->request_cancel(type, target, unknown);
	}
}

void IServerImpl::ActivateEquip(unsigned int client, const XActivateEquip& info)
{
	GameObject* ship = LiveShip(info.ship);
	if (ship != nullptr)
	{
		ship->toggle_item(info.id, info.activate, client);
	}
}

void IServerImpl::ActivateCruise(unsigned int client, const XActivateCruise& info)
{
	GameObject* ship = LiveShip(info.ship);
	if (ship != nullptr)
	{
		ship->toggle_cruise(info.activate, info.unknown05, client);
	}
}

void IServerImpl::ActivateThrusters(unsigned int client, const XActivateThrusters& info)
{
	GameObject* ship = LiveShip(info.ship);
	if (ship != nullptr)
	{
		ship->toggle_thrusters(info.activate, client);
	}
}

void IServerImpl::GoTradelane(unsigned int client, const XGoTradelane& info)
{
	// Only for the player's own ship.
	if (info.ship != Players[client].ship)
	{
		return;
	}

	StarSystem* system = FindObjectSystem(info.ship);
	if (system != nullptr)
	{
		system->go_tradelane(info.ship, info.ring1, info.ring2, info.instant, 0.0f);
	}
}

void IServerImpl::StopTradelane(unsigned int client, unsigned int ship, unsigned int ring1, unsigned int ring2)
{
	if (ship != Players[client].ship)
	{
		return;
	}

	StarSystem* system = FindObjectSystem(ship);
	if (system != nullptr)
	{
		system->stop_tradelane(ship, ring1, ring2);
	}
}

void IServerImpl::TractorObjects(unsigned int client, const XTractorObjects& info)
{
	GameObject* ship = LiveShip(info.ship);
	if (ship == nullptr)
	{
		return;
	}

	std::vector<IObjRW*> objects;
	for (unsigned int id : info.objects)
	{
		GameObject* target = FindGameObject(id);
		if (target != nullptr)
		{
			objects.push_back(target);
		}
	}
	ship->tractor_objects(info.unknown04, objects, client);
}

void IServerImpl::SetTarget(unsigned int client, const XSetTarget& info)
{
	// The ship's target, or one of its guns'.
	GameObject* ship = LiveShip(info.ship);
	if (ship == nullptr)
	{
		return;
	}

	if (info.slot == SUBOBJ_ID_NONE)
	{
		ship->set_target(FindGameObject(info.target), info.subObjID, client);
	}
	else
	{
		ship->set_gun_target(info.slot, FindGameObject(info.target), info.subObjID, client);
	}
}

void IServerImpl::JettisonCargo(unsigned int client, const XJettisonCargo& info)
{
	GameObject* ship = LiveShip(info.ship);
	if (ship != nullptr)
	{
		Players[client].terminate_trade();
		ship->jettison_cargo(info.slot, info.count, client);
	}
}

void IServerImpl::FireWeapon(unsigned int client, const XFireWeaponInfo& info)
{
	GameObject* ship = LiveShip(info.object);
	if (ship != nullptr)
	{
		Players[client].terminate_trade();
		ship->fire_weapons(info.hpIds.data(), static_cast<unsigned int>(info.hpIds.size()), &info.target, client);
	}
}

void IServerImpl::SPRequestUseItem(const SSPUseItem& info, unsigned int client)
{
	GameObject* ship = LiveShip(info.unknown00);
	if (ship != nullptr && ship->use_item(info.unknown04, info.unknown06, client) == 0)
	{
		Players[client].terminate_trade();
	}
}

void IServerImpl::SPRequestInvincibility(unsigned int ship, bool enable, InvincibilityReason reason, unsigned int client)
{
	// A player's ship may be made invulnerable on its way to a dock (and for
	// the one other reason); it may always be made vulnerable again.
	if (!Players.is_valid(client) || Players[client].ship != ship)
	{
		return;
	}

	Invulnerability invulnerability;
	invulnerability.id = reason;
	invulnerability.invulnerable = enable;
	invulnerability.playerProof = enable;
	invulnerability.maxHitPtsLoss = enable ? 0.0f : 1.0f;

	if (enable)
	{
		if (reason == INVULNERABLE_DOCKING)
		{
			StarSystem* system = FindStarSystem(Players[client].system);
			if (system == nullptr)
			{
				return;
			}

			std::list<IObjRW*> docks;
			system->find_docking(docks, 0);
			bool docking = false;
			for (IObjRW* dock : docks)
			{
				if (static_cast<EqObj*>(dock)->is_docking(ship))
				{
					docking = true;
					break;
				}
			}
			if (!docking)
			{
				return;
			}
		}
		else if (reason != INVULNERABLE_OTHER)
		{
			return;
		}
	}

	GameObject* object = LiveShip(ship);
	if (object != nullptr)
	{
		object->set_invulnerability(invulnerability);
	}
}

void IServerImpl::SetManeuver(unsigned int client, const XSetManeuver& info)
{
	GameObject* object = FindGameObject(info.unknown04);
	CEqObj* eqobj = object != nullptr ? CObjectCast<CEqObj>(object) : nullptr;
	if (eqobj == nullptr)
	{
		return;
	}

	IBehaviorManager* behavior = eqobj->get_behavior_interface();
	if (behavior != nullptr)
	{
		IBehaviorManager::Message message;
		message.type = BEHAVIOR_MSG_MANEUVER;
		message.data = &info;
		behavior->receive(message);
	}

	if (SinglePlayer())
	{
		ManeuverMessage maneuver;
		maneuver.ship = info.unknown04;
		maneuver.maneuver = info.unknown08;
		maneuver.client = client;
		SendControllerMessage(CONTROLLER_MSG_MANEUVER, &maneuver);
	}
}

//-----------------------------------------------------------------------------
// What the client keeps on the server, and asks of the controllers
//-----------------------------------------------------------------------------

void IServerImpl::SetWeaponGroup(unsigned int client, const std::string& groups)
{
	if (Players.is_valid(client))
	{
		Players[client].set_weapon_groups(groups.c_str());
	}
}

void IServerImpl::SetVisitedState(unsigned int client, const std::vector<VisitEntry>& visits)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	for (const VisitEntry& visit : visits)
	{
		Players[client].set_visit(visit.id, visit.flags);
	}
}

void IServerImpl::RequestBestPath(unsigned int client, const BestPath& request)
{
	// The two ends of the path are the first two waypoints.
	if (!Players.is_valid(client) || request.waypoints.size() < 2)
	{
		return;
	}

	BestPathMessage message;
	message.client = client;
	message.id = request.id;
	message.fromSystem = request.waypoints[0].system;
	message.toSystem = request.waypoints[1].system;
	message.from = request.waypoints[0].position;
	message.to = request.waypoints[1].position;
	SendControllerMessage(CONTROLLER_MSG_BEST_PATH, &message);
}

void IServerImpl::RequestPlayerStats(unsigned int client)
{
	if (Players.is_valid(client))
	{
		const unsigned int player = client;
		SendControllerMessage(CONTROLLER_MSG_PLAYER_STATS, &player);
	}
}

void IServerImpl::PopUpDialog(unsigned int client, unsigned int button)
{
	struct
	{
		unsigned int client;
		unsigned int button;
	} message = { client, button };
	SendControllerMessage(CONTROLLER_MSG_POPUP_DIALOG, &message);
}

void IServerImpl::RequestGroupPositions(unsigned int client)
{
	// Where the other members of the player's group are (none without a
	// group).
	if (!Players.is_valid(client))
	{
		return;
	}

	std::vector<GroupPosition> positions;
	if (CPlayerGroup* group = Players[client].group)
	{
		const int count = group->GetMemberCount();
		for (int i = 0; i < count; i++)
		{
			const unsigned int member = group->GetMember(i);
			if (member == client)
			{
				continue;
			}

			const PlayerData& player = Players[member];
			GroupPosition& position = positions.emplace_back();
			position.system = player.system;
			position.reputation = player.reputation;
			if (player.ship != 0)
			{
				// (The original did not look whether the system exists.)
				StarSystem* system = FindStarSystem(player.system);
				GameObject* object = system != nullptr ? system->find(player.ship, OBJ_SHIPS) : nullptr;
				if (object != nullptr)
				{
					position.position = object->get_position();
				}
			}
			else
			{
				position.base = player.base;
			}
		}
	}

	pClient->Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(client, positions);
}

void IServerImpl::SetMissionLog(unsigned int client, const MissionLogData& log)
{
	if (Players.is_valid(client))
	{
		Players[client].set_mission_log(log);
	}
}

void IServerImpl::SetInterfaceState(unsigned int client, int state)
{
	if (Players.is_valid(client))
	{
		Players[client].interfaceState = state;
	}
}

void IServerImpl::RequestRankLevel(unsigned int client)
{
	// The rank (a multiplayer client gets -1).
	if (Players.is_valid(client))
	{
		pClient->Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(client, SinglePlayer() ? Players[client].get_rank() : -1);
	}
}

void IServerImpl::SPScanCargo(const unsigned int& scanner, const unsigned int& target, unsigned int)
{
	struct
	{
		unsigned int scanner;
		unsigned int target;
	} message = { scanner, target };
	SendControllerMessage(CONTROLLER_MSG_SCAN_CARGO, &message);
}

void IServerImpl::DumpPacketStats(const char* file_name)
{
	if (pClient != nullptr)
	{
		pClient->DumpPacketStats(file_name);
	}
}

//-----------------------------------------------------------------------------
// Trade
//-----------------------------------------------------------------------------
//
// A player asks another for a trade (RequestTrade); when the other asks back
// the trade starts (InitiateTrade): each side has an offer of money and
// items, the other side sees it. When both accepted, the items and the
// money change hands (AcceptTrade).

void IServerImpl::InitiateTrade(unsigned int client, unsigned int target)
{
	if (!Players.is_valid(target) || Players[target].tradePartner != client || client == target)
	{
		TerminateTrade(client, TRADE_REFUSED);
		return;
	}

	if (Players[client].tradeOffer != nullptr)
	{
		TerminateTrade(client, TRADE_ENDED);
	}

	if (Players[target].tradeOffer != nullptr)
	{
		pClient->PlayerTradeTarget(client, TRADE_BUSY);
		return;
	}

	CPlayerTradeOffer* offer = new CPlayerTradeOffer;
	CPlayerTradeOffer* other = new CPlayerTradeOffer;
	offer->SetSourcePlayerID(client);
	offer->SetTargetPlayerID(target);
	offer->targetOffer = other;
	other->SetSourcePlayerID(target);
	other->SetTargetPlayerID(client);
	other->targetOffer = offer;
	Players[client].tradeOffer = offer;
	Players[target].tradeOffer = other;

	StopTradeRequest(target);
	pClient->PlayerInitiateTrade(client, Players[target].ship);
	pClient->PlayerInitiateTrade(target, Players[client].ship);
}

void IServerImpl::TerminateTrade(unsigned int client, int accepted)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	CPlayerTradeOffer* offer = Players[client].tradeOffer;
	if (offer != nullptr)
	{
		Players[client].tradeOffer = nullptr;

		// The partner's side ends too.
		const unsigned int partner = offer->GetTargetPlayerID();
		CPlayerTradeOffer* other = partner != 0 ? offer->GetTargetOffer() : nullptr;
		if (other != nullptr)
		{
			Players[partner].tradeOffer = nullptr;
			delete other;
			pClient->PlayerTradeTarget(partner, accepted);
		}
		delete offer;
	}
	pClient->PlayerTradeTarget(client, accepted);
}

void IServerImpl::AcceptTrade(unsigned int client, bool accept)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	CPlayerTradeOffer* offer = Players[client].tradeOffer;
	if (offer == nullptr)
	{
		return;
	}

	offer->SetAccepted(accept);

	PlayerData& player = Players[client];
	PlayerData& partner = Players[offer->GetTargetPlayerID()];
	pClient->PlayerAcceptTrade(offer->GetTargetPlayerID(), player.ship, accept);

	CPlayerTradeOffer* other = partner.tradeOffer;
	if (!other->GetAccepted() || !offer->GetAccepted())
	{
		return;
	}

	// Both accepted: each must still have the money and the items offered,
	// and room for what it gets.
	if (offer->GetMoneyOffered() > static_cast<unsigned long>(player.get_money()) ||
		other->GetMoneyOffered() > static_cast<unsigned long>(partner.get_money()))
	{
		TerminateTrade(client, TRADE_MISSING);
		return;
	}

	GameObject* ship = FindGameObject(player.ship);
	GameObject* partnerShip = FindGameObject(partner.ship);
	CShip* cship = CObjectCast<CShip>(ship);
	CShip* partnerCShip = CObjectCast<CShip>(partnerShip);

	if (!HasOffered(player, offer) || !HasOffered(partner, other))
	{
		TerminateTrade(client, TRADE_MISSING);
		return;
	}

	const int offered = static_cast<int>(offer->GetList().get_cargo_space_occupied());
	const int received = static_cast<int>(other->GetList().get_cargo_space_occupied());
	const int capacity = static_cast<int>(Archetype::GetShip(player.get_ship_archetype())->holdSize);
	const int playerSpace = static_cast<int>(capacity - player.get_equip_desc_list().get_cargo_space_occupied()) - received + offered;
	const int partnerCapacity = static_cast<int>(Archetype::GetShip(partner.get_ship_archetype())->holdSize);
	const int partnerSpace = static_cast<int>(partnerCapacity - partner.get_equip_desc_list().get_cargo_space_occupied()) - offered +
		received;
	if (playerSpace < 0 || partnerSpace < 0)
	{
		TerminateTrade(client, TRADE_NO_ROOM);
		return;
	}

	player.adjust_cash(other->GetMoneyOffered() - offer->GetMoneyOffered(), true);
	partner.adjust_cash(offer->GetMoneyOffered() - other->GetMoneyOffered(), true);
	HandOver(player, partner, offer);
	HandOver(partner, player, other);

	// The ships' cargo follows; the other players are told.
	cship->sync_cargo(player.get_equip_desc_list());
	partnerCShip->sync_cargo(partner.get_equip_desc_list());

	StarSystem* system = FindObjectSystem(cship->get_id());
	system->send_cargo(ship);
	system->send_cargo(partnerShip);
	TerminateTrade(client, TRADE_DONE);
}

void IServerImpl::SetTradeMoney(unsigned int client, unsigned long money)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	CPlayerTradeOffer* offer = Players[client].tradeOffer;
	if (offer == nullptr)
	{
		TerminateTrade(client, TRADE_REFUSED);
		return;
	}

	// A change unaccepts both sides.
	if (offer->GetTargetOffer() != nullptr)
	{
		offer->GetTargetOffer()->SetAccepted(false);
	}
	offer->SetMoneyOffered(money);
	offer->SetAccepted(false);
	pClient->PlayerSetTradeMoney(client, Players[client].ship, money);
	pClient->PlayerSetTradeMoney(offer->GetTargetPlayerID(), Players[client].ship, money);
}

void IServerImpl::AddTradeEquip(unsigned int client, const EquipDesc& item)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	CPlayerTradeOffer* offer = Players[client].tradeOffer;
	if (offer == nullptr)
	{
		TerminateTrade(client, TRADE_REFUSED);
		return;
	}

	if (offer->GetTargetOffer() != nullptr)
	{
		offer->GetTargetOffer()->SetAccepted(false);
	}
	offer->equipment.add_equipment_item(item, arch_is_combinable(item.get_arch_id()));
	offer->SetAccepted(false);
	pClient->PlayerAddTradeEquip(client, Players[client].ship, item);
	pClient->PlayerAddTradeEquip(offer->GetTargetPlayerID(), Players[client].ship, item);
}

void IServerImpl::DelTradeEquip(unsigned int client, const EquipDesc& item)
{
	if (!Players.is_valid(client))
	{
		return;
	}

	CPlayerTradeOffer* offer = Players[client].tradeOffer;
	if (offer == nullptr)
	{
		TerminateTrade(client, TRADE_REFUSED);
		return;
	}

	if (offer->GetTargetOffer() != nullptr)
	{
		offer->GetTargetOffer()->SetAccepted(false);
	}

	const EquipDesc* cargo = offer->equipment.find_matching_cargo(item.get_arch_id(), item.get_count(), item.get_status());
	if (cargo != nullptr)
	{
		offer->equipment.remove_equipment_item(cargo->get_id(), item.get_count());
	}
	offer->SetAccepted(false);
	pClient->PlayerRemoveTradeEquip(client, Players[client].ship, item);
	pClient->PlayerRemoveTradeEquip(offer->GetTargetPlayerID(), Players[client].ship, item);
}

void IServerImpl::RequestTrade(unsigned int client, unsigned int target)
{
	// A request the other side made already starts the trade.
	if (!Players.is_valid(client) || !Players.is_valid(target) || Players[client].tradeOffer != nullptr)
	{
		return;
	}

	if (Players[target].tradePartner == client)
	{
		InitiateTrade(client, target);
	}
	else
	{
		Players[client].request_trade(target);
	}
}

void IServerImpl::StopTradeRequest(unsigned int client)
{
	if (Players.is_valid(client))
	{
		pClient->PlayerTradeTarget(client, TRADE_STOPPED);
		Players[client].stop_trade_request(true);
	}
}
