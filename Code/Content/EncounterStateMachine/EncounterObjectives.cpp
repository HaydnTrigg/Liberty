#include <Common/INI_Reader.h>

#include "ContentInternal.h"
#include "PlayerClasses.h"
#include "EncounterStateMachine/EncounterStateMachine.h"

/*
 * EncounterObjectives.cpp
 *
 * The mission texts of the vignette files (EncounterText: a string id and
 * the parameters filled in by the encounter's description) and the
 * objectives an encounter shows its players, made of such texts: a plain
 * text, a text with a nav marker, the objects to destroy (marked for the
 * players) and the time to come back into the battle.
 */

namespace
{
	// Whether a position is "none" (each coordinate within 1 of the origin).
	bool IsNearOrigin(const Vector& position)
	{
		return position.equal(Vector(0.0f, 0.0f, 0.0f), 1.0f);
	}
}

NamedValue g_comm_events[17] =
{
	{ "NONE", 0 },
	{ "IN_SPACE_IN_SYSTEM", COMM_IN_SPACE_IN_SYSTEM },
	{ "IN_SPACE_NOT_IN_SYSTEM", COMM_IN_SPACE_NOT_IN_SYSTEM },
	{ "LEFT_COMBAT_AREA", COMM_LEFT_COMBAT_AREA },
	{ "REENTERED_COMBAT_AREA", COMM_REENTERED_COMBAT_AREA },
	{ "GLOBAL_SUCCESS", COMM_GLOBAL_SUCCESS },
	{ "GLOBAL_FAIL_COMBAT_RANGE", COMM_GLOBAL_FAIL_COMBAT_RANGE },
	{ "GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT", COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT },
	{ "GLOBAL_FAIL_OTHER", COMM_GLOBAL_FAIL_OTHER },
	{ "PLAYER_IN_PRE_BATTLE_SPAWN_RANGE", COMM_PLAYER_IN_PRE_BATTLE_SPAWN_RANGE },
	{ "SUCCESS_KILLED_ALL_GOING_TO_MAIN", COMM_SUCCESS_KILLED_ALL_GOING_TO_MAIN },
	{ "SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN", COMM_SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN },
	{ "PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE", COMM_PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE },
	{ "PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE", COMM_PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE },
	{ "FIRST_FRIENDLY_SPAWN", COMM_FIRST_FRIENDLY_SPAWN },
	{ "FIRST_BIG_SHIP_SPAWN", COMM_FIRST_BIG_SHIP_SPAWN },
	{ "FIRST_DEFENSIVE_SHIP_SPAWN", COMM_FIRST_DEFENSIVE_SHIP_SPAWN },
};

NamedValue g_comm_receivers[12] =
{
	{ "NONE", 0 },
	{ "BASE", COMM_BASE },
	{ "BIG_SOLAR", COMM_BIG_SOLAR },
	{ "BIG_SHIP", COMM_BIG_SHIP },
	{ "DEFENSIVE_SHIP", COMM_DEFENSIVE_SHIP },
	{ "FRIENDLY_SHIP", COMM_FRIENDLY_SHIP },
	{ "PLAYER", COMM_PLAYER },
	{ "ALL_PLAYERS", COMM_ALL_PLAYERS },
	{ "PLAYERS_IN_RANGE", COMM_PLAYERS_IN_RANGE },
	{ "PLAYERS_OUT_OF_RANGE", COMM_PLAYERS_OUT_OF_RANGE },
	{ "PLAYERS_IN_SYSTEM", COMM_PLAYERS_IN_SYSTEM },
	{ "PLAYERS_OUT_OF_SYSTEM", COMM_PLAYERS_OUT_OF_SYSTEM },
};

NamedValue g_text_params[15] =
{
	{ "FSTRING_PARAM_NONE", 0 },
	{ "OFFER_GROUP", 1 },
	{ "HOSTILE_GROUP", 2 },
	{ "BIG_SOLAR", 3 },
	{ "OTHER_SOLAR", 4 },
	{ "CRITICAL_LOOT", 5 },
	{ "TARGET_FULL_NAME", 6 },
	{ "REWARD_MONEY", 7 },
	{ "FACTION_REWARD", 8 },
	{ "FACTION_HIT", 9 },
	{ "TIME_TO_RETURN_TO_BATTLE", 10 },
	{ "MISSION_DIFFICULTY", 11 },
	{ "OFFER_BASE", 12 },
	{ "TARGET_ZONE", 13 },
	{ "TARGET_SYSTEM", 14 },
};

// ---- Texts ------------------------------------------------------------------

void EncounterText::read(INI_Reader& ini, unsigned int first)
{
	strid = ini.get_value_int(first++);

	// As shipped: an unknown name adds the parameter before it again (the
	// first one: FSTRING_PARAM_NONE; the shipped DLL used whatever was in the
	// uninitialised variable).
	int param = 0;
	while (!ini.is_value_empty(first))
	{
		FindNamedValue(g_text_params, 15, ini.get_value_string(first++), param);
		params.push_back(param);
	}
}

// The text is built once.
const FmtStr* EncounterText::get_text(IEncounterTextParams* params)
{
	if (text.strid == 0)
	{
		text.begin_mad_lib(strid);
		for (int param : this->params)
		{
			params->append_param(param, &text);
		}
		text.end_mad_lib();
	}
	return &text;
}

bool EncounterText::is_empty() const
{
	return strid == 0;
}

// ---- Objectives -------------------------------------------------------------

EncounterObjectiveBase* EncounterObjectiveBase::clone() const
{
	return new EncounterObjectiveBase(*this);
}

// A mission objective of type 7 (a text) with the objective's text.
MissionObjective* EncounterObjectiveBase::create(RandomMission* mission, EncounterGroup* group)
{
	MissionObjective* objective;
	CreateObjective(7, mission, &objective);
	objective->set_type(objective_state);

	TextObjective* text = static_cast<TextObjective*>(objective);
	text->text = *get_text(group);
	text->hidden = false;
	return text;
}

EncounterObjective::EncounterObjective(const EncounterText& text) : marker()
{
	strid = text.strid;
	params = text.params;
}

EncounterObjectiveBase* EncounterObjective::clone() const
{
	return new EncounterObjective(*this);
}

bool EncounterObjective::get_system(unsigned int& system)
{
	system = marker.system;
	return true;
}

void EncounterObjective::set_target(unsigned int system, int ids_name, Vector position)
{
	marker.system = system;
	marker.idsName = ids_name;
	marker.pos = position;
}

bool EncounterObjective::get_position(Vector& position)
{
	position = marker.pos;
	return true;
}

void EncounterObjective::set_position(Vector position)
{
	marker.pos = position;
}

// The text with its parameters and the marker.
const FmtStr* EncounterObjective::get_text(IEncounterTextParams* params)
{
	if (text.strid == 0)
	{
		text.begin_mad_lib(strid);
		for (int param : this->params)
		{
			params->append_param(param, &text);
		}
		text.end_mad_lib();
		text.append_nav_marker(marker);
	}
	return &text;
}

EncounterObjectsObjective::EncounterObjectsObjective(const EncounterText& text) : players(nullptr)
{
	strid = text.strid;
	params = text.params;
}

EncounterObjectsObjective::~EncounterObjectsObjective()
{
	for (unsigned int id : ids)
	{
		for (MPlayer* player : *players)
		{
			pub::Player::MarkObj(player->get_client(), id, 0);
		}
	}
}

EncounterObjectiveBase* EncounterObjectsObjective::clone() const
{
	return new EncounterObjectsObjective(*this);
}

const FmtStr* EncounterObjectsObjective::get_text(IEncounterTextParams* params)
{
	return EncounterText::get_text(params);
}

void EncounterObjectsObjective::set_objects(EncounterObjectList* objects, std::vector<MPlayer*>* players,
	unsigned int flags, unsigned int system, Vector position)
{
	std::vector<unsigned int> alive;
	alive.reserve(objects->size());
	for (EncounterObject* object : *objects)
	{
		if ((object->flags & flags) != 0 && object->state == OBJECT_ALIVE)
		{
			alive.push_back(object->get_object());
		}
	}
	set_object_ids(alive, players, system, position);
}

void EncounterObjectsObjective::set_object_ids(std::vector<unsigned int>& ids, std::vector<MPlayer*>* players,
	unsigned int system, Vector position)
{
	marker.system = system;
	marker.pos = position;
	marker.idsName = 0;
	this->players = players;
	text.clear();

	for (unsigned int id : this->ids)
	{
		for (MPlayer* player : *players)
		{
			pub::Player::MarkObj(player->get_client(), id, 0);
		}
	}

	this->ids = ids;

	for (unsigned int id : ids)
	{
		for (MPlayer* player : *players)
		{
			pub::Player::MarkObj(player->get_client(), id, 1);
		}
	}
}

// The time, and the place unless the position is the origin.
void EncounterTimedObjective::set_target(int time, unsigned int system, int ids_name, Vector position)
{
	text.clear();
	if (!IsNearOrigin(position))
	{
		EncounterObjective::set_target(system, ids_name, position);
	}
	this->time = time;
}

// None at the origin.
bool EncounterTimedObjective::get_position(Vector& position)
{
	if (IsNearOrigin(marker.pos))
	{
		return false;
	}
	position = marker.pos;
	return true;
}

// The text, the marker (not at the origin) and the time.
const FmtStr* EncounterTimedObjective::get_text(IEncounterTextParams* params)
{
	if (text.strid == 0)
	{
		text.begin_mad_lib(strid);
		for (int param : this->params)
		{
			params->append_param(param, &text);
		}
		text.end_mad_lib();
		if (!IsNearOrigin(marker.pos))
		{
			text.append_nav_marker(marker);
		}
		text.append_int(time);
	}
	return &text;
}

EncounterRuleTable::~EncounterRuleTable()
{
	for (std::pair<const int, EncounterObjective*>& rule : *this)
	{
		delete rule.second;
		rule.second = nullptr;
	}
}
