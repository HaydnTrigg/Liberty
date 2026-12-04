#include <map>
#include <vector>

#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/FmtStr.h>
#include <Common/Reputation.h>

#include "Interface/Win3D.h"
#include "Main.h"
#include "nn/NN_Chat.h"
#include "nn/NN_StoryStar.h"
#include "nn/NN_Trade.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/HUD_Target.h"
#include "space/IClientImpl.h"
#include "space/ObjDB.h"

/*
 * IClientPlayer.cpp
 *
 * The player-side handlers of the client interface (space/IClientS.cpp has
 * the space-side ones): the connection dropped, attitudes and reputations,
 * the mission's objectives and message, the marks the server sets on
 * objects, the interface's settings, the cash and three more of the player's
 * values, the trade window, the server's players and the chat.
 */

namespace
{
	// The missions whose objectives are waypoints (FLPACKET_SETMISSIONOBJECTIVES).
	const unsigned char MISSION_WAYPOINTS_7 = 7;
	const unsigned char MISSION_WAYPOINTS_8 = 8;
}

bool IClientImpl::CDPClientProxy__Disconnect(unsigned int client)
{
	// Single player: true. On line whether the server was connected; main.cpp
	// reports a lost connection and goes back to the intro.
	if (SinglePlayer())
	{
		return true;
	}

	const bool wasConnected = serverConnected;
	clientID = 0;
	if (wasConnected)
	{
		serverConnectionLost = true;
	}
	return wasConnected;
}

void IClientImpl::Send_FLPACKET_SERVER_ADJUSTATTITUDE(unsigned int client, FLPACKET_ADJUSTATTITUDE& info)
{
	// An attitude towards the player's reputation changes.
	const int vibe = info.unknown00;
	const int reputation = Player_GetReputation();
	Reputation::Vibe::AdjustAttitude(vibe, reputation, info.unknown04);
}

void IClientImpl::Send_FLPACKET_SERVER_SETREPUTATION(unsigned int client, FLPACKET_SETREPUTATION& info)
{
	// On line the attitude towards the player and the affiliation; single
	// player the whole reputation with its name (the second name's text when
	// it has one).
	if (!SinglePlayer())
	{
		Reputation::Vibe::EnsureExists(info.vibe);
		Reputation::Vibe::SetAttitudeTowardsPlayer(info.vibe, info.attitude);
		Reputation::Vibe::SetAffiliation(info.vibe, info.affiliation, false);
		return;
	}

	unsigned short buffer[24];
	const unsigned short* name = info.name;
	if (info.secondName.strid)
	{
		info.secondName.sprintf(buffer, 24);
		name = buffer;
	}

	unsigned int rank;
	Reputation::Vibe::GetRank(info.vibe, rank);
	Reputation::Vibe::Set(info.vibe, info.affiliation, rank, info.relationCount,
		reinterpret_cast<const Reputation::Relation*>(info.relations), info.firstName, info.secondName, name);
}

void IClientImpl::Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(const unsigned int& client, FLPACKET_REPLACEMISSIONOBJECTIVE& info)
{
	// An objective of the mission's replaced (none for an objective the
	// client does not have).
	auto it = missionObjectives.find(info.unknown00);
	if (it != missionObjectives.end() && info.unknown20 < it->second.objectives.size())
	{
		MissionObjective& objective = it->second.objectives[info.unknown20];
		objective.text = info.text;
		objective.state = info.unknown1C;
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(const unsigned int& client, FLPACKET_SETMISSIONMESSAGE& info)
{
	StoryStar_SetMissionMessage(info.text, info.unknown18);
}

void IClientImpl::Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(const unsigned int& client,
	FLPACKET_SETMISSIONOBJECTIVES& info)
{
	// The objectives replace all others; the waypoint missions keep none
	// while the player has waypoints.
	missionObjectives.clear();
	if ((info.unknown0C.strid == 0 || info.unknown0C.strid == 1) && Player_GetWaypointCount() > 0 &&
		(info.unknown3C == MISSION_WAYPOINTS_7 || info.unknown3C == MISSION_WAYPOINTS_8))
	{
		return;
	}

	if (info.objectiveCount)
	{
		MissionObjectives& entry = missionObjectives[info.unknown00];
		entry.objectives.reserve(info.objectiveCount);
		for (unsigned int i = 0; i < info.objectiveCount; i++)
		{
			MissionObjective objective;
			objective.text = info.objectives[i].text;
			objective.state = info.objectives[i].unknown18;
			entry.objectives.push_back(objective);
		}
		entry.title = info.unknown0C;
		entry.unknown40 = info.unknown3C;
		entry.text = info.unknown24;
	}
	StoryStar_ShowChangedObjectives();
}

void IClientImpl::Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(const unsigned int& client, FLPACKET_SETMISSIONOBJECTIVESTATE& info)
{
	// An objective's state (none for an objective the client does not have).
	auto it = missionObjectives.find(info.unknown00);
	if (it != missionObjectives.end() && info.unknown04 < it->second.objectives.size())
	{
		it->second.objectives[info.unknown04].state = info.unknown08;
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MARKOBJ(const unsigned int& client, unsigned int object, unsigned int mark)
{
	// A ship, a solar or a loot marked for the player.
	GameObject* target = ObjDB_FindByID(object, OBJDB_SHIP);
	if (!target)
	{
		target = ObjDB_FindByID(object, OBJDB_SOLAR);
	}
	if (!target)
	{
		target = ObjDB_FindByID(object, OBJDB_LOOT);
	}
	if (target)
	{
		static_cast<Simple*>(target)->set_listed(clientID, mark);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(const unsigned int& client, FLPACKET_CFGINTERFACENOTIFICATION& info)
{
	// The target window's or the status window's setting.
	const unsigned int targetWindow = MakeId("target_window");
	const unsigned int statusWindow = MakeId("status_window");
	if (info.unknown00 == targetWindow)
	{
		HUD_SetTargetWindowSetting(info.unknown04);
	}
	else if (info.unknown00 == statusWindow)
	{
		HUD_SetStatusWindowSetting(info.unknown04);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETCASH(const unsigned int& client, unsigned int cash)
{
	Player_SetCash(cash, false);
}

void IClientImpl::Send_FLPACKET_SERVER_SETNUMKILLS(const unsigned int& client, unsigned int kills)
{
	Player_SetNumKills(kills);
}

void IClientImpl::Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(const unsigned int& client, unsigned int successes)
{
	Player_SetNumMissionSuccesses(successes);
}

void IClientImpl::Send_FLPACKET_SERVER_SETMISSIONFAILURES(const unsigned int& client, unsigned int failures)
{
	Player_SetNumMissionFailures(failures);
}

void IClientImpl::PlayerInitiateTrade(unsigned int client, unsigned int target)
{
	// The trade window opens (its constructor sets tradeWindow).
	NeuroNet_CloseWindow();
	Win3D_CreateWindow("NN_Trade", "NN_Trade", nullptr, 0);
	tradeWindow->move_to(Vector(0.0f, 0.35f, -1.4f));
	tradeWindow->show();
	tradeWindow->set_other_ship(target);
	Chat_RemoveTradeRequest(target);
}

void IClientImpl::PlayerAcceptTrade(unsigned int client, unsigned int ship, bool accept)
{
	if (tradeWindow)
	{
		if (ship != playerShip)
		{
			tradeWindow->show_other_acceptance(accept);
		}
		else
		{
			tradeWindow->show_own_acceptance(accept);
		}
	}
}

void IClientImpl::PlayerTradeTarget(unsigned int client, unsigned int result)
{
	// The trade ends; when it was made (1) the player's ship takes the
	// player's new cargo.
	if (tradeWindow)
	{
		if (result == 1)
		{
			GameObject* object = ObjDB_FindByID(playerShip, OBJDB_SHIP);
			if (object)
			{
				CShip* ship = CShip::cast(Ship::cast(object)->cobj);
				ship->sync_cargo(*Player_GetEquipment());
			}
		}
		tradeWindow->handle_message(WIN_COMMAND_HIDE, 0, 0);
	}
	tradeRequestSent = false;
}

void IClientImpl::PlayerSetTradeMoney(unsigned int client, unsigned int ship, unsigned int money)
{
	// Any change ends both sides' acceptance.
	if (tradeWindow)
	{
		if (ship != playerShip)
		{
			tradeWindow->set_other_money(money);
		}
		tradeWindow->show_other_acceptance(false);
		tradeWindow->show_own_acceptance(false);
	}
}

void IClientImpl::PlayerAddTradeEquip(unsigned int client, unsigned int ship, const EquipDesc& item)
{
	if (tradeWindow)
	{
		if (ship != playerShip)
		{
			tradeWindow->add_other_item(item);
		}
		tradeWindow->show_other_acceptance(false);
		tradeWindow->show_own_acceptance(false);
	}
}

void IClientImpl::PlayerRemoveTradeEquip(unsigned int client, unsigned int ship, const EquipDesc& item)
{
	if (tradeWindow)
	{
		if (ship != playerShip)
		{
			tradeWindow->remove_other_item(item);
		}
		tradeWindow->show_other_acceptance(false);
		tradeWindow->show_own_acceptance(false);
	}
}

void IClientImpl::PlayerRequestTrade(unsigned int client, unsigned int ship)
{
	// Another player asks the player to trade.
	GameObject* object = ObjDB_FindByID(ship, OBJDB_SHIP);
	if (object && object->kind == OBJDB_SHIP)
	{
		static_cast<Ship*>(object)->tradeRequested = true;
		Chat_AddTradeRequest(ship);
	}
	tradeRequests++;
}

void IClientImpl::PlayerStopTradeRequest(unsigned int client, unsigned int ship)
{
	GameObject* object = ObjDB_FindByID(ship, OBJDB_SHIP);
	if (object && object->kind == OBJDB_SHIP)
	{
		static_cast<Ship*>(object)->tradeRequested = false;
		Chat_RemoveTradeRequest(ship);
	}
	tradeRequestSent = false;
	tradeRequests--;
}

void IClientImpl::DispatchChat(CHAT_ID to, CHAT_ID from, unsigned long size, const void* rdl)
{
	Chat_Receive(from, rdl, size);
}

void IClientImpl::Send_FLPACKET_SERVER_PLAYERLIST(unsigned int client, const unsigned short* name, unsigned int player,
	char quiet)
{
	// A player on the server (announced unless 'quiet').
	Chat_AddMember(name, player, quiet == 0);
}

void IClientImpl::PlayerIsLeavingServer(unsigned int client, unsigned int player)
{
	Chat_RemoveMember(player, true);
}
