#include <list>
#include <map>

#include "MissionBases.h"
#include "GCS/GcsInternal.h"

/*
 * Settings.cpp
 *
 * When a comm line may be said: the switch of the comm lines (the missions'
 * "gcs_clamp"), the interval and chance of each kind of line that
 * SpaceSupport sets up, the kinds mission ships may send and receive, and
 * the history of the lines sent near a place.
 */

bool g_mission_offers_mp = true;
bool g_mission_offers_sp = true;

namespace
{
	// A line of a kind that was sent: when, and where its sender (or its
	// receiver) was.
	struct GcsHistoryEntry
	{
		SystemInfo* system;
		float time;						// the game time
		Vector position;
		unsigned int sender;
		unsigned int receiver;
		int unknown1C;					// -1
	};

	// The number of lines of a kind the history keeps.
	const size_t HISTORY_LENGTH = 10;

	// No line of a kind is said within this distance of the last one of the
	// kind before its interval has passed (10 km, squared).
	const float HISTORY_RANGE_SQUARED = 1.0e8f;

	bool s_gcs_enabled = true;
	double s_gcs_default_interval = 12.0;

	std::map<int, std::list<GcsHistoryEntry>> s_history;	// by kind, the newest first
	std::map<int, float> s_intervals;
	std::map<int, float> s_chances;							// 1 for a kind without one
	std::map<int, bool> s_receiver_kinds;
	std::map<int, bool> s_sender_kinds;

	float GetGcsInterval(int kind)
	{
		std::map<int, float>::iterator it = s_intervals.find(kind);
		if (it != s_intervals.end())
		{
			return it->second;
		}
		return static_cast<float>(s_gcs_default_interval);
	}

	float GetGcsChance(int kind)
	{
		std::map<int, float>::iterator it = s_chances.find(kind);
		if (it != s_chances.end())
		{
			return it->second;
		}
		return 1.0f;
	}
}

// ---- Settings -----------------------------------------------------------

void SetGcsDisabled(bool disabled)
{
	s_gcs_enabled = !disabled;
}

bool IsGcsDisabled()
{
	return !s_gcs_enabled;
}

void SetGcsDefaultInterval(double interval)
{
	s_gcs_default_interval = interval;
}

// The first setting of a kind stays.
void SetGcsInterval(int kind, float interval)
{
	s_intervals.insert(std::map<int, float>::value_type(kind, interval));
}

void SetGcsChance(int kind, float chance)
{
	s_chances.insert(std::map<int, float>::value_type(kind, chance));
}

void AddGcsSenderKind(int kind)
{
	s_sender_kinds.insert(std::map<int, bool>::value_type(kind, true));
}

void AddGcsReceiverKind(int kind)
{
	s_receiver_kinds.insert(std::map<int, bool>::value_type(kind, true));
}

// ---- History ------------------------------------------------------------

void AddGcsHistory(int kind, SystemInfo* system, unsigned int sender, unsigned int receiver)
{
	GcsHistoryEntry entry;
	entry.time = static_cast<float>(GetGameTime());
	entry.system = system;
	entry.position = Vector(-0.1f, -0.1f, -0.1f);
	entry.sender = sender;
	entry.receiver = receiver;
	entry.unknown1C = -1;

	Matrix orientation;
	pub::SpaceObj::GetLocation(sender != 0 ? sender : receiver, entry.position, orientation);

	std::list<GcsHistoryEntry>& list = s_history[kind];
	if (list.size() == HISTORY_LENGTH)
	{
		list.pop_back();
	}
	list.push_front(entry);
}

bool CanSendGcsLine(int kind, SystemInfo* system, unsigned int sender, unsigned int receiver)
{
	if (!s_gcs_enabled)
	{
		return false;
	}

	NpcShip* ship = system->find_npc_ship(sender);
	if (ship != nullptr && !ship->is_space_pop() && s_sender_kinds.find(kind) == s_sender_kinds.end())
	{
		return false;
	}

	ship = system->find_npc_ship(receiver);
	if (ship != nullptr && !ship->is_space_pop() && s_receiver_kinds.find(kind) == s_receiver_kinds.end())
	{
		return false;
	}

	if (kind > 0 && kind <= 4)
	{
		// The sender must be there and be no NPC ship (is_npc_ship of an
		// NpcPersonality is its is_in_combat: a station in combat says
		// nothing either); a player always hears it.
		NpcDirectives* npc = static_cast<NpcDirectives*>(system->find_object(sender));
		if (npc == nullptr || npc->is_npc_ship())
		{
			return false;
		}
		if (FindPlayerByShip(receiver) != nullptr)
		{
			return true;
		}
	}

	const double now = GetGameTime();
	Vector position;
	Matrix orientation;
	if (pub::SpaceObj::GetLocation(sender != 0 ? sender : receiver, position, orientation) != 0)
	{
		return false;
	}

	const std::list<GcsHistoryEntry>& list = s_history[kind];
	for (const GcsHistoryEntry& entry : list)
	{
		if ((entry.position - position).magnitude_squared() < HISTORY_RANGE_SQUARED)
		{
			if (GetTimeDifference(now, entry.time) < GetGcsInterval(kind))
			{
				return false;
			}
			return RandomChance(GetGcsChance(kind));
		}
	}
	return GetGcsInterval(kind) != -1.0 && RandomChance(GetGcsChance(kind));
}
