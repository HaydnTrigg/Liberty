#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <list>
#include <map>

#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ContentInternal.h"
#include "MissionBases.h"
#include "MissionScript/MissionScript.h"

/*
 * ConditionsMission.cpp
 *
 * The conditions on the player and the mission: the bases and rooms he
 * enters and leaves, the characters he selects, the rumors he hears, the
 * rtcs that end, his answers to the mission offer and to dialogs, whether
 * he has a mission or is in space, time, the state of other triggers and
 * attitudes.
 */

namespace
{
	// "ANY" or a base's nickname.
	void ReadBase(INI_Reader& ini, unsigned int& base)
	{
		TString<32> name(ini.get_value_string(0));

		if (strcmp(name, "ANY"))
		{
			pub::GetBaseID(base, name);
		}
	}

	// The id of the event's data matches (an id not set matches anything).
	bool MatchesData(const void* data, unsigned int id)
	{
		return data != nullptr && (IsNullID(id) || *static_cast<const unsigned int*>(data) == id);
	}

	// "fixture, room, base"
	void ReadCharacterPlace(INI_Reader& ini, TString<32>& fixture, unsigned int& base, unsigned int& location)
	{
		fixture = ini.get_value_string(0);
		pub::GetBaseID(base, ini.get_value_string(2));
		location = pub::GF::FindLocation(base, ini.get_value_string(1));
	}

	// "room, base"
	void ReadRoom(INI_Reader& ini, unsigned int& base, unsigned int& location)
	{
		pub::GetBaseID(base, ini.get_value_string(1));
		location = pub::GF::FindLocation(base, ini.get_value_string(0));
	}

	// The player is in the room (the event's data) of the base.
	bool IsInRoom(MissionBase* mission, const void* data, unsigned int base, unsigned int location)
	{
		if (data != nullptr && FindPlayer(mission->owner_client))
		{
			BaseInfo* info = mission->owner_player->get_base();

			return info != nullptr && info->base == base && location == *static_cast<const unsigned int*>(data);
		}
		return false;
	}

	// The ids of Cnd_WatchTrigger's states.
	const unsigned int ID_ACTIVE = CreateID("ACTIVE");
	const unsigned int ID_INACTIVE = CreateID("INACTIVE");
	const unsigned int ID_COMPLETE = CreateID("COMPLETE");
	const unsigned int ID_ON = CreateID("ON");
	const unsigned int ID_OFF = CreateID("OFF");
}

// ---- Bases and rooms ------------------------------------------------------

// "Cnd_BaseEnter = base" (ANY: every base)
void Cnd_BaseEnter::read(INI_Reader& ini)
{
	ReadBase(ini, base);
}

// CONTROLLER_MSG_BASE_ENTER (the base).
bool Cnd_BaseEnter::test(int event, const void* data)
{
	return MatchesData(data, base);
}

// "Cnd_BaseExit = base" (ANY: every base)
void Cnd_BaseExit::read(INI_Reader& ini)
{
	ReadBase(ini, base);
}

// CONTROLLER_MSG_BASE_EXIT (the base).
bool Cnd_BaseExit::test(int event, const void* data)
{
	return MatchesData(data, base);
}

// "Cnd_LocEnter = room, base"
void Cnd_LocEnter::read(INI_Reader& ini)
{
	ReadRoom(ini, base, location);
}

bool Cnd_LocEnter::test(int event, const void* data)
{
	return IsInRoom(mission, data, base, location);
}

// "Cnd_LocExit = room, base"
void Cnd_LocExit::read(INI_Reader& ini)
{
	ReadRoom(ini, base, location);
}

bool Cnd_LocExit::test(int event, const void* data)
{
	return IsInRoom(mission, data, base, location);
}

// "Cnd_CharSelect = fixture, room, base"
void Cnd_CharSelect::read(INI_Reader& ini)
{
	ReadCharacterPlace(ini, fixture, base, location);
}

// The player selects the character standing at the fixture (the event's
// data: the character).
bool Cnd_CharSelect::test(int event, const void* data)
{
	if (data != nullptr && FindPlayer(mission->owner_client))
	{
		BaseInfo* info = mission->owner_player->get_base();

		if (info != nullptr && info->base == base && location == mission->location)
		{
			RoomInfo* room = info->find_room(mission->location);
			std::list<Character>::iterator character;

			return room != nullptr && room->find_character(fixture, mission->owner_client, character) &&
				character->handle == *static_cast<const unsigned int*>(data);
		}
	}
	return false;
}

// "Cnd_RumorHeard = fixture, room, base"
void Cnd_RumorHeard::read(INI_Reader& ini)
{
	ReadCharacterPlace(ini, fixture, base, location);
}

// The player heard the rumor of the character at the fixture in the room.
bool Cnd_RumorHeard::test(int event, const void* data)
{
	const RumorHeardMessage* rumor = static_cast<const RumorHeardMessage*>(data);

	return data != nullptr && mission->owner_client == rumor->client && location == mission->location &&
		!_stricmp(fixture, rumor->fixture);
}

// "Cnd_RTCDone = rtc"
void Cnd_RTCDone::read(INI_Reader& ini)
{
	rtc = ini.get_value_string(0);
}

// The scene of the mission's rtc has ended.
bool Cnd_RTCDone::test(int event, const void* data)
{
	if (data == nullptr)
	{
		return false;
	}

	for (const MissionRtc& running : mission->rtcs)
	{
		if (running.info != nullptr && static_cast<const ControllerArgPair*>(data)->arg2 == running.info->rtc &&
			!_stricmp(running.file, rtc))
		{
			return true;
		}
	}
	return false;
}

// ---- The player's answers -------------------------------------------------

// "Cnd_MsnResponse = accept / reject"
void Cnd_MsnResponse::read(INI_Reader& ini)
{
	if (!_stricmp(ini.get_value_string(0), "accept"))
	{
		response = 0;
	}
	else if (!_stricmp(ini.get_value_string(0), "reject"))
	{
		response = 1;
	}
}

bool Cnd_MsnResponse::test(int event, const void* data)
{
	const MissionResponseMessage* args = static_cast<const MissionResponseMessage*>(data);

	return args != nullptr && ((args->accepted && response == 0) || (!args->accepted && response == 1));
}

// "Cnd_PopUpDialog = YES / NO / LATER / CLOSE"
void Cnd_PopUpDialog::read(INI_Reader& ini)
{
	TString<64> name(ini.get_value_string(0));

	if (!_stricmp(name, "YES"))
	{
		button = 1;
	}
	else if (!_stricmp(name, "NO"))
	{
		button = 2;
	}
	else if (!_stricmp(name, "LATER"))
	{
		button = 4;
	}
	else if (!_stricmp(name, "CLOSE"))
	{
		button = 8;
	}
}

// CONTROLLER_MSG_POPUP_DIALOG (the client, the button).
bool Cnd_PopUpDialog::test(int event, const void* data)
{
	return data != nullptr && (static_cast<const unsigned int*>(data)[1] & button) != 0;
}

// ---- The player's state ---------------------------------------------------

// "Cnd_HasMsn = yes / no"
void Cnd_HasMsn::read(INI_Reader& ini)
{
	TString<64> name(ini.get_value_string(0));

	if (!strcmp(name, "yes"))
	{
		has = 0;
	}
	else if (!strcmp(name, "no"))
	{
		has = 1;
	}
}

// The player has (not) accepted a mission.
bool Cnd_HasMsn::test(int event, const void* data)
{
	if (FindPlayer(mission->owner_client))
	{
		if (IsNullID(mission->owner_player->get_mission()))
		{
			return has == 1;
		}
		return has == 0;
	}
	return false;
}

// "Cnd_InSpace = yes / no"
void Cnd_InSpace::read(INI_Reader& ini)
{
	in_space = ini.get_value_bool(0);
}

bool Cnd_InSpace::test(int event, const void* data)
{
	return FindPlayer(mission->owner_client) && (mission->owner_player->ship != nullptr) == in_space;
}

// ---- Time -----------------------------------------------------------------

Cnd_Timer::Cnd_Timer(MissionBase* mission) : TriggerCondition(mission), run_on_base(true)
{
}

// "Cnd_Timer = time [, max time [, RUN_ON_BASE / RUN_IN_SPACE_ONLY]]" (a
// random time between the two)
void Cnd_Timer::read(INI_Reader& ini)
{
	time = ini.get_value_float(0);

	if (!ini.is_value_empty(1))
	{
		const float max = ini.get_value_float(1);
		const float min = time;

		time = RandomBetween(min, max);
	}

	if (!ini.is_value_empty(2))
	{
		if (!_stricmp(ini.get_value_string(2), "RUN_ON_BASE"))
		{
			run_on_base = true;
		}
		else if (!_stricmp(ini.get_value_string(2), "RUN_IN_SPACE_ONLY"))
		{
			run_on_base = false;
		}
	}
}

void Cnd_Timer::activate()
{
	elapsed = 0.0f;
}

// The time has passed (the heartbeats' times added up while the player is
// in space, or on a base too).
bool Cnd_Timer::test(int event, const void* data)
{
	if (FindPlayer(mission->owner_client) && (mission->owner_player->ship != nullptr || run_on_base))
	{
		if (data != nullptr)
		{
			elapsed += *static_cast<const float*>(data);
		}
		return elapsed >= time;
	}
	return false;
}

void Cnd_Timer::save(FILE* file)
{
	fprintf(file, "Cnd_Timer = %f\n", elapsed);
}

void Cnd_Timer::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_Timer"))
		{
			elapsed = ini.get_value_float(0);
		}
	}
}

Cnd_True::Cnd_True(MissionBase* mission) : TriggerCondition(mission)
{
}

bool Cnd_True::test(int event, const void* data)
{
	return true;
}

// ---- Other triggers and attitudes -----------------------------------------

Cnd_WatchTrigger::Cnd_WatchTrigger(MissionBase* mission) : TriggerCondition(mission)
{
}

// "Cnd_WatchTrigger = trigger, ACTIVE / INACTIVE / COMPLETE / ON / OFF"
void Cnd_WatchTrigger::read(INI_Reader& ini)
{
	watched.id = CreateID(ini.get_value_string(0));
	state.id = CreateID(ini.get_value_string(1));
}

bool Cnd_WatchTrigger::test(int event, const void* data)
{
	std::map<unsigned int, MissionTrigger>::iterator trigger = mission->triggers.find(watched.id);
	if (trigger == mission->triggers.end())
	{
		return false;
	}

	const int current = trigger->second.state;

	return (state.id == ID_ACTIVE && current == MissionTrigger::ACTIVE) ||
		(state.id == ID_INACTIVE && current == MissionTrigger::INACTIVE) ||
		(state.id == ID_COMPLETE && current == MissionTrigger::COMPLETE) ||
		(state.id == ID_ON && current == MissionTrigger::ACTIVE) ||
		(state.id == ID_OFF && (current == MissionTrigger::INACTIVE || current == MissionTrigger::COMPLETE));
}

Cnd_WatchVibe::Cnd_WatchVibe(MissionBase* mission) : TriggerCondition(mission), compare(0), object(""), other(""),
	object_id(0), other_id(0), value(0.0f)
{
}

// "Cnd_WatchVibe = object, other, value / REP_* name [, lt / gt / eq]"
void Cnd_WatchVibe::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	other = ini.get_value_string(1);

	if (IsNumber(ini.get_value_string(2)))
	{
		value = ini.get_value_float(2);
	}
	else
	{
		value = mission->get_rep_value(TString<64>(ini.get_indexed_value(2)));
	}

	if (!ini.is_value_empty(3))
	{
		if (!_stricmp(ini.get_value_string(3), "lt"))
		{
			compare = 0;
		}
		else if (!_stricmp(ini.get_value_string(3), "gt"))
		{
			compare = 1;
		}
		else if (!_stricmp(ini.get_value_string(3), "eq"))
		{
			compare = 2;
		}
	}
}

void Cnd_WatchVibe::activate()
{
	object_id = mission->find_object_id(object);
	other_id = mission->find_object_id(other);
}

// The attitude of the object towards the other is at most / at least /
// exactly the value ("lt" / "gt" / "eq").
bool Cnd_WatchVibe::test(int event, const void* data)
{
	if (IsNullID(object_id))
	{
		object_id = mission->find_object_id(object);
	}
	if (IsNullID(other_id))
	{
		other_id = mission->find_object_id(other);
	}

	if (IsNullID(object_id) || IsNullID(other_id))
	{
		return false;
	}

	int rep;
	int other_rep;
	float attitude;

	pub::SpaceObj::GetRep(object_id, rep);
	pub::SpaceObj::GetRep(other_id, other_rep);
	pub::Reputation::GetAttitude(rep, other_rep, attitude);

	switch (compare)
	{
	case 0:
		return attitude <= value;

	case 1:
		return attitude >= value;

	case 2:
		return attitude == value;
	}
	return false;
}
