#include <Common/AIOps.h>
#include <Common/INI_Reader.h>
#include <Common/StateGraph.h>

#include "ContentInternal.h"

/*
 * NpcPersonality.cpp
 *
 * NpcPersonality: an NPC object of a system file (its "Object" blocks) with a
 * personality and a state graph. SystemInfo hands each value of a block to
 * read_value and builds the object from the record.
 */

namespace
{
	// The reputation instance of a personality NPC: the reputation of the
	// NPC's nickname, affiliated with the record's reputation group.
	class NpcPersonalityRep : public RepInstance
	{
	public:
		NpcPersonalityRep(const char* nickname, unsigned int group) : RepInstance(nickname)
		{
			pub::Reputation::GetReputation(rep, nickname);
			pub::Reputation::SetAffiliation(rep, group);
		}
	};
}

bool NpcPersonality::read_value(INI_Reader& ini, NpcPersonalityInfo& info)
{
	if (ini.is_value("nickname"))
	{
		info.nickname = ini.get_value_string();
	}
	else if (ini.is_value("base"))
	{
		if (info.base == nullptr)
		{
			unsigned int base;
			pub::GetBaseID(base, ini.get_value_string());
			info.base = FindBaseInfo(base);
		}
	}
	else if (ini.is_value("reputation"))
	{
		pub::Reputation::GetReputationGroup(info.rep_group, ini.get_value_string());
	}
	else if (info.read_comm_ini_data(ini))
	{
	}
	else if (ini.is_value("pilot"))
	{
		if (LoadPilotPersonality(CreateID(ini.get_value_string()), info.personality))
		{
			info.has_personality = true;
		}
	}
	else if (ini.is_value("behavior"))
	{
		info.state_graph = pub::StateGraph::get_state_graph(ini.get_value_string(), static_cast<pub::StateGraph::Type>(0));
	}
	else
	{
		return false;
	}
	return true;
}

NpcPersonality::NpcPersonality(const NpcPersonalityInfo* info) : ObjDistance(info), in_combat(false),
	state_graph(info->state_graph)
{
	has_personality = info->has_personality;
	if (has_personality)
	{
		personality = info->personality;
	}

	id = pub::GetNicknameId(nickname);
	msgIdPrefix = info->msgIdPrefix.data;

	// Only an object of the system (its id has more than the two flag bits)
	// with a reputation group gets a reputation of its own.
	if ((id & 0x3FFFFFFF) != 0 && info->rep_group != static_cast<unsigned int>(-1))
	{
		rep = new NpcPersonalityRep(nickname, info->rep_group);
	}
	else
	{
		rep = nullptr;
	}
}

void NpcPersonality::delete_rep()
{
	delete rep;
	rep = nullptr;
}

void NpcPersonality::submit_state(bool submit)
{
	if (rep != nullptr && submit && state_graph != -1)
	{
		pub::AI::SetPersonalityParams params;
		params.stateGraph = state_graph;
		params.contentCallback = this;
		params.directiveCallback = nullptr;
		params.personalityValid = has_personality;
		if (has_personality)
		{
			params.personality = personality;
		}
		pub::AI::SubmitState(id, &params);
	}
}

bool NpcPersonality::is_in_combat() const
{
	return in_combat;
}

void NpcPersonality::combat_state_notification(CSNType type, unsigned int sender, unsigned int receiver)
{
	CombatStateMessage message;
	message.type = type;
	message.sender = sender;
	message.receiver = receiver;
	message.system = get_system()->get_id();

	// Type 0 is the start of a fight; every other one ends it.
	in_combat = type == static_cast<CSNType>(0);
	SendContentMessage(ALL_OBJECTS, CONTENT_MSG_COMBAT_STATE, &message);
}
