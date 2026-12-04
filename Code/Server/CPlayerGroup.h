#pragma once

#ifndef CPLAYERGROUP_H
#define CPLAYERGROUP_H

#include <map>
#include <set>
#include <vector>

#include "FLNetTypes.h"
#include "Server.h"

/*
 * CPlayerGroup.h
 *
 * A group of players (at most eight): its members and the players invited
 * to it. The group's mission (objectives, messages) goes to every member;
 * the members keep the mission id (PlayerData). Groups are found by id
 * (FromGroupID); a group deletes itself when its last member leaves.
 */

class CPlayerGroup;

// The messages about a group the chat client gets (the enumerators are not
// known).
namespace BaseGroupMessage
{
	enum Type : int
	{
	};
}

// What SetMissionObjectives / SetMissionMessage hand to the members.
struct CMissionObjectives : public FLPACKET_SETMISSIONOBJECTIVES
{
	CMissionObjectives()
	{
		unknown00 = 0;
		objectiveCount = 0;
		unknown3C = 0;
		objectives = nullptr;
	}
};

struct CSetMissionMessage : public FLPACKET_SETMISSIONMESSAGE
{
};

class SERVER_DEC CPlayerGroup
{
public:
	CPlayerGroup();
	virtual ~CPlayerGroup();

	static CPlayerGroup* FromGroupID(unsigned int id);

	unsigned int GetID()
	{
		return id;
	}

	bool IsFull()
	{
		return members.size() >= 8;
	}

	bool AddMember(unsigned int client);
	bool DelMember(unsigned int client);
	bool IsMember(unsigned int client);
	unsigned int GetMember(int index) const;
	unsigned int GetMemberCount();

	// Appends the client ids of the members.
	void StoreMemberList(std::vector<unsigned int>& list);

	bool AddInvite(unsigned int client);
	bool DelInvite(unsigned int client);
	bool IsInvited(unsigned int client);
	unsigned int GetInviteCount();

	// A member logged out: out of the group and its invites; the group goes
	// when it is empty.
	void HandleClientLogout(unsigned int client);

	void SetMissionID(unsigned int mission, unsigned int set_by);
	unsigned int GetMissionID();
	unsigned int GetMissionSetBy();
	void SetMissionObjectives(CMissionObjectives& objectives);
	void SetMissionMessage(CSetMissionMessage& message);
	void RewardMembers(int money);

	// To every member: a chat message, a formatted text in a chat style, a
	// group message about a client.
	void DeliverChat(unsigned long size, const void* rdl);
	void SendChat(int style, const unsigned short* format, ...);
	void SendGroup(BaseGroupMessage::Type type, unsigned int client);

protected:
	unsigned int id;
	std::set<unsigned int> members;
	std::set<unsigned int> invites;

	static std::map<unsigned int, CPlayerGroup*> s_GroupIDToGroupPtrMap;
	static unsigned int s_uiGroupID;		// the id of the next group
};

#endif // CPLAYERGROUP_H
