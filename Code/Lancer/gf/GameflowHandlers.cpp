#include <Common/AmbientScriptProperties.h>
#include <Common/CharacterProperties.h>
#include <Common/EquipDescList.h>
#include <Common/MissionVendorAcceptance.h>
#include <Common/MissionVendorProperties.h>
#include <Common/NewsBroadcastProperties.h>
#include <Common/ScriptBehavior.h>
#include <Server/IServer.h>

#include "gf/LocationController.h"
#include "network/ServerConnect.h"
#include "nn/MissionVendor.h"
#include "nn/Player.h"
#include "space/IClientImpl.h"

/*
 * gf/GameflowHandlers.cpp
 *
 * The client's handlers of the server's packets about the player's ship and
 * the game flow: the ship's archetype, hull, collision groups, equipment and
 * items go to nn/Player; the start room and the game-flow lists (characters,
 * script behaviors, ambient scripts, mission computers, news broadcasts) to
 * the location controller, and the mission vendor's answers to
 * nn/MissionVendor.
 */

void IClientImpl::Send_FLPACKET_SERVER_SETSHIPARCH(unsigned int client, unsigned int arch_id)
{
	Player_SetShipArch(arch_id);
}

void IClientImpl::Send_FLPACKET_SERVER_SETHULLSTATUS(unsigned int client, float status)
{
	Player_SetHullStatus(status);
}

void IClientImpl::Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(unsigned int client, CollisionGroupList& groups)
{
	Player_SetCollisionGroups(groups);
}

void IClientImpl::Send_FLPACKET_SERVER_SETEQUIPMENT(unsigned int client, EquipDescVector& equipment)
{
	EquipDescList list(equipment);
	Player_SetEquipment(list);
}

void IClientImpl::Send_FLPACKET_SERVER_SETADDITEM(unsigned int client, unsigned int combined, const EquipDesc& item)
{
	Player_AddItem(combined, item);
}

void IClientImpl::Send_FLPACKET_SERVER_SETREMOVEITEM(unsigned int client, unsigned int result, unsigned short id,
	unsigned int count)
{
	Player_RemoveItem(result, id, count);
}

void IClientImpl::Send_FLPACKET_SERVER_SETSTARTROOM(unsigned int client, unsigned int base, unsigned int room)
{
	locationController.set_start_room(base, room);
}

void IClientImpl::Send_FLPACKET_SERVER_GFUPDATECHAR(unsigned int client, const CharacterProperties& character)
{
	locationController.update_character(character);
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYCHARACTER(unsigned int client, unsigned int room, unsigned int id)
{
	locationController.destroy_character(room, id);
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(unsigned int client, unsigned int room)
{
	locationController.complete_character_list(room);
}

void IClientImpl::Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(unsigned int client, const ScriptBehavior& behavior)
{
	ScriptBehavior patched = behavior;
	patched.skippable = true; // $patch force scripts skippable
	locationController.update_script_behavior(patched);
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(unsigned int client, unsigned int room,
	unsigned int id)
{
	locationController.destroy_script_behavior(room, id);
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(unsigned int client, unsigned int room)
{
	locationController.complete_script_behavior_list(room);
}

void IClientImpl::Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(unsigned int client, const AmbientScriptProperties& script)
{
	locationController.update_ambient_script(script);
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(unsigned int client, unsigned int room,
	unsigned int id)
{
	locationController.destroy_ambient_script(room, id);
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(unsigned int client, unsigned int room)
{
	locationController.complete_ambient_script_list(room);
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(unsigned int client, unsigned int base,
	unsigned int id)
{
	locationController.destroy_mission_computer(base, id);
}

void IClientImpl::Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(unsigned int client,
	const MissionVendorProperties& mission)
{
	locationController.update_mission_computer(mission);
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(unsigned int client, unsigned int base)
{
	locationController.complete_mission_computer_list(base);
}

void IClientImpl::Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(unsigned int client,
	const MissionVendorAcceptance& acceptance)
{
	MissionVendor_Acceptance(acceptance);
}

void IClientImpl::Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(unsigned int client, unsigned int reason)
{
	missionVendorWhyEmpty = reason;
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(unsigned int client, unsigned int base,
	unsigned int id)
{
	locationController.destroy_news_broadcast(base, id);
}

void IClientImpl::Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(unsigned int client, const NewsBroadcastProperties& news)
{
	locationController.update_news_broadcast(news);
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(unsigned int client, unsigned int base)
{
	locationController.complete_news_broadcast_list(base);
}

// The server's MissionSaveB passed on.
void IClientImpl::Send_FLPACKET_SERVER_MISSIONSAVEA(unsigned int client, unsigned int strid)
{
	g_pServer->MissionSaveB(client, strid);
}
