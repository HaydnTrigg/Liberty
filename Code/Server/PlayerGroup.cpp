#include <stdarg.h>
#include <wchar.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "SysDB.h"
#include "Space/GameObject.h"

/*
 * PlayerGroup.cpp
 *
 * The groups of players: the members' client ids and the clients invited.
 * The members keep the mission of the group (PlayerData::missionID /
 * missionSetBy). What a client is told about its group travels as chat
 * (SendGroupMessage); a member's ship carries the group id, which its star
 * system passes on to the players who see it.
 */

std::map<unsigned int, CPlayerGroup*> CPlayerGroup::s_GroupIDToGroupPtrMap;
unsigned int CPlayerGroup::s_uiGroupID;

namespace
{
	// The group messages (BaseGroupMessage::Type) this file sends.
	const BaseGroupMessage::Type GROUP_MEMBER_ADDED = static_cast<BaseGroupMessage::Type>(6);
	const BaseGroupMessage::Type GROUP_YOU_LEFT = static_cast<BaseGroupMessage::Type>(7);
	const BaseGroupMessage::Type GROUP_MEMBER_LEFT = static_cast<BaseGroupMessage::Type>(8);

	// Gives a player's ship the group id and lets its star system tell the
	// players who see it.
	void SetShipGroup(const PlayerData& player, unsigned int group)
	{
		GameObject* object;
		StarSystem* system;
		if (!FindObject(player.ship, object, system) || object == nullptr)
		{
			return;
		}

		IObjRW* found = object;
		CShip* ship = const_cast<CShip*>(CObjectCast<CShip>(found->cobject()));
		if (ship == nullptr)
		{
			return;
		}

		ship->groupID = group;
		auto it = SysDB::SysMap.find(player.system);
		if (it != SysDB::SysMap.end())
		{
			it->second.ship_group_changed(player.ship);
		}
	}
}

CPlayerGroup::CPlayerGroup()
{
	id = ++s_uiGroupID;
	s_GroupIDToGroupPtrMap[id] = this;
}

CPlayerGroup::~CPlayerGroup()
{
	if (id == s_uiGroupID)
	{
		s_uiGroupID--;
	}
	s_GroupIDToGroupPtrMap.erase(id);
}

CPlayerGroup* CPlayerGroup::FromGroupID(unsigned int id)
{
	auto it = s_GroupIDToGroupPtrMap.find(id);
	return it != s_GroupIDToGroupPtrMap.end() ? it->second : nullptr;
}

bool CPlayerGroup::AddMember(unsigned int client)
{
	PlayerData& player = Players[client];

	// The members hear of the new one, the new one of the members.
	for (unsigned int member : members)
	{
		SendGroupMessage(member, GROUP_MEMBER_ADDED, client);
	}
	for (unsigned int member : members)
	{
		SendGroupMessage(client, GROUP_MEMBER_ADDED, member);
	}

	// The mission of the group, and who set it.
	unsigned int mission = 0;
	for (unsigned int member : members)
	{
		if (Players[member].missionID != 0)
		{
			mission = Players[member].missionID;
			break;
		}
	}
	unsigned int setBy = 0;
	for (unsigned int member : members)
	{
		if (Players[member].missionSetBy != 0)
		{
			setBy = Players[member].missionSetBy;
			break;
		}
	}

	if (player.missionID != 0 && mission == 0)
	{
		// The group has none: it takes the new member's.
		mission = player.missionID;
		setBy = player.missionSetBy;
		for (unsigned int member : members)
		{
			Players[member].missionID = mission;
			Players[member].missionSetBy = setBy;
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_7(member, mission, setBy);
		}
	}
	else
	{
		player.missionID = mission;
		player.missionSetBy = setBy;
		pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_7(client, mission, setBy);
	}

	members.insert(client);
	Players.SendGroupID(client, id);
	player.group = this;

	const unsigned int who = client;
	SendControllerMessage(CONTROLLER_MSG_GROUP_MEMBER_ADDED, &who);

	SetShipGroup(player, id);
	return true;
}

bool CPlayerGroup::DelMember(unsigned int client)
{
	auto found = members.find(client);
	if (found == members.end())
	{
		return false;
	}

	const unsigned int who = client;
	SendControllerMessage(CONTROLLER_MSG_GROUP_MEMBER_REMOVED, &who);
	members.erase(found);

	PlayerData& player = Players[client];
	for (unsigned int member : members)
	{
		SendGroupMessage(member, GROUP_MEMBER_LEFT, client);
	}
	SendGroupMessage(client, GROUP_YOU_LEFT, client);

	// Out of the group's mission.
	player.missionID = 0;
	player.missionSetBy = 0;
	pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_7(client, 0, 0);
	CMissionObjectives objectives;
	pClient->Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(client, objectives);

	Players.SendGroupID(client, 0);
	player.group = nullptr;

	SetShipGroup(player, 0);
	return true;
}

unsigned int CPlayerGroup::GetMemberCount()
{
	return static_cast<unsigned int>(members.size());
}

bool CPlayerGroup::IsMember(unsigned int client)
{
	return members.find(client) != members.end();
}

bool CPlayerGroup::AddInvite(unsigned int client)
{
	invites.insert(client);
	return true;
}

bool CPlayerGroup::DelInvite(unsigned int client)
{
	auto it = invites.find(client);
	if (it == invites.end())
	{
		return false;
	}
	invites.erase(it);
	return true;
}

unsigned int CPlayerGroup::GetInviteCount()
{
	return static_cast<unsigned int>(invites.size());
}

bool CPlayerGroup::IsInvited(unsigned int client)
{
	return invites.find(client) != invites.end();
}

void CPlayerGroup::HandleClientLogout(unsigned int client)
{
	DelInvite(client);
	DelMember(client);
	if (GetMemberCount() == 0)
	{
		delete this;
	}
}

void CPlayerGroup::SendGroup(BaseGroupMessage::Type type, unsigned int client)
{
	for (unsigned int member : members)
	{
		SendGroupMessage(member, type, client);
	}
}

void CPlayerGroup::SendChat(int style, const unsigned short* format, ...)
{
	// (Cut at the buffer; the original could overrun it.)
	wchar_t text[1024];
	va_list args;
	va_start(args, format);
	vswprintf(text, sizeof(text) / sizeof(text[0]), reinterpret_cast<const wchar_t*>(format), args);
	va_end(args);

	for (unsigned int member : members)
	{
		SendChatText(static_cast<unsigned short>(style), member, reinterpret_cast<const unsigned short*>(L"%s"), text);
	}
}

void CPlayerGroup::DeliverChat(unsigned long size, const void* rdl)
{
	for (unsigned int member : members)
	{
		pChatClient->DispatchChat(member, CHATID_GROUP, size, rdl);
	}
}

void CPlayerGroup::SetMissionObjectives(CMissionObjectives& objectives)
{
	for (const unsigned int& member : members)
	{
		pClient->Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(member, objectives);
	}
}

void CPlayerGroup::SetMissionMessage(CSetMissionMessage& message)
{
	for (const unsigned int& member : members)
	{
		pClient->Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(member, message);
	}
}

void CPlayerGroup::StoreMemberList(std::vector<unsigned int>& list)
{
	for (unsigned int member : members)
	{
		list.push_back(member);
	}
}

void CPlayerGroup::RewardMembers(int money)
{
	for (unsigned int member : members)
	{
		Players[member].adjust_cash(money, true);
	}
}

unsigned int CPlayerGroup::GetMissionID()
{
	for (unsigned int member : members)
	{
		if (Players[member].missionID != 0)
		{
			return Players[member].missionID;
		}
	}
	return 0;
}

unsigned int CPlayerGroup::GetMissionSetBy()
{
	for (unsigned int member : members)
	{
		if (Players[member].missionSetBy != 0)
		{
			return Players[member].missionSetBy;
		}
	}
	return 0;
}

void CPlayerGroup::SetMissionID(unsigned int mission, unsigned int set_by)
{
	for (unsigned int member : members)
	{
		Players[member].missionID = mission;
		Players[member].missionSetBy = set_by;
		pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_7(member, mission, set_by);
	}
}

unsigned int CPlayerGroup::GetMember(int index) const
{
	if (index < 0 || static_cast<unsigned int>(index) >= members.size())
	{
		return 0;
	}
	for (unsigned int member : members)
	{
		if (index == 0)
		{
			return member;
		}
		index--;
	}
	return 0;
}
