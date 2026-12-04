#include <string.h>

#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/Reputation.h>
#include <Common/SolarReps.h>
#include <Common/TString.h>

#include "ServerInternal.h"

/*
 * pubReputation.cpp
 *
 * pub::Reputation: the content's access to the reputations (Common.dll's
 * Reputation::Vibe) and the reputation groups, and telling the clients when
 * a reputation changes. The functions return 0 on success, -2 on failure,
 * -3 for an unknown other reputation.
 */

namespace
{
	// The result of an attitude call: Common's -1 (unknown reputation) is -2,
	// its -2 (unknown other reputation) -3. (Other results are -2; the
	// original returned an uninitialised value for them.)
	int AttitudeResult(int error)
	{
		switch (error)
		{
		case 0:
			return 0;

		case -2:
			return -3;

		default:
			return -2;
		}
	}

	// Hands the groups Reputation::enumerate finds on to the content's
	// enumerator.
	struct GroupEnumerator : public Reputation::RepGroupCB
	{
		explicit GroupEnumerator(pub::Reputation::Enumerator& to) : enumerator(to)
		{
		}

		virtual bool process(const unsigned int& group) override
		{
			return enumerator.process(group);
		}

		pub::Reputation::Enumerator& enumerator;
	};
}

void SendReputation(const int& vibe, unsigned int client)
{
	if (pub::SinglePlayer())
	{
		// The whole reputation to every player.
		FLPACKET_SETREPUTATION info;
		info.vibe = vibe;
		info.relations = new FLPACKET_REPRELATION[Reputation::group_count()];

		const unsigned short* name = nullptr;
		Reputation::Vibe::Get(info.vibe, info.affiliation, info.rank, info.relationCount,
			reinterpret_cast<Reputation::Relation*>(info.relations), info.firstName, info.secondName, name);
		if (name != nullptr)
		{
			wcscpy(reinterpret_cast<wchar_t*>(info.name), reinterpret_cast<const wchar_t*>(name));
		}
		else
		{
			info.name[0] = 0;
		}

		for (PlayerData* player = Players.traverse_active(nullptr); player != nullptr; player = Players.traverse_active(player))
		{
			pClient->Send_FLPACKET_SERVER_SETREPUTATION(player->get_client_id(), info);
		}

		// (delete[] for the array; the original used delete.)
		delete[] info.relations;
	}
	else if (Players.is_valid(client))
	{
		// The attitude of the reputation towards the client's player. (No
		// affiliation, rank 0; the original sent them uninitialised.)
		FLPACKET_SETREPUTATION info;
		info.vibe = vibe;
		info.affiliation = static_cast<unsigned int>(-1);
		info.rank = 0;
		const int player = Players[client].reputation;
		Reputation::Vibe::AttitudeTowards(info.vibe, player, info.attitude);
		pClient->Send_FLPACKET_SERVER_SETREPUTATION(client, info);
	}
}

int pub::Reputation::Alloc(int& vibe, const FmtStr& first_name, const FmtStr& second_name)
{
	AllocReputationID(vibe);

	const int result = ::Reputation::Vibe::Alloc(vibe);
	if (result == 0)
	{
		::Reputation::Vibe::SetName(vibe, first_name, second_name, nullptr);
		SendReputation(vibe, 0);
	}
	return result;
}

int pub::Reputation::Free(const int& vibe)
{
	const int result = ::Reputation::Vibe::Free(vibe);
	FreeReputationID(vibe);
	return result;
}

int pub::Reputation::GetAffiliation(const int& vibe, unsigned int& group)
{
	if (::Reputation::Vibe::GetAffiliation(vibe, group, true) != 0)
	{
		group = static_cast<unsigned int>(-1);
		return -2;
	}
	return 0;
}

int pub::Reputation::SetAffiliation(const int& vibe, const unsigned int& group)
{
	if (::Reputation::Vibe::SetAffiliation(vibe, group, false) != 0)
	{
		return -2;
	}
	SendReputation(vibe, 0);
	return 0;
}

int pub::Reputation::SetReputation(const int& vibe, const unsigned int& group, float feelings)
{
	if (::Reputation::Vibe::SetGroupFeelingsTowards(vibe, group, feelings) != 0)
	{
		return -2;
	}
	SendReputation(vibe, 0);
	return 0;
}

int pub::Reputation::GetReputation(const int& vibe, const unsigned int& group, float& feelings)
{
	feelings = 0.0f;
	return ::Reputation::Vibe::GetGroupFeelingsTowards(vibe, group, feelings) == 0 ? 0 : -2;
}

int pub::Reputation::GetAttitude(const int& vibe, const int& other, float& attitude)
{
	attitude = 0.0f;
	return AttitudeResult(::Reputation::Vibe::AttitudeTowards(vibe, other, attitude));
}

int pub::Reputation::SetAttitude(const int& vibe, const int& other, float attitude)
{
	const int error = ::Reputation::Vibe::AdjustAttitude(vibe, other, attitude);
	if (error == 0 && !SinglePlayer())
	{
		// The player the other reputation belongs to hears of it.
		const unsigned int client = ::Reputation::Vibe::GetClientID(other);
		if (client != 0)
		{
			SendReputation(vibe, client);
		}
	}
	return AttitudeResult(error);
}

int pub::Reputation::GetRank(const int& vibe, float& rank)
{
	unsigned int value;
	if (::Reputation::Vibe::GetRank(vibe, value) != 0)
	{
		rank = 0.0f;
		return -2;
	}
	rank = static_cast<float>(value);
	return 0;
}

int pub::Reputation::SetRank(const int& vibe, float rank)
{
	// The rank of a player's reputation is told to every player when it
	// changes. As shipped: the old rank is asked of the reputation whose id
	// is the client id.
	unsigned int client = 0;
	unsigned int oldRank = static_cast<unsigned int>(-1);
	if (!SinglePlayer())
	{
		client = ::Reputation::Vibe::GetClientID(vibe);
		if ((client & 0x3FFFFFFF) != 0)
		{
			const int clientVibe = static_cast<int>(client);
			::Reputation::Vibe::GetRank(clientVibe, oldRank);
		}
	}

	const unsigned int newRank = static_cast<unsigned int>(rank);
	if (::Reputation::Vibe::SetRank(vibe, newRank) != 0)
	{
		return -2;
	}

	if ((client & 0x3FFFFFFF) != 0 && newRank != oldRank)
	{
		for (PlayerData* player = Players.traverse_active(nullptr); player != nullptr; player = Players.traverse_active(player))
		{
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_3(player->client, client, newRank);
		}
	}
	return 0;
}

int pub::Reputation::GetReputationGroup(unsigned int& group, const char* nickname)
{
	TString<16> name;
	name = nickname;

	const unsigned int id = ::Reputation::get_id(name);
	group = id;
	return id != static_cast<unsigned int>(-1) ? 0 : -2;
}

int pub::Reputation::GetName(const int& vibe, FmtStr& first_name, FmtStr& second_name)
{
	const unsigned short* name;
	return ::Reputation::Vibe::GetName(vibe, first_name, second_name, name) == 0 ? 0 : -2;
}

int pub::Reputation::GetReputation(const unsigned int& group, const unsigned int& other, float& feelings)
{
	if (group == static_cast<unsigned int>(-1) || other == static_cast<unsigned int>(-1))
	{
		return -4;
	}
	return ::Reputation::get_feelings_towards(group, other, feelings) == 0 ? 0 : -2;
}

int pub::Reputation::SetReputation(const unsigned int& group, const unsigned int& other, float feelings)
{
	if (group == static_cast<unsigned int>(-1) || other == static_cast<unsigned int>(-1))
	{
		return -4;
	}

	float current;
	if (::Reputation::get_feelings_towards(group, other, current) != 0)
	{
		return -2;
	}
	::Reputation::affect_relation(group, other, feelings - current);

	// As shipped: the group id goes out as a reputation id.
	const int vibe = static_cast<int>(group);
	SendReputation(vibe, 0);
	return 0;
}

int pub::Reputation::GetGroupName(const unsigned int& group, unsigned int& name)
{
	name = ::Reputation::get_name(group);
	return name != static_cast<unsigned int>(-1) ? 0 : -2;
}

int pub::Reputation::GetShortGroupName(const unsigned int& group, unsigned int& name)
{
	name = ::Reputation::get_short_name(group);
	return name != static_cast<unsigned int>(-1) ? 0 : -2;
}

int pub::Reputation::GetGroupFeelingsTowards(const int& vibe, const unsigned int& group, float& feelings)
{
	return ::Reputation::Vibe::GetGroupFeelingsTowards(vibe, group, feelings) == -1 ? -2 : 0;
}

int pub::Reputation::GetReputation(int& vibe, const char* nickname)
{
	const ID_String id(nickname);
	vibe = SolarReps::FindSolarRep(id);
	return vibe != -1 ? 0 : -2;
}

int pub::Reputation::GetReputation(int& vibe, const ID_String& nickname)
{
	vibe = SolarReps::FindSolarRep(nickname);
	return vibe != -1 ? 0 : -2;
}

int pub::Reputation::EnumerateGroups(Enumerator& enumerator)
{
	GroupEnumerator callback(enumerator);
	::Reputation::enumerate(&callback);
	return 0;
}
